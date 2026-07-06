using OpenCvSharp;

namespace DayZChatReader.Vision;

/// <summary>
/// HSV bounds for the four DayZ chat color classes.
/// OpenCV HSV ranges: H 0..179, S 0..255, V 0..255.
/// Values are conservative starting points; tune against real captures.
/// </summary>
public static class ChatColors
{
    public sealed record HsvBand(string Name, Logging.ChatChannelGuess Channel, Scalar Lower, Scalar Upper);

    public static readonly IReadOnlyList<HsvBand> Bands =
    [
        // White (direct chat) — low saturation, high value.
        new("white",  Logging.ChatChannelGuess.Direct,
            new Scalar(0,   0, 200), new Scalar(179,  40, 255)),

        // Blue / Cyan (whisper / admin).
        new("blue",   Logging.ChatChannelGuess.Whisper,
            new Scalar(80, 20, 100), new Scalar(140, 255, 255)),

        // Red (shout) — wraparound: 0..10 and 170..179. Captured as two bands then OR'd.
        new("red_lo", Logging.ChatChannelGuess.Shout,
            new Scalar(0,   100, 120), new Scalar(10,  255, 255)),
        new("red_hi", Logging.ChatChannelGuess.Shout,
            new Scalar(170, 100, 120), new Scalar(179, 255, 255)),

        // Green (system).
        new("green",  Logging.ChatChannelGuess.System,
            new Scalar(40,  80, 120), new Scalar(85,  255, 255)),

        // Yellow (admin/broadcast).
        new("yellow", Logging.ChatChannelGuess.Admin,
            new Scalar(20,  100, 150), new Scalar(35,  255, 255)),
    ];
}
