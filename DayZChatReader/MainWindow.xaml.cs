using System.Windows;
using DayZChatReader.Capture;
using DayZChatReader.Config;
using DayZChatReader.Logging;
using DayZChatReader.Ocr;
using DayZChatReader.Pipeline;
using DayZChatReader.Services;
using DayZChatReader.Vision;

namespace DayZChatReader;

public partial class MainWindow : Window
{
    private readonly AppConfig _config;
    private readonly ChatLogStore _log = new();
    private readonly WindowsGraphicsCapture _capture = new();
    private ChatExtractor? _extractor;
    private nint _attachedHwnd;
    private long _frameCount;
    private DateTime _statsAt = DateTime.UtcNow;
    private int _lastOcrMs;
    private readonly System.Windows.Threading.DispatcherTimer _autoAttachTimer;
    private readonly TtsReader _tts = new();

    public MainWindow()
    {
        InitializeComponent();
        _config = ConfigStore.Load();
        
        TtsCheckBox.IsChecked = _config.EnableTts;
        
        // Populate Voices
        var voices = TtsReader.GetVoices();
        VoiceComboBox.ItemsSource = voices;
        if (voices.Count > 0)
        {
            var selected = voices.FirstOrDefault(v => v.Id == _config.SelectedVoiceId) ?? voices[0];
            VoiceComboBox.SelectedItem = selected;
            _config.SelectedVoiceId = selected.Id;
        }

        // Populate Blacklist
        BlacklistTextBox.Text = string.Join(", ", _config.Blacklist);

        ChatList.ItemsSource = _log.Entries;
        _log.Entries.CollectionChanged += (_, e) =>
        {
            Dispatcher.BeginInvoke(() => LogScroll.ScrollToEnd());
            if (_config.EnableTts && e.NewItems != null)
            {
                foreach (ChatEntry item in e.NewItems)
                {
                    _tts.Speak(item.Text, _config.SelectedVoiceId);
                }
            }
        };
        
        _capture.FrameArrived += OnFrameArrived;
        _capture.CaptureFailed += OnCaptureFailed;
        _capture.CaptureClosed += OnCaptureClosed;
        
        // Setup Auto-Attach Timer
        _autoAttachTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _autoAttachTimer.Tick += OnAutoAttachTick;
        _autoAttachTimer.Start();

        Closed += (_, _) =>
        {
            _autoAttachTimer.Stop();
            _tts.Dispose();
            _capture.Dispose();
            _extractor?.Dispose();
        };
    }

    private void OnAttachClicked(object sender, RoutedEventArgs e)
    {
        var window = ProcessPicker.FindByProcessName(_config.TargetProcessName);
        if (window is null)
        {
            StatusText.Text = $"Process '{_config.TargetProcessName}' not found. Ensure DayZ is running and try again.";
            return;
        }

        try
        {
            _capture.Start(window.Hwnd);
            _attachedHwnd = window.Hwnd;
            EnsureExtractor();
            AttachButton.IsEnabled = false;
            DetachButton.IsEnabled = true;
            SetRegionButton.IsEnabled = true;
            PauseButton.IsEnabled = true;
            PreviewPlaceholder.Visibility = Visibility.Collapsed;
            StatusText.Text = $"Attached to {window.ProcessName} ({window.Title}) via {_capture.CaptureDescription}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Attach failed: {ex.Message}";
        }
    }

    private void OnDetachClicked(object sender, RoutedEventArgs e)
    {
        _capture.Stop();
        _attachedHwnd = 0;
        AttachButton.IsEnabled = true;
        DetachButton.IsEnabled = false;
        SetRegionButton.IsEnabled = false;
        PauseButton.IsEnabled = false;
        PreviewImage.Source = null;
        PreviewPlaceholder.Visibility = Visibility.Visible;
        StatusText.Text = "Detached";
        FrameStatsText.Text = "";
        
        // Resume searching for DayZ
        _autoAttachTimer.Start();
    }

    private void OnSetRegionClicked(object sender, RoutedEventArgs e)
    {
        if (_attachedHwnd == 0)
        {
            StatusText.Text = "Attach first.";
            return;
        }
        Hide();
        var picker = new RegionPicker { Owner = null };
        var ok = picker.ShowDialog();
        Show();

        if (ok != true || picker.ResultPixelRect is null) return;

        if (!DayZChatReader.Vision.ChatRegion.GetWindowRect(_attachedHwnd, out var wr))
        {
            StatusText.Text = "Failed to get window rect.";
            return;
        }
        var screenPx = picker.ResultPixelRect.Value;
        var frac = ChatRegion.FromScreenRect(_attachedHwnd, screenPx);
        if (frac is null)
        {
            StatusText.Text = $"Outside DayZ. ScreenPx: {screenPx.X},{screenPx.Y} {screenPx.Width}x{screenPx.Height} | WR: {wr.Left},{wr.Top} {wr.Right - wr.Left}x{wr.Bottom - wr.Top}";
            return;
        }
        _config.ChatRegion = frac;
        ConfigStore.Save(_config);
        StatusText.Text = $"Region set: W={frac.Width:P1}, H={frac.Height:P1} (ScreenPx: {screenPx.Width}x{screenPx.Height})";
    }

    private void OnPauseClicked(object sender, RoutedEventArgs e)
    {
        if (_extractor is null) return;
        _extractor.Paused = !_extractor.Paused;
        PauseButton.Content = _extractor.Paused ? "Resume OCR" : "Pause OCR";
        StatusText.Text = _extractor.Paused ? "OCR paused." : "OCR running.";
    }

    private void OnTtsClicked(object sender, RoutedEventArgs e)
    {
        _config.EnableTts = TtsCheckBox.IsChecked == true;
        ConfigStore.Save(_config);
        if (!_config.EnableTts)
        {
            _tts.StopAll();
        }
    }

    private void OnVoiceChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (VoiceComboBox.SelectedItem is VoiceInfo selected)
        {
            _config.SelectedVoiceId = selected.Id;
            ConfigStore.Save(_config);
        }
    }

    private void OnBlacklistChanged(object sender, RoutedEventArgs e)
    {
        var parts = BlacklistTextBox.Text
            .Split([','], StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => p.Length > 0)
            .ToList();
        
        _config.Blacklist = parts;
        ConfigStore.Save(_config);
    }

    private void OnAutoAttachTick(object? sender, EventArgs e)
    {
        if (_attachedHwnd != 0)
        {
            _autoAttachTimer.Stop();
            return;
        }

        var window = ProcessPicker.FindByProcessName(_config.TargetProcessName);
        if (window is not null)
        {
            _autoAttachTimer.Stop();
            OnAttachClicked(this, new RoutedEventArgs());
        }
    }

    private void EnsureExtractor()
    {
        if (_extractor != null) return;
        try
        {
            var ocr = new WindowsMediaOcrEngine();
            _extractor = new ChatExtractor(_config, ocr, _log);
            _extractor.OcrTickMs += ms => Interlocked.Exchange(ref _lastOcrMs, ms);
            _extractor.Diagnostic += msg =>
                Dispatcher.BeginInvoke(() => StatusText.Text = msg);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"OCR init failed: {ex.Message}";
        }
    }

    private void OnFrameArrived(CapturedFrame frame)
    {
        Interlocked.Increment(ref _frameCount);

        // Hand off to OCR pipeline first (cheap — it drops if busy).
        _extractor?.Submit(frame);

        // Compute the crop for thumbnail preview.
        (byte[] bgra, int w, int h)? crop = null;
        if (_config.ChatRegion is { } region)
        {
            crop = FrameCropper.Crop(frame, region);
        }

        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                PreviewImage.Source = FrameToBitmap.ToFrozenBitmap(frame);
                if (crop is { } c)
                {
                    CropPreviewImage.Source = FrameToBitmap.ToFrozenBitmap(c.bgra, c.w, c.h);
                }
                var now = DateTime.UtcNow;
                var dt = (now - _statsAt).TotalSeconds;
                if (dt >= 1.0)
                {
                    var fps = _frameCount / dt;
                    var ocrMs = Interlocked.CompareExchange(ref _lastOcrMs, 0, 0);
                    FrameStatsText.Text = $"{frame.Width}×{frame.Height} · {fps:F1} fps · OCR {ocrMs} ms";
                    _frameCount = 0;
                    _statsAt = now;
                }
            }
            catch
            {
                // Swallow to keep capture loop alive.
            }
        });
    }

    private void OnCaptureFailed(Exception ex)
    {
        Dispatcher.BeginInvoke(() => StatusText.Text = $"Capture error: {ex.Message}");
    }

    private void OnCaptureClosed()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_attachedHwnd != 0)
            {
                OnDetachClicked(this, new RoutedEventArgs());
                StatusText.Text = "Detached (Game Closed)";
            }
        });
    }
}
