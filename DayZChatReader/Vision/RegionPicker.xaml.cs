using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DayZChatReader.Vision;

public partial class RegionPicker : Window
{
    private Point? _start;

    /// <summary>Selected region in physical screen pixels (virtual desktop space). Null on cancel.</summary>
    public Rect? ResultPixelRect { get; private set; }

    public RegionPicker()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Span the entire virtual desktop (all monitors) using physical pixels.
        var (left, top, w, h) = GetVirtualScreenPixels();
        // WPF positions in DIPs; convert via this window's DPI.
        var src = PresentationSource.FromVisual(this)!.CompositionTarget!;
        var t = src.TransformFromDevice;
        var topLeft = t.Transform(new Point(left, top));
        var size = t.Transform(new Point(w, h));
        Left = topLeft.X;
        Top = topLeft.Y;
        Width = size.X;
        Height = size.Y;
        Topmost = true;
        Activate();
        Focus();
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        Focus();
        if (e.ChangedButton != MouseButton.Left) return;
        _start = e.GetPosition(RootGrid);
        Canvas.SetLeft(SelectionRect, _start.Value.X);
        Canvas.SetTop(SelectionRect, _start.Value.Y);
        SelectionRect.Width = 0;
        SelectionRect.Height = 0;
        SelectionRect.Visibility = Visibility.Visible;
        RootGrid.CaptureMouse();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_start is null) return;
        var p = e.GetPosition(RootGrid);
        var x = Math.Min(p.X, _start.Value.X);
        var y = Math.Min(p.Y, _start.Value.Y);
        Canvas.SetLeft(SelectionRect, x);
        Canvas.SetTop(SelectionRect, y);
        SelectionRect.Width = Math.Abs(p.X - _start.Value.X);
        SelectionRect.Height = Math.Abs(p.Y - _start.Value.Y);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_start is null) return;
        RootGrid.ReleaseMouseCapture();
        var end = e.GetPosition(RootGrid);
        var dipRect = new Rect(
            Math.Min(_start.Value.X, end.X),
            Math.Min(_start.Value.Y, end.Y),
            Math.Abs(end.X - _start.Value.X),
            Math.Abs(end.Y - _start.Value.Y));
        _start = null;

        if (dipRect.Width < 8 || dipRect.Height < 8)
        {
            SelectionRect.Visibility = Visibility.Collapsed;
            return;
        }

        // DIP → physical pixel via this window's DPI, plus offset to virtual screen origin.
        var src = PresentationSource.FromVisual(this)!.CompositionTarget!;
        var d = src.TransformToDevice;
        var topLeft = d.Transform(new Point(dipRect.X, dipRect.Y));
        var size = d.Transform(new Point(dipRect.Width, dipRect.Height));
        var (vsLeft, vsTop, _, _) = GetVirtualScreenPixels();
        ResultPixelRect = new Rect(vsLeft + topLeft.X, vsTop + topLeft.Y, size.X, size.Y);
        DialogResult = true;
        Close();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private static (int left, int top, int width, int height) GetVirtualScreenPixels()
    {
        const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77,
                  SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;
        return (
            GetSystemMetrics(SM_XVIRTUALSCREEN),
            GetSystemMetrics(SM_YVIRTUALSCREEN),
            GetSystemMetrics(SM_CXVIRTUALSCREEN),
            GetSystemMetrics(SM_CYVIRTUALSCREEN));
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);
}
