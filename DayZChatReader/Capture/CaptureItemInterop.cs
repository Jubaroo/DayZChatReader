using System.Runtime.InteropServices;
using WinRT;

namespace DayZChatReader.Capture;

internal static unsafe class CaptureItemInterop
{
    // {3628E81B-3CAC-4C60-B7F4-23CE0E0C3356}
    private static readonly Guid IGraphicsCaptureItemInteropIid =
        new(0x3628E81B, 0x3CAC, 0x4C60, 0xB7, 0xF4, 0x23, 0xCE, 0x0E, 0x0C, 0x33, 0x56);

    // {79C3F95B-31F7-4EC2-A464-632EF5D30760}
    private static readonly Guid IGraphicsCaptureItemIid =
        new(0x79C3F95B, 0x31F7, 0x4EC2, 0xA4, 0x64, 0x63, 0x2E, 0xF5, 0xD3, 0x07, 0x60);

    public static Windows.Graphics.Capture.GraphicsCaptureItem CreateItemForWindow(nint hwnd)
    {
        // WGC requires a top-level (root) window — child or owned HWNDs return E_NOINTERFACE.
        var root = GetAncestor(hwnd, GA_ROOT);
        if (root != nint.Zero) hwnd = root;
        if (!IsWindow(hwnd))
            throw new InvalidOperationException($"HWND 0x{hwnd:X} is not a valid window.");

        // 1. Get the activation factory via CsWinRT.
        var factory = WinRT.ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem");

        // 2. Raw QueryInterface for the interop COM interface.
        var interopIid = IGraphicsCaptureItemInteropIid;
        int hr = Marshal.QueryInterface(factory.ThisPtr, in interopIid, out nint interopPtr);
        if (hr < 0)
            throw new InvalidOperationException($"QueryInterface for IGraphicsCaptureItemInterop failed (0x{hr:X8}).");

        try
        {
            // 3. Walk the COM vtable directly.
            var vtbl = *(nint**)interopPtr;
            var createForWindow =
                (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)vtbl[3];

            var itemIid = IGraphicsCaptureItemIid;
            nint itemPtr;
            int hrCreate = createForWindow(interopPtr, hwnd, &itemIid, &itemPtr);
            if (hrCreate < 0)
            {
                bool isAdmin = new System.Security.Principal.WindowsPrincipal(
                    System.Security.Principal.WindowsIdentity.GetCurrent())
                    .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);

                string adminHint = isAdmin 
                    ? " (Already running as Admin)" 
                    : " (Try running this app as Administrator)";

                throw new InvalidOperationException(
                    $"CreateForWindow(0x{hwnd:X}) failed (0x{hrCreate:X8}). " +
                    $"This often happens in Exclusive Fullscreen. The app will now try falling back to Monitor Capture. " +
                    $"If that also fails, ensure you are running as Administrator and DayZ is not minimized.{adminHint}");
            }

            try
            {
                return MarshalInterface<Windows.Graphics.Capture.GraphicsCaptureItem>.FromAbi(itemPtr);
            }
            finally
            {
                Marshal.Release(itemPtr);
            }
        }
        finally
        {
            Marshal.Release(interopPtr);
        }
    }

    public static Windows.Graphics.Capture.GraphicsCaptureItem CreateForMonitor(nint hmonitor)
    {
        var factory = WinRT.ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem");
        var interopIid = IGraphicsCaptureItemInteropIid;
        int hr = Marshal.QueryInterface(factory.ThisPtr, in interopIid, out nint interopPtr);
        if (hr < 0)
            throw new InvalidOperationException($"QueryInterface for IGraphicsCaptureItemInterop failed (0x{hr:X8}).");

        try
        {
            var vtbl = *(nint**)interopPtr;
            var createForMonitor =
                (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)vtbl[4];

            var itemIid = IGraphicsCaptureItemIid;
            nint itemPtr;
            int hrCreate = createForMonitor(interopPtr, hmonitor, &itemIid, &itemPtr);
            if (hrCreate < 0)
            {
                throw new InvalidOperationException($"CreateForMonitor(0x{hmonitor:X}) failed with HRESULT 0x{hrCreate:X8}.");
            }

            try
            {
                return MarshalInterface<Windows.Graphics.Capture.GraphicsCaptureItem>.FromAbi(itemPtr);
            }
            finally
            {
                Marshal.Release(itemPtr);
            }
        }
        finally
        {
            Marshal.Release(interopPtr);
        }
    }

    private const uint GA_ROOT = 2;


    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hWnd, uint gaFlags);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);
}
