using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace DayZChatReader.Capture;

/// <summary>
/// Wraps Windows.Graphics.Capture for a single HWND and surfaces frames as CPU-side BGRA buffers.
/// </summary>
public sealed class WindowsGraphicsCapture : IDisposable
{
    private readonly object _gate = new();
    private ID3D11Device? _d3dDevice;
    private ID3D11DeviceContext? _d3dContext;
    private IDirect3DDevice? _winrtDevice;
    private GraphicsCaptureItem? _item;
    private Direct3D11CaptureFramePool? _framePool;
    private GraphicsCaptureSession? _session;
    private Windows.Graphics.SizeInt32 _poolSize;
    private bool _disposed;

    public event Action<CapturedFrame>? FrameArrived;
    public event Action<Exception>? CaptureFailed;
    public event Action? CaptureClosed;

    public bool IsRunning { get; private set; }

    public string CaptureDescription { get; private set; } = "Not capturing";

    public void Start(nint hwnd)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(WindowsGraphicsCapture));
        if (!GraphicsCaptureSession.IsSupported())
        {
            throw new NotSupportedException("Windows Graphics Capture is not supported on this system (requires Windows 10 version 1803 or newer).");
        }
        Stop();

        try
        {
            (_d3dDevice, _winrtDevice) = Direct3D11Helper.CreateDevice();
            _d3dContext = _d3dDevice.ImmediateContext;
            
            try
            {
                _item = CaptureItemInterop.CreateItemForWindow(hwnd);
                CaptureDescription = "Window";
            }
            catch (Exception ex) when (ex.Message.Contains("0x80070005") || ex.Message.Contains("HRESULT 0x") || ex.Message.Contains("failed (0x"))
            {
                // Fallback to monitor capture if window capture is blocked (e.g. exclusive fullscreen)
                var hMonitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (hMonitor != nint.Zero)
                {
                    _item = CaptureItemInterop.CreateForMonitor(hMonitor);
                    CaptureDescription = "Monitor (Fullscreen Fallback)";
                }
                else throw;
            }

            InitializeCapture(_item);
        }
        catch
        {
            Stop();
            CaptureDescription = "Failed";
            throw;
        }
    }

    public void StartMonitor(nint hmonitor)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(WindowsGraphicsCapture));
        Stop();

        try
        {
            (_d3dDevice, _winrtDevice) = Direct3D11Helper.CreateDevice();
            _d3dContext = _d3dDevice.ImmediateContext;
            _item = CaptureItemInterop.CreateForMonitor(hmonitor);
            CaptureDescription = "Monitor";
            InitializeCapture(_item);
        }
        catch
        {
            Stop();
            CaptureDescription = "Failed";
            throw;
        }
    }

    private void InitializeCapture(GraphicsCaptureItem item)
    {
        _poolSize = item.Size;
        _framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(
            _winrtDevice,
            DirectXPixelFormat.B8G8R8A8UIntNormalized,
            numberOfBuffers: 2,
            size: _poolSize);

        _framePool.FrameArrived += OnFrameArrived;
        item.Closed += OnItemClosed;

        _session = _framePool.CreateCaptureSession(item);
        TryDisableBorder(_session);
        _session.StartCapture();
        IsRunning = true;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, uint dwFlags);

    private const uint MONITOR_DEFAULTTONEAREST = 2;

    public void Stop()
    {
        lock (_gate)
        {
            IsRunning = false;
            if (_framePool != null) _framePool.FrameArrived -= OnFrameArrived;
            if (_item != null) _item.Closed -= OnItemClosed;
            _session?.Dispose(); _session = null;
            _framePool?.Dispose(); _framePool = null;
            _item = null;
            _winrtDevice = null;
            _d3dContext = null;
            _d3dDevice?.Dispose(); _d3dDevice = null;
        }
    }

    private void OnItemClosed(GraphicsCaptureItem sender, object args)
    {
        Stop();
        CaptureClosed?.Invoke();
    }

    private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
    {
        try
        {
            using var frame = sender.TryGetNextFrame();
            if (frame == null) return;

            using var sourceTex = Direct3D11Helper.GetTexture(frame.Surface);
            if (sourceTex == null || _d3dDevice == null || _d3dContext == null) return;

            var desc = sourceTex.Description;
            int texW = (int)desc.Width;
            int texH = (int)desc.Height;
            // Recreate frame pool when window resizes.
            if (texW != _poolSize.Width || texH != _poolSize.Height)
            {
                _poolSize = new Windows.Graphics.SizeInt32 { Width = texW, Height = texH };
                _framePool!.Recreate(_winrtDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _poolSize);
                return;
            }

            // Create a CPU-readable staging texture and copy into it.
            var stagingDesc = new Texture2DDescription
            {
                Width = (uint)texW,
                Height = (uint)texH,
                MipLevels = 1,
                ArraySize = 1,
                Format = Vortice.DXGI.Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Staging,
                BindFlags = BindFlags.None,
                CPUAccessFlags = CpuAccessFlags.Read,
                MiscFlags = ResourceOptionFlags.None,
            };

            using var staging = _d3dDevice.CreateTexture2D(stagingDesc);
            _d3dContext.CopyResource(staging, sourceTex);

            var mapped = _d3dContext.Map(staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
            try
            {
                int width = texW;
                int height = texH;
                int dstStride = width * 4;
                var buffer = new byte[dstStride * height];
                unsafe
                {
                    byte* src = (byte*)mapped.DataPointer;
                    fixed (byte* dst = buffer)
                    {
                        for (int y = 0; y < height; y++)
                        {
                            Buffer.MemoryCopy(
                                src + y * mapped.RowPitch,
                                dst + y * dstStride,
                                dstStride,
                                dstStride);
                        }
                    }
                }

                FrameArrived?.Invoke(new CapturedFrame
                {
                    Width = width,
                    Height = height,
                    Stride = dstStride,
                    Bgra = buffer,
                });
            }
            finally
            {
                _d3dContext.Unmap(staging, 0);
            }
        }
        catch (Exception ex)
        {
            CaptureFailed?.Invoke(ex);
        }
    }

    private static void TryDisableBorder(GraphicsCaptureSession session)
    {
        try
        {
            if (GraphicsCaptureSession.IsSupported() &&
                Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent(
                    "Windows.Graphics.Capture.GraphicsCaptureSession", "IsBorderRequired"))
            {
                session.IsBorderRequired = false;
            }
        }
        catch
        {
            // Best-effort; pre-Win11 systems silently skip.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
