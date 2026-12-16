using System.Windows;
using Microsoft.Win32;
using Nexora.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using SystemColors = System.Windows.SystemColors;
using ThemeMode = Nexora.Core.ThemeMode;

namespace Nexora.Desktop.Themes;

public sealed record ResolvedTheme(
    Brush ShellBrush,
    Brush SurfaceBrush,
    Brush ElevatedSurfaceBrush,
    Brush SubtleFillBrush,
    Brush TextPrimaryBrush,
    Brush TextSecondaryBrush,
    Brush DividerBrush,
    Brush AccentBrush,
    Brush AccentForegroundBrush,
    Brush AccentSoftBrush,
    Brush BorderBrush,
    Brush HybridTopBlackBrush,
    Brush SuccessBrush,
    Brush WarningBrush,
    Brush ErrorBrush,
    bool UseGlassBackdrop,
    bool IsHighContrast,
    double FontScale,
    double CornerRadius,
    int BorderWidth);

public static class ThemeResolver
{
    public static ResolvedTheme Resolve(GeneralSettings settings)
    {
        if (SystemParameters.HighContrast)
        {
            return new ResolvedTheme(
                SystemColors.WindowBrush,
                SystemColors.ControlBrush,
                SystemColors.ControlBrush,
                SystemColors.ControlLightBrush,
                SystemColors.WindowTextBrush,
                SystemColors.GrayTextBrush,
                SystemColors.ActiveBorderBrush,
                SystemColors.HighlightBrush,
                SystemColors.HighlightTextBrush,
                SystemColors.HighlightBrush,
                SystemColors.ActiveBorderBrush,
                SystemColors.WindowBrush,
                SystemColors.HighlightBrush,
                SystemColors.HighlightBrush,
                SystemColors.HighlightBrush,
                UseGlassBackdrop: false,
                IsHighContrast: true,
                FontScale: settings.CustomAppearance.FontScale / 100.0,
                CornerRadius: Math.Clamp(settings.CustomAppearance.CornerRadius, 4, 24),
                BorderWidth: Math.Max(1, settings.CustomAppearance.BorderWidth));
        }

        var isLight = settings.Theme switch
        {
            ThemeMode.light => true,
            ThemeMode.dark => false,
            ThemeMode.system => IsWindowsLightTheme(),
            _ => false
        };

        var glassRequested = settings.Material is MaterialPreset.glass or MaterialPreset.hybrid;
        var opacity = settings.CustomAppearance.Opacity / 100.0;
        var alphaByte = (byte)Math.Clamp((int)Math.Round((glassRequested ? Math.Min(opacity, 0.88) : opacity) * 255.0), 140, 255);

        if (settings.Theme == ThemeMode.custom)
        {
            var c = settings.CustomAppearance;
            var accent = BrushFromHex(c.AccentHex, "#34D399");
            var isAccentLight = GetLuminance(accent.Color) > 0.42;
            var accentFg = BrushFromHex(isAccentLight ? "#09090B" : "#FFFFFF", "#09090B");
            var accentSoft = BrushWithAlpha(accent.Color, 46);
            var surfaceCol = ParseColor(c.SurfaceHex, "#141418");
            var isSurfaceLight = GetLuminance(surfaceCol) > 0.5;
            var elevated = ShiftLightness(surfaceCol, isSurfaceLight ? -12 : 12, 248);
            var subtle = BrushFromHex(isSurfaceLight ? "#000000" : "#FFFFFF", "#FFFFFF", 18);

            return new ResolvedTheme(
                BrushFromHex(c.BackgroundHex, "#09090B", alphaByte),
                BrushFromHex(c.SurfaceHex, "#141418", 248),
                elevated,
                subtle,
                BrushFromHex(c.TextPrimaryHex, "#F5F5F7"),
                BrushFromHex(c.TextSecondaryHex, "#A6A6AE"),
                BrushFromHex(c.BorderHex, "#2A2A32", 185),
                accent,
                accentFg,
                accentSoft,
                BrushFromHex(c.BorderHex, "#303038", 220),
                BrushFromHex(c.BackgroundHex, "#09090B"),
                BrushFromHex("#63C98D", "#63C98D"),
                BrushFromHex("#E2BB82", "#E2BB82"),
                BrushFromHex("#ED9691", "#ED9691"),
                glassRequested,
                false,
                c.FontScale / 100.0,
                c.CornerRadius,
                c.BorderWidth);
        }

        if (isLight)
        {
            var accent = BrushFromHex("#285B9B", "#285B9B");
            return new ResolvedTheme(
                BrushFromHex("#F5F5F7", "#F5F5F7", glassRequested ? (byte)228 : (byte)255),
                BrushFromHex("#FFFFFF", "#FFFFFF", 252),
                BrushFromHex("#EBEBF0", "#EBEBF0", 252),
                BrushFromHex("#000000", "#000000", 14),
                BrushFromHex("#17171A", "#17171A"),
                BrushFromHex("#5A5A63", "#5A5A63"),
                BrushFromHex("#000000", "#000000", 24),
                accent,
                BrushFromHex("#FFFFFF", "#FFFFFF"),
                BrushWithAlpha(accent.Color, 36),
                BrushFromHex("#000000", "#000000", 28),
                BrushFromHex("#09090B", "#09090B"),
                BrushFromHex("#217A4B", "#217A4B"),
                BrushFromHex("#A56700", "#A56700"),
                BrushFromHex("#C23B35", "#C23B35"),
                glassRequested,
                false,
                settings.CustomAppearance.FontScale / 100.0,
                settings.CustomAppearance.CornerRadius,
                settings.CustomAppearance.BorderWidth);
        }

        var darkAccent = BrushFromHex("#8AB4FF", "#8AB4FF");
        return new ResolvedTheme(
            BrushFromHex("#08080A", "#08080A", glassRequested ? (byte)216 : (byte)255),
            BrushFromHex("#141418", "#141418", 248),
            BrushFromHex("#1C1C22", "#1C1C22", 248),
            BrushFromHex("#FFFFFF", "#FFFFFF", 16),
            BrushFromHex("#F5F5F7", "#F5F5F7"),
            BrushFromHex("#9E9EA9", "#9E9EA9"),
            BrushFromHex("#FFFFFF", "#FFFFFF", 20),
            darkAccent,
            BrushFromHex("#09090B", "#09090B"),
            BrushWithAlpha(darkAccent.Color, 44),
            BrushFromHex("#FFFFFF", "#FFFFFF", 26),
            BrushFromHex("#08080A", "#08080A"),
            BrushFromHex("#6CD49B", "#6CD49B"),
            BrushFromHex("#E6BC7B", "#E6BC7B"),
            BrushFromHex("#F28B82", "#F28B82"),
            glassRequested,
            false,
            settings.CustomAppearance.FontScale / 100.0,
            settings.CustomAppearance.CornerRadius,
            settings.CustomAppearance.BorderWidth);
    }

    public static void ApplyToAppResources(ResolvedTheme theme)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;
        app.Resources["NexoraAccentBrush"] = theme.AccentBrush;
        app.Resources["NexoraAccentSoftBrush"] = theme.AccentSoftBrush;
        app.Resources["NexoraAccentForegroundBrush"] = theme.AccentForegroundBrush;
        app.Resources["NexoraSurfaceBrush"] = theme.SurfaceBrush;
        app.Resources["NexoraElevatedBrush"] = theme.ElevatedSurfaceBrush;
        app.Resources["NexoraBorderBrush"] = theme.BorderBrush;
        app.Resources["NexoraTextPrimaryBrush"] = theme.TextPrimaryBrush;
        app.Resources["NexoraTextSecondaryBrush"] = theme.TextSecondaryBrush;
    }

    private static Color ParseColor(string hex, string fallback)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return (Color)ColorConverter.ConvertFromString(fallback); }
    }

    private static SolidColorBrush BrushWithAlpha(Color baseColor, byte alpha)
    {
        var c = Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B);
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static SolidColorBrush ShiftLightness(Color baseColor, int delta, byte alpha)
    {
        byte ClampByte(int v) => (byte)Math.Clamp(v, 0, 255);
        var c = Color.FromArgb(alpha, ClampByte(baseColor.R + delta), ClampByte(baseColor.G + delta), ClampByte(baseColor.B + delta));
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static double GetLuminance(Color c) =>
        (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    public static SolidColorBrush BrushFromHex(string hex, string fallback, byte alpha = 255)
    {
        Color color;
        try { color = (Color)ColorConverter.ConvertFromString(hex); }
        catch { color = (Color)ColorConverter.ConvertFromString(fallback); }
        color.A = alpha;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static bool IsWindowsLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val) return val == 1;
        }
        catch { }
        return false;
    }
}
