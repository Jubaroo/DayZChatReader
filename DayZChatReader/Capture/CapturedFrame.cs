namespace DayZChatReader.Capture;

/// <summary>
/// Snapshot of a single captured frame as a CPU-side BGRA buffer.
/// </summary>
public sealed class CapturedFrame
{
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int Stride { get; init; }
    public required byte[] Bgra { get; init; }
    public DateTimeOffset CapturedAt { get; init; } = DateTimeOffset.UtcNow;
}
