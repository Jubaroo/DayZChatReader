using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DayZChatReader.Capture;

/// <summary>
/// Helpers for marshalling a CPU BGRA buffer onto the WPF dispatcher as a frozen BitmapSource.
/// </summary>
public static class FrameToBitmap
{
    public static BitmapSource ToFrozenBitmap(CapturedFrame frame)
    {
        var bmp = BitmapSource.Create(
            frame.Width,
            frame.Height,
            96, 96,
            PixelFormats.Bgra32,
            palette: null,
            frame.Bgra,
            frame.Stride);
        bmp.Freeze();
        return bmp;
    }

    public static BitmapSource ToFrozenBitmap(byte[] bgra, int width, int height)
    {
        int stride = width * 4;
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bgra, stride);
        bmp.Freeze();
        return bmp;
    }
}
