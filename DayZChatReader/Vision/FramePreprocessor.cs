using OpenCvSharp;

namespace DayZChatReader.Vision;

public sealed class PreprocessResult : IDisposable
{
    public required Mat Binary { get; init; }              // 8UC1, black text on white
    public required Mat ColorMask { get; init; }           // 8UC1, white where any chat color matched (pre-invert)

    public void Dispose()
    {
        Binary.Dispose();
        ColorMask.Dispose();
    }
}

/// <summary>
/// Converts a raw BGRA crop into a clean binary image suitable for OCR by isolating
/// the four chat color classes in HSV space and applying morphology.
/// </summary>
public sealed class FramePreprocessor : IDisposable
{
    private readonly double _upscale;
    private readonly Mat _kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
    private bool _disposed;

    public FramePreprocessor(double upscale = 2.0)
    {
        _upscale = Math.Clamp(upscale, 1.0, 4.0);
    }

    public PreprocessResult Process(byte[] bgra, int width, int height)
    {
        // Wrap the BGRA buffer as a Mat without copying via Marshal — but Mat needs an unmanaged
        // pointer or a native array, so we copy through a 4-channel Mat constructor.
        using var bgraMat = Mat.FromPixelData(height, width, MatType.CV_8UC4, bgra);

        // Optional upscale before color processing — improves OCR for small fonts.
        Mat working;
        if (_upscale > 1.001)
        {
            working = new Mat();
            Cv2.Resize(bgraMat, working, new Size(0, 0), _upscale, _upscale, InterpolationFlags.Cubic);
        }
        else
        {
            working = bgraMat.Clone();
        }

        try
        {
            using var bgr = new Mat();
            Cv2.CvtColor(working, bgr, ColorConversionCodes.BGRA2BGR);
            using var hsv = new Mat();
            Cv2.CvtColor(bgr, hsv, ColorConversionCodes.BGR2HSV);

            var combined = new Mat(hsv.Size(), MatType.CV_8UC1, Scalar.All(0));
            foreach (var band in ChatColors.Bands)
            {
                using var mask = new Mat();
                Cv2.InRange(hsv, band.Lower, band.Upper, mask);
                Cv2.BitwiseOr(combined, mask, combined);
            }

            // Open then close to denoise and bridge sub-pixel gaps.
            using var opened = new Mat();
            Cv2.MorphologyEx(combined, opened, MorphTypes.Open, _kernel);
            using var closed = new Mat();
            Cv2.MorphologyEx(opened, closed, MorphTypes.Close, _kernel);

            // Invert: black text on white background (best for OCR).
            var binary = new Mat();
            Cv2.BitwiseNot(closed, binary);

            return new PreprocessResult { Binary = binary, ColorMask = combined };
        }
        finally
        {
            working.Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _kernel.Dispose();
    }
}
