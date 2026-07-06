using System.Runtime.InteropServices.WindowsRuntime;
using OpenCvSharp;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace DayZChatReader.Ocr;

public sealed class WindowsMediaOcrEngine : IOcrEngine
{
    private readonly OcrEngine _engine;

    public WindowsMediaOcrEngine()
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages()
                  ?? throw new InvalidOperationException(
                      "No OCR languages installed. Add a language pack via Windows Settings → Time & Language → Language.");
        _engine = engine;
    }

    public async Task<IReadOnlyList<OcrLineResult>> RecognizeAsync(Mat binary, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        using var bitmap = MatToSoftwareBitmap(binary);
        var result = await _engine.RecognizeAsync(bitmap).AsTask(ct);

        var lines = new List<OcrLineResult>(result.Lines.Count);
        foreach (var line in result.Lines)
        {
            if (line.Words.Count == 0) continue;
            double avg = 0;
            int n = 0;
            foreach (var w in line.Words)
            {
                // Words have no Confidence in Windows.Media.Ocr — fall back to a uniform 1.0.
                // (Per-word confidence was removed from the public API; we keep the field for
                // future engines and treat all results as max-confidence here.)
                avg += 1.0;
                n++;
            }
            avg = n > 0 ? avg / n : 0;
            var text = line.Text.Trim();
            if (text.Length == 0) continue;
            lines.Add(new OcrLineResult(text, avg));
        }
        return lines;
    }

    private static SoftwareBitmap MatToSoftwareBitmap(Mat src)
    {
        // Convert single-channel binary to BGRA8 (the format SoftwareBitmap accepts for OCR input).
        using var bgra = new Mat();
        if (src.Channels() == 1)
            Cv2.CvtColor(src, bgra, ColorConversionCodes.GRAY2BGRA);
        else if (src.Channels() == 3)
            Cv2.CvtColor(src, bgra, ColorConversionCodes.BGR2BGRA);
        else
            src.CopyTo(bgra);

        int w = bgra.Width;
        int h = bgra.Height;
        int byteCount = w * h * 4;

        var managed = new byte[byteCount];
        // Mat may have stride padding; copy row-by-row.
        int rowBytes = w * 4;
        unsafe
        {
            byte* sp = (byte*)bgra.DataPointer;
            long step = bgra.Step();
            fixed (byte* dp = managed)
            {
                for (int y = 0; y < h; y++)
                {
                    Buffer.MemoryCopy(sp + y * step, dp + y * rowBytes, rowBytes, rowBytes);
                }
            }
        }

        var bitmap = new SoftwareBitmap(BitmapPixelFormat.Bgra8, w, h, BitmapAlphaMode.Premultiplied);
        bitmap.CopyFromBuffer(managed.AsBuffer());
        return bitmap;
    }
}
