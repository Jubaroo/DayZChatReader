using System.Windows.Media;

namespace DayZChatReader.Logging;

public enum ChatChannelGuess
{
    Unknown,
    Direct,
    Whisper,
    Shout,
    System,
    Admin,
}

public sealed class ChatEntry
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public required string Text { get; init; }
    public double Confidence { get; init; }
    public ChatChannelGuess Channel { get; init; } = ChatChannelGuess.Unknown;

    public string DisplayTime => Timestamp.LocalDateTime.ToString("HH:mm:ss");

    public Brush DisplayBrush => Channel switch
    {
        ChatChannelGuess.Whisper => Brushes.CornflowerBlue,
        ChatChannelGuess.Shout => Brushes.OrangeRed,
        ChatChannelGuess.System => Brushes.LimeGreen,
        ChatChannelGuess.Admin => Brushes.Gold,
        _ => Brushes.WhiteSmoke,
    };
}
