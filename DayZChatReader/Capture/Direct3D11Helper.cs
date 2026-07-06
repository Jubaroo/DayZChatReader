using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using WinRT;

namespace DayZChatReader.Capture;

internal static class Direct3D11Helper
{
    [DllImport("d3d11.dll", ExactSpelling = true, CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint graphicsDevice);

    public static (ID3D11Device d3dDevice, Windows.Graphics.DirectX.Direct3D11.IDirect3DDevice winrtDevice) CreateDevice()
    {
        var featureLevels = new[]
        {
            FeatureLevel.Level_11_1,
            FeatureLevel.Level_11_0,
            FeatureLevel.Level_10_1,
        };

        DeviceCreationFlags flags = DeviceCreationFlags.BgraSupport;
        var result = D3D11.D3D11CreateDevice(
            adapter: null,
            DriverType.Hardware,
            flags,
            featureLevels,
            out ID3D11Device? device);
        result.CheckError();
        if (device is null) throw new InvalidOperationException("D3D11CreateDevice returned null device.");

        using var dxgi = device.QueryInterface<IDXGIDevice>();
        CreateDirect3D11DeviceFromDXGIDevice(dxgi.NativePointer, out nint graphicsDevicePtr);
        var winrtDevice = MarshalInterface<Windows.Graphics.DirectX.Direct3D11.IDirect3DDevice>.FromAbi(graphicsDevicePtr);
        Marshal.Release(graphicsDevicePtr);
        return (device, winrtDevice);
    }

    public static ID3D11Texture2D? GetTexture(Windows.Graphics.DirectX.Direct3D11.IDirect3DSurface surface)
    {
        var access = surface.As<IDirect3DDxgiInterfaceAccess>();
        if (access is null) return null;
        var texturePtr = access.GetInterface(typeof(ID3D11Texture2D).GUID);
        return texturePtr == 0 ? null : new ID3D11Texture2D(texturePtr);
    }

    [ComImport]
    [Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDirect3DDxgiInterfaceAccess
    {
        nint GetInterface([In] in Guid iid);
    }
}
