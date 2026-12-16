using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using Key = System.Windows.Input.Key;

namespace Nexora.Desktop.Providers;

/// <summary>
/// Explicit, user-invoked single-pixel screen sampler. No continuous capture or background screenshot hook.
/// </summary>
public sealed class ScreenPixelSamplerOverlay : Window
{
    private Action<Color?>? _callback;

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern uint GetPixel(IntPtr hdc, int nXPos, int nYPos);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    public static void PickOnce(Action<Color?> onResult)
    {
        var overlay = new ScreenPixelSamplerOverlay(onResult);
        overlay.Show();
        overlay.Activate();
    }

    private ScreenPixelSamplerOverlay(Action<Color?> callback)
    {
        _callback = callback;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        Topmost = true;
        ShowInTaskbar = false;
        Cursor = Cursors.Cross;
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        MouseLeftButtonDown += OnPickClick;
        MouseRightButtonDown += (_, _) => Finish(null);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Finish(null); };
        Deactivated += (_, _) => Finish(null);
    }

    private void OnPickClick(object sender, MouseButtonEventArgs e)
    {
        if (!GetCursorPos(out var pt))
        {
            Finish(null);
            return;
        }
        var hdc = GetDC(IntPtr.Zero);
        try
        {
            var pixel = GetPixel(hdc, pt.X, pt.Y);
            var r = (byte)(pixel & 0xFF);
            var g = (byte)((pixel >> 8) & 0xFF);
            var b = (byte)((pixel >> 16) & 0xFF);
            Finish(Color.FromRgb(r, g, b));
        }
        finally
        {
            _ = ReleaseDC(IntPtr.Zero, hdc);
        }
    }

    private void Finish(Color? sampled)
    {
        var cb = Interlocked.Exchange(ref _callback, null);
        if (cb is null) return;
        Close();
        cb(sampled);
    }
}
