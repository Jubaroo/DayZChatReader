using System.Speech.Synthesis;

namespace DayZChatReader.Services;

public sealed class VoiceInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Language { get; init; }

    public override string ToString() => Name;
}

public sealed class TtsReader : IDisposable
{
    private readonly SpeechSynthesizer _synth;
    private bool _disposed;

    static TtsReader()
    {
        EnableOneCoreVoices();
    }

    public TtsReader()
    {
        _synth = new SpeechSynthesizer();
        _synth.Rate = 1; // Slightly faster than default (0) is better for reading fast-paced chat
    }

    public static IReadOnlyList<VoiceInfo> GetVoices()
    {
        try
        {
            using var tempSynth = new SpeechSynthesizer();
            return tempSynth.GetInstalledVoices()
                .Where(v => v.Enabled)
                .Select(v => new VoiceInfo 
                { 
                    Id = v.VoiceInfo.Name, 
                    Name = v.VoiceInfo.Name, 
                    Language = v.VoiceInfo.Culture.Name 
                })
                .ToList();
        }
        catch
        {
            return Array.Empty<VoiceInfo>();
        }
    }

    public void Speak(string text, string? voiceId)
    {
        if (_disposed) return;

        try
        {
            if (!string.IsNullOrEmpty(voiceId))
            {
                try
                {
                    _synth.SelectVoice(voiceId);
                }
                catch
                {
                    // Fallback to default if the voice cannot be loaded
                }
            }

            // SpeakAsync automatically queues speech requests sequentially.
            _synth.SpeakAsync(text);
        }
        catch
        {
            // Ignored to prevent crashes if audio output is busy/missing
        }
    }

    public void StopAll()
    {
        try
        {
            _synth.SpeakAsyncCancelAll();
        }
        catch
        {
            // Ignored
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopAll();
        _synth.Dispose();
    }

    private static void EnableOneCoreVoices()
    {
        try
        {
            using var sourceKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens");
            if (sourceKey == null) return;

            using var destKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Speech\Voices\Tokens");
            if (destKey == null) return;

            foreach (var subKeyName in sourceKey.GetSubKeyNames())
            {
                using var existing = destKey.OpenSubKey(subKeyName);
                if (existing != null) continue; // Already copied

                using var sourceSubKey = sourceKey.OpenSubKey(subKeyName);
                if (sourceSubKey == null) continue;

                using var destSubKey = destKey.CreateSubKey(subKeyName);
                if (destSubKey == null) continue;

                CopyRegistryKey(sourceSubKey, destSubKey);
            }
        }
        catch
        {
            // Best effort registry copy
        }
    }

    private static void CopyRegistryKey(Microsoft.Win32.RegistryKey source, Microsoft.Win32.RegistryKey destination)
    {
        foreach (var valueName in source.GetValueNames())
        {
            var val = source.GetValue(valueName);
            if (val != null)
            {
                destination.SetValue(valueName, val, source.GetValueKind(valueName));
            }
        }

        foreach (var subKeyName in source.GetSubKeyNames())
        {
            using var sourceSubKey = source.OpenSubKey(subKeyName);
            using var destSubKey = destination.CreateSubKey(subKeyName);
            if (sourceSubKey != null && destSubKey != null)
            {
                CopyRegistryKey(sourceSubKey, destSubKey);
            }
        }
    }
}
