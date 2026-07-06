using System.Diagnostics;
using DayZChatReader.Capture;
using DayZChatReader.Config;
using DayZChatReader.Logging;
using DayZChatReader.Ocr;
using DayZChatReader.Vision;

namespace DayZChatReader.Pipeline;

public sealed class ChatExtractor : IDisposable
{
    private readonly AppConfig _config;
    private readonly IOcrEngine _ocr;
    private readonly ChatLogStore _log;
    private readonly FramePreprocessor _preproc;
    private readonly LineDeduplicator _dedup = new();
    private readonly Stopwatch _gate = Stopwatch.StartNew();
    private int _busy;
    private bool _paused;
    private bool _disposed;

    public event Action<string>? Diagnostic;
    public event Action<int>? OcrTickMs;

    public bool Paused
    {
        get => _paused;
        set => _paused = value;
    }

    public ChatExtractor(AppConfig config, IOcrEngine ocr, ChatLogStore log)
    {
        _config = config;
        _ocr = ocr;
        _log = log;
        _preproc = new FramePreprocessor(config.OcrUpscale);
    }

    public void Submit(CapturedFrame frame)
    {
        if (_paused || _disposed) return;
        if (_config.ChatRegion is not { } region) return;

        // Throttle by configured fps.
        double minIntervalMs = 1000.0 / Math.Max(1.0, _config.OcrMaxFps);
        if (_gate.Elapsed.TotalMilliseconds < minIntervalMs) return;

        // Drop frames if a previous OCR is still in flight.
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return;
        _gate.Restart();

        var crop = FrameCropper.Crop(frame, region);
        if (crop is null)
        {
            Interlocked.Exchange(ref _busy, 0);
            return;
        }

        _ = Task.Run(() => RunOcr(crop.Value.bgra, crop.Value.width, crop.Value.height));
    }

    private async Task RunOcr(byte[] bgra, int width, int height)
    {
        try
        {
            var sw = Stopwatch.StartNew();
            using var pre = _preproc.Process(bgra, width, height);
            var lines = await _ocr.RecognizeAsync(pre.Binary).ConfigureAwait(false);
            sw.Stop();
            OcrTickMs?.Invoke((int)sw.ElapsedMilliseconds);

            foreach (var line in lines)
            {
                if (line.AvgConfidence < _config.MinLineConfidence)
                {
                    Diagnostic?.Invoke($"OCR ignored low conf ({line.AvgConfidence:F2}): {line.Text}");
                    continue;
                }
                var norm = LineDeduplicator.Normalize(line.Text);
                if (string.IsNullOrWhiteSpace(norm)) continue;

                if (_config.Blacklist.Any(k => norm.Contains(k, StringComparison.OrdinalIgnoreCase)))
                {
                    Diagnostic?.Invoke($"OCR blacklisted: {norm}");
                    continue;
                }
                
                if (!_dedup.TryAdd(norm))
                {
                    Diagnostic?.Invoke($"OCR ignored dup: {norm}");
                    continue;
                }

                Diagnostic?.Invoke($"OCR matched: {norm}");
                _log.Append(new ChatEntry
                {
                    Text = norm,
                    Confidence = line.AvgConfidence,
                    Channel = ChatChannelGuess.Unknown,
                });
            }
        }
        catch (Exception ex)
        {
            Diagnostic?.Invoke($"OCR error: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preproc.Dispose();
    }
}
