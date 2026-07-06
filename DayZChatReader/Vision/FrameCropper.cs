using DayZChatReader.Capture;
using DayZChatReader.Config;

namespace DayZChatReader.Vision;

public static class FrameCropper
{
    /// <summary>
    /// Returns a new BGRA buffer containing only the specified fractional region of the frame.
    /// </summary>
    public static (byte[] bgra, int width, int height)? Crop(CapturedFrame frame, FractionalRect region)
    {
        var (x, y, w, h) = ChatRegion.ToFramePixels(region, frame.Width, frame.Height);
        if (w <= 0 || h <= 0) return null;

        int dstStride = w * 4;
        var dst = new byte[dstStride * h];
        for (int row = 0; row < h; row++)
        {
            int srcOffset = (y + row) * frame.Stride + x * 4;
            int dstOffset = row * dstStride;
            Buffer.BlockCopy(frame.Bgra, srcOffset, dst, dstOffset, dstStride);
        }
        return (dst, w, h);
    }
}
