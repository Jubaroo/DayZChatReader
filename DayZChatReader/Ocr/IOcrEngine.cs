using OpenCvSharp;

namespace DayZChatReader.Ocr;

public interface IOcrEngine
{
    Task<IReadOnlyList<OcrLineResult>> RecognizeAsync(Mat binary, CancellationToken ct = default);
}
