using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DayZChatReader.Capture;

public sealed record CapturableWindow(nint Hwnd, string Title, string ProcessName);

public static class ProcessPicker
{
    private const string DefaultDayZProcess = "DayZ_x64";

    public static CapturableWindow? FindByProcessName(string processName = DefaultDayZProcess)
    {
        // Try to find via window enumeration first (best for identifying the correct window)
        var windows = EnumerateTopLevelWindows();
        var found = windows.FirstOrDefault(w => string.Equals(w.ProcessName, processName, StringComparison.OrdinalIgnoreCase));
        if (found != null) return found;

        // Fallback: search processes directly
        try
        {
            var proc = Process.GetProcessesByName(processName).FirstOrDefault();
            if (proc != null && proc.MainWindowHandle != nint.Zero)
            {
                return new CapturableWindow(proc.MainWindowHandle, proc.MainWindowTitle, proc.ProcessName);
            }
        }
        catch { }

        return null;
    }

    public static IReadOnlyList<CapturableWindow> EnumerateTopLevelWindows()
    {
        var results = new List<CapturableWindow>();
        EnumWindows((hWnd, _) =>
        {
            var len = GetWindowTextLength(hWnd);
            if (len <= 0) return true;
            var sb = new StringBuilder(len + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            var title = sb.ToString();
            if (string.IsNullOrWhiteSpace(title)) return true;

            GetWindowThreadProcessId(hWnd, out int pid);
            string procName = "";
            try
            {
                using var p = Process.GetProcessById(pid);
                procName = p.ProcessName;
            }
            catch { }

            bool isPotentialGame = title.Contains("DayZ", StringComparison.OrdinalIgnoreCase) || 
                                   procName.Contains("DayZ", StringComparison.OrdinalIgnoreCase);

            if (!isPotentialGame)
            {
                if (!IsWindowVisible(hWnd)) return true;

                // DWM-cloaked windows (e.g. ApplicationFrameHost UWP shells) pass IsWindowVisible
                // but cannot be captured by Windows.Graphics.Capture. Skip them.
                if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;

                // Filter out windows with no size.
                if (!GetWindowRect(hWnd, out var rect) || rect.Right <= rect.Left || rect.Bottom <= rect.Top)
                    return true;
            }

            results.Add(new CapturableWindow(hWnd, title, procName));
            return true;
        }, nint.Zero);

        // Sort results to prioritize potential game windows (e.g. title contains "DayZ")
        return results
            .OrderByDescending(w => w.Title.Contains("DayZ", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);
    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hWnd, out Rect lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowThreadProcessId(nint hWnd, out int lpdwProcessId);

    private const int DWMWA_CLOAKED = 14;

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint hWnd, int dwAttribute, out int pvAttribute, int cbAttribute);
}
