namespace DayZChatReader.Config;

/// <summary>
/// Persisted user settings. Region is stored in fractional (0..1) coordinates
/// of the captured window so it survives resolution changes.
/// </summary>
public sealed class AppConfig
{
    public string TargetProcessName { get; set; } = "DayZ_x64";

    /// <summary>Fractional region (0..1) within the captured window. Null = unset.</summary>
    public FractionalRect? ChatRegion { get; set; }

    public double OcrMaxFps { get; set; } = 1.0;

    public double MinLineConfidence { get; set; } = 0.4;

    public bool EnableTts { get; set; } = false;

    public string? SelectedVoiceId { get; set; }

    public List<string> Blacklist { get; set; } = new() { "[VPPAT]", "(Global)", "(Admin)" };

    /// <summary>Upscale factor applied to the cropped region before OCR (1.0..4.0).</summary>
    public double OcrUpscale { get; set; } = 2.0;
}

public sealed record FractionalRect(double X, double Y, double Width, double Height)
{
    public bool IsValid =>
        Width > 0 && Height > 0 &&
        X >= 0 && Y >= 0 &&
        X + Width <= 1.0001 && Y + Height <= 1.0001;
}
