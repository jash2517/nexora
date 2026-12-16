using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Nexora.Core;
using Nexora.Desktop.Themes;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using ComboBox = System.Windows.Controls.ComboBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public interface IThemedModuleView
{
    void ApplyTheme(ResolvedTheme theme);
}

public static class ModuleIcons
{
    public static string GetGlyph(string id) => id switch
    {
        "media" => "\uE8D6",
        "volume" => "\uE767",
        "stats" => "\uE9D9",
        "colorpicker" => "\uEF3C",
        "filetray" => "\uE8B7",
        "clipboard" => "\uE77F",
        "note" => "\uE70B",
        "timer" => "\uE916",
        "tasks" => "\uE73E",
        "habits" => "\uEC42",
        "assistant" => "\uE945",
        "ai" => "\uE9D2",
        "devdashboard" => "\uE90F",
        _ => "\uE71D"
    };
}

public sealed class MediaModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10, 14, 10) };
    private readonly Border _artTile = new() { Width = 62, Height = 62, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 14, 0), ClipToBounds = true };
    private readonly Image _artImage = new() { Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed };
    private readonly TextBlock _artGlyph = new() { FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), Text = "\uE8D6", FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title = new() { FontSize = 14.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _artist = new() { FontSize = 12, Margin = new Thickness(0, 1, 0, 7), TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button _prevBtn = new() { Content = "\uE892", FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), Width = 32, Height = 32, Padding = new Thickness(0) };
    private readonly Button _playBtn = new() { Content = "\uE768", FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), Width = 34, Height = 34, Padding = new Thickness(0), Margin = new Thickness(8, 0, 8, 0) };
    private readonly Button _nextBtn = new() { Content = "\uE893", FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), Width = 32, Height = 32, Padding = new Thickness(0) };
    private readonly Slider _seekSlider = new() { Minimum = 0, Maximum = 100, Value = 0, Margin = new Thickness(0, 6, 0, 2) };
    private readonly TextBlock _timeLeft = new() { FontSize = 11 };
    private readonly TextBlock _timeRight = new() { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right };
    private MediaModule? _module;
    private bool _suppressSeek;
    private TimeSpan _duration;

    public MediaModuleView(MediaModule? module, bool demoMode)
    {
        _module = module;
        _artTile.Background = new LinearGradientBrush(Color.FromRgb(28, 30, 38), Color.FromRgb(16, 17, 22), 45);
        var artGrid = new Grid();
        artGrid.Children.Add(_artGlyph);
        artGrid.Children.Add(_artImage);
        _artTile.Child = artGrid;

        _prevBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _nextBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");

        _prevBtn.Click += async (_, _) => { if (_module is not null) await _module.Provider.PreviousAsync(); };
        _playBtn.Click += async (_, _) => { if (_module is not null) await _module.Provider.PlayPauseAsync(); };
        _nextBtn.Click += async (_, _) => { if (_module is not null) await _module.Provider.NextAsync(); };
        _seekSlider.PreviewMouseLeftButtonUp += async (_, _) =>
        {
            if (_module is not null && _duration.TotalSeconds > 0 && !_suppressSeek)
                await _module.Provider.SeekAsync(TimeSpan.FromSeconds(_seekSlider.Value));
        };

        var controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        controls.Children.Add(_prevBtn);
        controls.Children.Add(_playBtn);
        controls.Children.Add(_nextBtn);

        var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        infoStack.Children.Add(_title);
        infoStack.Children.Add(_artist);
        infoStack.Children.Add(controls);

        var topRow = new DockPanel();
        DockPanel.SetDock(_artTile, Dock.Left);
        topRow.Children.Add(_artTile);
        topRow.Children.Add(infoStack);

        var times = new DockPanel();
        DockPanel.SetDock(_timeLeft, Dock.Left);
        times.Children.Add(_timeLeft);
        times.Children.Add(_timeRight);

        var outer = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        outer.Children.Add(topRow);
        outer.Children.Add(_seekSlider);
        outer.Children.Add(times);

        _surface.Child = outer;
        Content = _surface;

        if (_module is not null)
        {
            _module.SnapshotChanged += snap => Dispatcher.InvokeAsync(() => Render(snap));
            _ = _module.Provider.GetCurrentAsync().ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) Dispatcher.InvokeAsync(() => Render(t.Result));
            });
        }
        else if (demoMode)
        {
            Render(new MediaSessionSnapshot(CapabilityStatus.available, "demo", DemoSnapshotData.Sample.MediaTitle,
                DemoSnapshotData.Sample.MediaArtist, null, MediaPlaybackState.playing,
                TimeSpan.FromSeconds(84), TimeSpan.FromSeconds(222), true, true, true, true));
        }
        else
        {
            Render(MediaSessionSnapshot.Empty());
        }
    }

    private void Render(MediaSessionSnapshot snap)
    {
        if (string.IsNullOrWhiteSpace(snap.Title))
        {
            _title.Text = snap.Status == CapabilityStatus.unavailable ? "Media Unavailable" : "Nothing Playing";
            _artist.Text = snap.ReasonCode ?? "Play audio or video in any app to control it here";
            _playBtn.Content = "\uE768";
            _prevBtn.IsEnabled = false;
            _playBtn.IsEnabled = false;
            _nextBtn.IsEnabled = false;
            _seekSlider.IsEnabled = false;
            _seekSlider.Value = 0;
            _timeLeft.Text = "0:00";
            _timeRight.Text = "0:00";
            _artImage.Visibility = Visibility.Collapsed;
            _artGlyph.Visibility = Visibility.Visible;
            return;
        }

        _title.Text = snap.Title;
        _artist.Text = snap.Artist ?? snap.SourceAppId ?? "Unknown Artist";
        _playBtn.Content = snap.PlaybackState == MediaPlaybackState.playing ? "\uE769" : "\uE768";
        _prevBtn.IsEnabled = snap.CanPrevious;
        _playBtn.IsEnabled = snap.CanPlayPause;
        _nextBtn.IsEnabled = snap.CanNext;

        _duration = snap.Duration;
        _suppressSeek = true;
        _seekSlider.IsEnabled = snap.CanSeek && snap.Duration.TotalSeconds > 0;
        _seekSlider.Maximum = Math.Max(1, snap.Duration.TotalSeconds);
        _seekSlider.Value = Math.Clamp(snap.Position.TotalSeconds, 0, _seekSlider.Maximum);
        _suppressSeek = false;
        _timeLeft.Text = FormatTime(snap.Position);
        _timeRight.Text = FormatTime(snap.Duration);

        if (snap.ArtworkBytes is { Length: > 0 })
        {
            try
            {
                using var ms = new MemoryStream(snap.ArtworkBytes);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 128;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                _artImage.Source = bmp;
                _artImage.Visibility = Visibility.Visible;
                _artGlyph.Visibility = Visibility.Collapsed;
            }
            catch
            {
                _artImage.Visibility = Visibility.Collapsed;
                _artGlyph.Visibility = Visibility.Visible;
            }
        }
        else
        {
            _artImage.Visibility = Visibility.Collapsed;
            _artGlyph.Visibility = Visibility.Visible;
        }
    }

    private static string FormatTime(TimeSpan ts) =>
        ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");

    public void ApplyTheme(ResolvedTheme theme)
    {
        _surface.Background = theme.SurfaceBrush;
        if (theme.ElevatedSurfaceBrush is SolidColorBrush elev && theme.ShellBrush is SolidColorBrush sh)
        {
            _artTile.Background = new LinearGradientBrush(elev.Color, sh.Color, 45);
        }
        _artGlyph.Foreground = theme.AccentBrush;
        _title.Foreground = theme.TextPrimaryBrush;
        _artist.Foreground = theme.TextSecondaryBrush;
        _playBtn.Background = theme.AccentBrush;
        _playBtn.Foreground = theme.AccentForegroundBrush;
        _playBtn.BorderBrush = theme.AccentBrush;
        _timeLeft.Foreground = theme.TextSecondaryBrush;
        _timeRight.Foreground = theme.TextSecondaryBrush;
    }
}

public sealed class VolumeModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 10) };
    private readonly TextBlock _deviceLabel = new() { FontSize = 12.5, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _percentLabel = new() { FontSize = 24, FontWeight = FontWeights.Bold };
    private readonly Slider _slider = new() { Minimum = 0, Maximum = 100, Value = 50, Margin = new Thickness(0, 6, 0, 8) };
    private readonly Button _muteBtn = new() { Content = "Mute", Padding = new Thickness(14, 4, 14, 4), MinHeight = 28, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _fixedHint = new() { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Visibility = Visibility.Collapsed };
    private readonly VolumeModule? _module;
    private bool _suppressSlider;
    private bool _isMuted;

    public VolumeModuleView(VolumeModule? module, bool demoMode)
    {
        _module = module;
        _muteBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");

        _slider.ValueChanged += async (_, e) =>
        {
            var pct = (int)Math.Round(e.NewValue);
            _percentLabel.Text = _isMuted ? "Muted" : $"{pct}%";
            if (!_suppressSlider && _module is not null)
                await _module.Coordinator.SetVolumeAsync(pct);
        };
        _muteBtn.Click += async (_, _) =>
        {
            if (_module is not null) await _module.Coordinator.SetMutedAsync(!_isMuted);
        };

        var header = new DockPanel();
        DockPanel.SetDock(_deviceLabel, Dock.Left);
        _deviceLabel.VerticalAlignment = VerticalAlignment.Center;
        _percentLabel.HorizontalAlignment = HorizontalAlignment.Right;
        header.Children.Add(_deviceLabel);
        header.Children.Add(_percentLabel);

        var footer = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(_muteBtn, Dock.Left);
        footer.Children.Add(_muteBtn);
        footer.Children.Add(_fixedHint);

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(header);
        stack.Children.Add(_slider);
        stack.Children.Add(footer);

        _surface.Child = stack;
        Content = _surface;

        if (_module is not null)
        {
            _module.SnapshotChanged += snap => Dispatcher.InvokeAsync(() => Render(snap));
            Render(_module.Coordinator.Latest);
        }
        else if (demoMode)
        {
            Render(new AudioSnapshot(CapabilityStatus.available, DemoSnapshotData.Sample.VolumePercent, false, false, "demo", "Studio Headphones (Demo)", []));
        }
    }

    private void Render(AudioSnapshot snap)
    {
        if (snap.Status != CapabilityStatus.available)
        {
            _deviceLabel.Text = "No Audio Output";
            _percentLabel.Text = "—";
            _slider.IsEnabled = false;
            _muteBtn.IsEnabled = false;
            return;
        }

        _isMuted = snap.IsMuted;
        _deviceLabel.Text = snap.ActiveDeviceName ?? "Default Output";
        _muteBtn.Content = snap.IsMuted ? "Unmute" : "Mute";
        _slider.IsEnabled = !snap.IsFixedVolume;
        _muteBtn.IsEnabled = !snap.IsFixedVolume;
        _fixedHint.Text = "Fixed-volume output";
        _fixedHint.Visibility = snap.IsFixedVolume ? Visibility.Visible : Visibility.Collapsed;

        _suppressSlider = true;
        _slider.Value = snap.VolumePercent;
        _suppressSlider = false;
        _percentLabel.Text = snap.IsMuted ? "Muted" : $"{snap.VolumePercent}%";
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _surface.Background = theme.SurfaceBrush;
        _deviceLabel.Foreground = theme.TextSecondaryBrush;
        _percentLabel.Foreground = theme.TextPrimaryBrush;
        _muteBtn.Foreground = theme.TextPrimaryBrush;
        _fixedHint.Foreground = theme.WarningBrush;
    }
}

public sealed class StatsModuleView : UserControl, IThemedModuleView
{
    private readonly List<(Border Card, TextBlock Label, TextBlock Value, TextBlock Sub, Border BarBg, Border BarFill)> _tiles = [];

    public StatsModuleView(StatsModule? module, bool demoMode)
    {
        var grid = new Grid { Margin = new Thickness(4, 0, 4, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        string[] labels = ["CPU", "MEMORY", "BATTERY"];
        for (var i = 0; i < 3; i++)
        {
            var card = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12), Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 2 ? 0 : 4, 0) };
            var lbl = new TextBlock { Text = labels[i], FontSize = 11, FontWeight = FontWeights.SemiBold };
            var val = new TextBlock { Text = "—", FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 2) };
            var sub = new TextBlock { Text = "", FontSize = 10.5, Margin = new Thickness(0, 0, 0, 8), TextTrimming = TextTrimming.CharacterEllipsis };
            var bg = new Border { Height = 4, CornerRadius = new CornerRadius(2) };
            var fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            bg.Child = fill;

            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            s.Children.Add(lbl);
            s.Children.Add(val);
            s.Children.Add(sub);
            s.Children.Add(bg);
            card.Child = s;
            Grid.SetColumn(card, i);
            grid.Children.Add(card);
            _tiles.Add((card, lbl, val, sub, bg, fill));
        }

        Content = grid;

        if (module is not null)
        {
            module.SnapshotChanged += snap => Dispatcher.InvokeAsync(() => Render(snap));
        }
        else if (demoMode)
        {
            Render(new SystemStatsSnapshot(CapabilityStatus.available, DemoSnapshotData.Sample.CpuPercent,
                DemoSnapshotData.Sample.MemoryUsedGb, DemoSnapshotData.Sample.MemoryTotalGb, 88, true, true, 142.5, 38.2, null, DateTimeOffset.UtcNow));
        }
    }

    private void Render(SystemStatsSnapshot snap)
    {
        var cpu = snap.CpuPercent ?? 0;
        _tiles[0].Value.Text = snap.CpuPercent.HasValue ? $"{cpu:0}%" : "Unavailable";
        _tiles[0].Sub.Text = snap.NetDownKbps.HasValue ? $"↓{snap.NetDownKbps:0} ↑{snap.NetUpKbps:0} KB/s" : "Temp unavailable";
        _tiles[0].BarFill.Width = Math.Clamp(cpu / 100.0, 0, 1) * 90;

        var used = snap.MemoryUsedGb ?? 0;
        var total = snap.MemoryTotalGb ?? 1;
        _tiles[1].Value.Text = snap.MemoryUsedGb.HasValue ? $"{used:0.0} GB" : "Unavailable";
        _tiles[1].Sub.Text = snap.MemoryTotalGb.HasValue ? $"of {total:0.0} GB RAM" : "";
        _tiles[1].BarFill.Width = Math.Clamp(used / Math.Max(0.1, total), 0, 1) * 90;

        if (snap.BatteryPresent && snap.BatteryPercent.HasValue)
        {
            _tiles[2].Value.Text = $"{snap.BatteryPercent}%";
            _tiles[2].Sub.Text = snap.IsCharging == true ? "Plugged in" : "On battery";
            _tiles[2].BarFill.Width = Math.Clamp(snap.BatteryPercent.Value / 100.0, 0, 1) * 90;
        }
        else
        {
            _tiles[2].Value.Text = "AC Power";
            _tiles[2].Sub.Text = "No battery";
            _tiles[2].BarFill.Width = 0;
        }
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        foreach (var t in _tiles)
        {
            t.Card.Background = theme.SurfaceBrush;
            t.Label.Foreground = theme.TextSecondaryBrush;
            t.Value.Foreground = theme.TextPrimaryBrush;
            t.Sub.Foreground = theme.TextSecondaryBrush;
            t.BarBg.Background = theme.SubtleFillBrush;
            t.BarFill.Background = theme.AccentBrush;
        }
    }
}

public sealed class ModulePlaceholderView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 14, 18, 14) };
    private readonly TextBlock _badge = new() { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
    private readonly TextBlock _title = new() { FontSize = 15.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 5) };
    private readonly TextBlock _body = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
    private readonly Button _actionBtn = new() { HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 6, 14, 6) };

    public ModulePlaceholderView(string badge, string title, string body, string? actionLabel = null, Action? onAction = null)
    {
        _badge.Text = badge;
        _title.Text = title;
        _body.Text = body;

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(_badge);
        stack.Children.Add(_title);
        stack.Children.Add(_body);

        if (!string.IsNullOrWhiteSpace(actionLabel) && onAction is not null)
        {
            _actionBtn.Content = actionLabel;
            _actionBtn.Click += (_, _) => onAction();
            stack.Children.Add(_actionBtn);
        }

        _surface.Child = stack;
        Content = _surface;
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _surface.Background = theme.SurfaceBrush;
        _badge.Foreground = theme.AccentBrush;
        _title.Foreground = theme.TextPrimaryBrush;
        _body.Foreground = theme.TextSecondaryBrush;
        _actionBtn.Background = theme.AccentBrush;
        _actionBtn.Foreground = theme.AccentForegroundBrush;
        _actionBtn.BorderBrush = theme.AccentBrush;
    }
}
