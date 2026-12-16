using System.Windows;
using System.Windows.Media;
using Nexora.Core;
using Screen = System.Windows.Forms.Screen;

namespace Nexora.Desktop.Infrastructure;

public sealed record DisplayMetrics(
    string DeviceName,
    RectValue DisplayBoundsDip,
    RectValue WorkAreaDip,
    Rect DisplayBoundsPx,
    double DpiScaleX,
    double DpiScaleY);

public static class DisplayPlacement
{
    public static DisplayMetrics GetPrimaryOrSelectedMetrics(Visual visual, string? preferredDeviceName = null)
    {
        var dpi = VisualTreeHelper.GetDpi(visual);
        var scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        var scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        var screen = Screen.AllScreens.FirstOrDefault(s =>
                         !string.IsNullOrEmpty(preferredDeviceName) &&
                         string.Equals(s.DeviceName, preferredDeviceName, StringComparison.OrdinalIgnoreCase))
                     ?? Screen.PrimaryScreen
                     ?? Screen.AllScreens.First();

        var b = screen.Bounds;
        var w = screen.WorkingArea;
        return new DisplayMetrics(
            screen.DeviceName,
            new RectValue(b.X / scaleX, b.Y / scaleY, b.Width / scaleX, b.Height / scaleY),
            new RectValue(w.X / scaleX, w.Y / scaleY, w.Width / scaleX, w.Height / scaleY),
            new Rect(b.X, b.Y, b.Width, b.Height),
            scaleX,
            scaleY);
    }

    public static IReadOnlyList<string> GetAvailableDisplayNames() =>
        Screen.AllScreens.Select(s => s.DeviceName).ToList();
}
