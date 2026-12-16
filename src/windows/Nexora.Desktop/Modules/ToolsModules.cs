using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Nexora.Core;
using Nexora.Desktop.Providers;
using Nexora.Desktop.Themes;
using Button = System.Windows.Controls.Button;
using Clipboard = System.Windows.Clipboard;
using Color = System.Windows.Media.Color;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public sealed class ColorPickerModule : INexoraModule
{
    public string Id => "colorpicker";
    public SwatchHistory History { get; } = new();
    private ModuleContext? _ctx;
    public Task StartAsync(ModuleContext context, CancellationToken ct) { _ctx = context; context.RegisterPage(); return Task.CompletedTask; }
    public void OnVisibilityChanged(bool visible) { }
    public Task StopAsync(string reason, CancellationToken ct) { _ctx?.UnregisterAll(); return Task.CompletedTask; }
}

public sealed class ColorPickerModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12) };
    private readonly Border _previewBox = new() { Width = 48, Height = 48, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 12, 0) };
    private readonly TextBlock _hexLabel = new() { Text = "No color picked", FontSize = 15.5, FontWeight = FontWeights.Bold };
    private readonly TextBlock _hintLabel = new() { Text = "Click Pick Color, then click any pixel (Esc cancels)", FontSize = 11.5 };
    private readonly Button _pickBtn = new() { Content = "Pick Color", Padding = new Thickness(14, 6, 14, 6) };
    private readonly WrapPanel _swatchesPanel = new() { Margin = new Thickness(0, 12, 0, 0) };
    private readonly ColorPickerModule? _module;

    public ColorPickerModuleView(ColorPickerModule? module)
    {
        _module = module;
        _previewBox.Background = ThemeResolver.BrushFromHex("#1C1C22", "#1C1C22");
        _pickBtn.Click += (_, _) => ScreenPixelSamplerOverlay.PickOnce(OnPickedColor);

        var top = new DockPanel();
        DockPanel.SetDock(_previewBox, Dock.Left);
        DockPanel.SetDock(_pickBtn, Dock.Right);
        _pickBtn.VerticalAlignment = VerticalAlignment.Center;
        top.Children.Add(_previewBox);
        top.Children.Add(_pickBtn);
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(_hexLabel);
        info.Children.Add(_hintLabel);
        top.Children.Add(info);

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(top);
        stack.Children.Add(_swatchesPanel);
        _surface.Child = stack;
        Content = _surface;
        RefreshSwatches();
    }

    private void OnPickedColor(Color? c)
    {
        if (!c.HasValue) return;
        var swatch = _module?.History.AddSample(c.Value.R, c.Value.G, c.Value.B)
                     ?? new ColorSwatch($"#{c.Value.R:X2}{c.Value.G:X2}{c.Value.B:X2}", c.Value.R, c.Value.G, c.Value.B, DateTimeOffset.UtcNow);
        _previewBox.Background = new SolidColorBrush(c.Value);
        _hexLabel.Text = $"{swatch.Hex} (Copied)";
        try { Clipboard.SetText(swatch.Hex); } catch { }
        RefreshSwatches();
    }

    private void RefreshSwatches()
    {
        _swatchesPanel.Children.Clear();
        if (_module is null) return;
        foreach (var sw in _module.History.Items)
        {
            var chip = new Button
            {
                Width = 26, Height = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 6, 4),
                ToolTip = $"{sw.Hex} — click to copy",
                Background = new SolidColorBrush(Color.FromRgb(sw.R, sw.G, sw.B))
            };
            chip.Click += (_, _) =>
            {
                _hexLabel.Text = $"{sw.Hex} (Copied)";
                _previewBox.Background = chip.Background;
                try { Clipboard.SetText(sw.Hex); } catch { }
            };
            _swatchesPanel.Children.Add(chip);
        }
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _surface.Background = theme.SurfaceBrush;
        if (_module?.History.Items.Count == 0)
        {
            _previewBox.Background = theme.ElevatedSurfaceBrush;
        }
        _hexLabel.Foreground = theme.TextPrimaryBrush;
        _hintLabel.Foreground = theme.TextSecondaryBrush;
        _pickBtn.Background = theme.AccentBrush;
        _pickBtn.Foreground = theme.AccentForegroundBrush;
        _pickBtn.BorderBrush = theme.AccentBrush;
    }
}

public sealed class PomodoroModule(Dispatcher dispatcher) : INexoraModule
{
    public string Id => "timer";
    public PomodoroEngine Engine { get; } = new();
    public event Action<PomodoroSnapshot>? SnapshotChanged;
    private ModuleContext? _ctx;
    private DispatcherTimer? _timer;
    private int _gen;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        dispatcher.Invoke(() =>
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (_, _) => Tick();
        });
        EmitSnapshot();
        return Task.CompletedTask;
    }

    public void StartOrResume()
    {
        Engine.StartOrResume(DateTimeOffset.UtcNow);
        _timer?.Start();
        if (_ctx is not null) _ctx.Instrumentation.ActiveTimers[Id] = 1;
        EmitSnapshot();
    }

    public void Pause()
    {
        Engine.Pause(DateTimeOffset.UtcNow);
        _timer?.Stop();
        if (_ctx is not null) _ctx.Instrumentation.ActiveTimers[Id] = 0;
        EmitSnapshot();
    }

    public void Reset()
    {
        Engine.Reset();
        _timer?.Stop();
        if (_ctx is not null) _ctx.Instrumentation.ActiveTimers[Id] = 0;
        EmitSnapshot();
    }

    public void SelectPhase(PomodoroPhase phase)
    {
        Engine.SelectPhase(phase);
        _timer?.Stop();
        EmitSnapshot();
    }

    private void Tick()
    {
        if (_ctx?.Generation != _gen) return;
        var completed = Engine.Reconcile(DateTimeOffset.UtcNow);
        if (completed)
        {
            _timer?.Stop();
            _ctx.Instrumentation.ActiveTimers[Id] = 0;
            _ctx.PublishActivity(new ActivityCandidate("act.timer.done", Id, "Focus Complete ✓", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddSeconds(15).ToUnixTimeMilliseconds()));
        }
        EmitSnapshot();
    }

    private void EmitSnapshot()
    {
        var snap = Engine.GetSnapshot(DateTimeOffset.UtcNow);
        if (snap.RunState == PomodoroRunState.running)
        {
            _ctx?.PublishActivity(new ActivityCandidate("act.timer", Id, $"⏱ {(int)snap.Remaining.TotalMinutes:D2}:{snap.Remaining.Seconds:D2}", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        }
        SnapshotChanged?.Invoke(snap);
    }

    public void OnVisibilityChanged(bool visible) { }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        _gen++;
        dispatcher.Invoke(() => { _timer?.Stop(); _timer = null; });
        Engine.Reset();
        _ctx?.UnregisterAll();
        return Task.CompletedTask;
    }
}

public sealed class PomodoroModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 8, 14, 8) };
    private readonly TextBlock _phaseText = new() { FontSize = 10.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _clockText = new() { Text = "25:00", FontSize = 28, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 6) };
    private readonly Button _toggleBtn = new() { Content = "Start", Padding = new Thickness(18, 5, 18, 5), Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _resetBtn = new() { Content = "Reset", Padding = new Thickness(14, 5, 14, 5) };
    private readonly Button _focusChip = new() { Content = "25m", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _shortChip = new() { Content = "5m", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _longChip = new() { Content = "15m", Padding = new Thickness(10, 3, 10, 3) };
    private readonly PomodoroModule? _module;
    private PomodoroRunState _runState = PomodoroRunState.ready;

    public PomodoroModuleView(PomodoroModule? module)
    {
        _module = module;
        _resetBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _focusChip.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _shortChip.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _longChip.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");

        _toggleBtn.Click += (_, _) =>
        {
            if (_module is null) return;
            if (_runState == PomodoroRunState.running) _module.Pause();
            else _module.StartOrResume();
        };
        _resetBtn.Click += (_, _) => _module?.Reset();
        _focusChip.Click += (_, _) => _module?.SelectPhase(PomodoroPhase.focus);
        _shortChip.Click += (_, _) => _module?.SelectPhase(PomodoroPhase.shortBreak);
        _longChip.Click += (_, _) => _module?.SelectPhase(PomodoroPhase.longBreak);

        var presets = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 7) };
        presets.Children.Add(_focusChip);
        presets.Children.Add(_shortChip);
        presets.Children.Add(_longChip);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        actions.Children.Add(_toggleBtn);
        actions.Children.Add(_resetBtn);

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(_phaseText);
        stack.Children.Add(_clockText);
        stack.Children.Add(presets);
        stack.Children.Add(actions);
        _surface.Child = stack;
        Content = _surface;

        if (_module is not null)
        {
            _module.SnapshotChanged += s => Dispatcher.InvokeAsync(() => Render(s));
            Render(_module.Engine.GetSnapshot(DateTimeOffset.UtcNow));
        }
    }

    private void Render(PomodoroSnapshot snap)
    {
        _runState = snap.RunState;
        _phaseText.Text = snap.Phase switch
        {
            PomodoroPhase.shortBreak => "SHORT BREAK",
            PomodoroPhase.longBreak => "LONG BREAK",
            _ => "FOCUS SESSION"
        };
        _clockText.Text = $"{(int)snap.Remaining.TotalMinutes:D2}:{snap.Remaining.Seconds:D2}";
        _toggleBtn.Content = snap.RunState == PomodoroRunState.running ? "Pause" : snap.RunState == PomodoroRunState.paused ? "Resume" : "Start";
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _surface.Background = theme.SurfaceBrush;
        _phaseText.Foreground = theme.AccentBrush;
        _clockText.Foreground = theme.TextPrimaryBrush;
        _toggleBtn.Background = theme.AccentBrush;
        _toggleBtn.Foreground = theme.AccentForegroundBrush;
        _toggleBtn.BorderBrush = theme.AccentBrush;
        _resetBtn.Foreground = theme.TextPrimaryBrush;
        _focusChip.Foreground = theme.TextSecondaryBrush;
        _shortChip.Foreground = theme.TextSecondaryBrush;
        _longChip.Foreground = theme.TextSecondaryBrush;
    }
}
