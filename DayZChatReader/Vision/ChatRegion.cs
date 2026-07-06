using System.Runtime.InteropServices;
using System.Windows;
using DayZChatReader.Config;

namespace DayZChatReader.Vision;

public static class ChatRegion
{
    /// <summary>
    /// Translates a screen-space pixel rectangle into a fractional rectangle (0..1)
    /// relative to the captured window's bounding box (RECT from GetWindowRect).
    /// Returns null if the rectangle is outside the window or invalid.
    /// </summary>
    public static FractionalRect? FromScreenRect(nint hwnd, Rect screenPx)
    {
        if (!GetWindowRect(hwnd, out RECT wr)) return null;
        double winW = wr.Right - wr.Left;
        double winH = wr.Bottom - wr.Top;
        if (winW <= 0 || winH <= 0) return null;

        double localX = screenPx.X - wr.Left;
        double localY = screenPx.Y - wr.Top;
        double localW = screenPx.Width;
        double localH = screenPx.Height;

        // Clamp to window bounds.
        double x = Math.Max(0, localX);
        double y = Math.Max(0, localY);
        double maxX = Math.Min(winW, localX + localW);
        double maxY = Math.Min(winH, localY + localH);
        double w = maxX - x;
        double h = maxY - y;
        if (w <= 0 || h <= 0) return null;

        var frac = new FractionalRect(x / winW, y / winH, w / winW, h / winH);
        return frac.IsValid ? frac : null;
    }

    /// <summary>
    /// Maps a fractional region back into pixel coordinates within a captured frame
    /// (frame size = captured window content size).
    /// </summary>
    public static (int X, int Y, int W, int H) ToFramePixels(FractionalRect r, int frameWidth, int frameHeight)
    {
        int x = (int)Math.Round(r.X * frameWidth);
        int y = (int)Math.Round(r.Y * frameHeight);
        int w = (int)Math.Round(r.Width * frameWidth);
        int h = (int)Math.Round(r.Height * frameHeight);
        x = Math.Clamp(x, 0, Math.Max(0, frameWidth - 1));
        y = Math.Clamp(y, 0, Math.Max(0, frameHeight - 1));
        w = Math.Clamp(w, 1, frameWidth - x);
        h = Math.Clamp(h, 1, frameHeight - y);
        return (x, y, w, h);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(nint hWnd, out RECT lpRect);
}
