using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Nexora.Core;
using Nexora.Desktop.Themes;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public sealed class TasksModule(string filePath, Dispatcher dispatcher) : INexoraModule
{
    public string Id => "tasks";
    public TaskStore Store { get; } = new(filePath);
    public event Action? Changed;

    private ModuleContext? _ctx;
    private DispatcherTimer? _reminderTimer;
    private int _gen;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        dispatcher.Invoke(() =>
        {
            _reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _reminderTimer.Tick += (_, _) => ReconcileReminders();
            context.Instrumentation.ActiveTimers[Id] = 1;
            _reminderTimer.Start();
        });
        ReconcileReminders();
        return Task.CompletedTask;
    }

    public void ReconcileReminders()
    {
        if (_ctx?.Generation != _gen) return;
        var due = Store.CollectDueReminders(DateTimeOffset.UtcNow);
        if (due.Count > 0)
        {
            var label = due.Count == 1 ? $"Task due: {due[0].Title}" : $"{due.Count} tasks due";
            _ctx.PublishActivity(new ActivityCandidate($"act.tasks.{due[0].Id}", Id, label, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeMilliseconds()));
            Changed?.Invoke();
        }
    }

    public void NotifyChanged() => Changed?.Invoke();
    public void OnVisibilityChanged(bool visible) { }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        _gen++;
        dispatcher.Invoke(() => { _reminderTimer?.Stop(); _reminderTimer = null; });
        _ctx?.UnregisterAll();
        return Task.CompletedTask;
    }
}

public sealed class TasksModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10) };
    private readonly TextBox _inputBox = new() { ToolTip = "New task title" };
    private readonly Button _addBtn = new() { Content = "Add", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(6, 0, 0, 0) };
    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
    private readonly StackPanel _list = new();
    private readonly TasksModule? _module;
    private string _filter = "today";
    private ResolvedTheme? _lastTheme;

    public TasksModuleView(TasksModule? module)
    {
        _module = module;
        _inputBox.Style = (Style)System.Windows.Application.Current.FindResource("NexoraTextBoxStyle");
        _inputBox.Tag = "Add a task and press Enter…";
        _addBtn.Click += (_, _) => AddTask();
        _inputBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) AddTask(); };

        var addRow = new DockPanel();
        DockPanel.SetDock(_addBtn, Dock.Right);
        addRow.Children.Add(_addBtn);
        addRow.Children.Add(_inputBox);

        var stack = new StackPanel();
        stack.Children.Add(addRow);
        stack.Children.Add(_tabs);
        stack.Children.Add(new ScrollViewer { MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _list });
        _surface.Child = stack;
        Content = _surface;

        if (_module is not null) _module.Changed += () => Dispatcher.InvokeAsync(Refresh);
        Refresh();
    }

    private void AddTask()
    {
        if (_module is null) return;
        if (_module.Store.TryAdd(_inputBox.Text, TaskPriority.medium, DateTimeOffset.UtcNow))
        {
            _inputBox.Text = string.Empty;
            Refresh();
        }
    }

    private void Refresh()
    {
        _tabs.Children.Clear();
        foreach (var (k, lbl) in new[] { ("today", "Today"), ("upcoming", "Upcoming"), ("completed", "Completed") })
        {
            var sel = _filter == k;
            var btn = new Button
            {
                Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"),
                Content = lbl, FontSize = 11, Padding = new Thickness(9, 3, 9, 3), Margin = new Thickness(0, 0, 4, 0),
                Background = sel ? (_lastTheme?.ElevatedSurfaceBrush ?? Brushes.DarkGray) : Brushes.Transparent,
                Foreground = sel ? (_lastTheme?.AccentBrush ?? Brushes.LightBlue) : (_lastTheme?.TextSecondaryBrush ?? Brushes.Gray)
            };
            btn.Click += (_, _) => { _filter = k; Refresh(); };
            _tabs.Children.Add(btn);
        }

        _list.Children.Clear();
        if (_module is null) return;
        var filtered = _module.Store.Tasks.Where(t => _filter switch
        {
            "completed" => t.Completed,
            "upcoming" => !t.Completed && t.DueAtUtc > DateTimeOffset.UtcNow.AddDays(1),
            _ => !t.Completed
        }).ToList();

        if (filtered.Count == 0)
        {
            _list.Children.Add(new TextBlock { Text = "All done here ✓", FontSize = 12, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray });
            return;
        }

        foreach (var t in filtered.Take(20))
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var del = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "✕", Padding = new Thickness(6, 2, 6, 2), FontSize = 10 };
            del.Click += (_, _) => { _module.Store.Delete(t.Id); Refresh(); };
            DockPanel.SetDock(del, Dock.Right);

            var cb = new CheckBox
            {
                Content = t.Title, IsChecked = t.Completed,
                Foreground = _lastTheme?.TextPrimaryBrush ?? Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            cb.Click += (_, _) => { _module.Store.ToggleComplete(t.Id); Refresh(); };
            row.Children.Add(del);
            row.Children.Add(cb);
            _list.Children.Add(row);
        }
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _lastTheme = theme;
        _surface.Background = theme.SurfaceBrush;
        _addBtn.Background = theme.AccentBrush;
        _addBtn.Foreground = theme.AccentForegroundBrush;
        _addBtn.BorderBrush = theme.AccentBrush;
        Refresh();
    }
}

public sealed class HabitsModule(string filePath) : INexoraModule
{
    public string Id => "habits";
    public HabitStore Store { get; } = new(filePath);
    private ModuleContext? _ctx;
    public Task StartAsync(ModuleContext context, CancellationToken ct) { _ctx = context; context.RegisterPage(); return Task.CompletedTask; }
    public void OnVisibilityChanged(bool visible) { }
    public Task StopAsync(string reason, CancellationToken ct) { _ctx?.UnregisterAll(); return Task.CompletedTask; }
}

public sealed class HabitsModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12) };
    private readonly TextBlock _waterLbl = new() { FontSize = 15, FontWeight = FontWeights.Bold };
    private readonly TextBlock _goalSub = new() { FontSize = 11.5, Margin = new Thickness(0, 2, 0, 8) };
    private readonly Border _barBg = new() { Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 0, 12) };
    private readonly Border _barFill = new() { Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
    private readonly Button _add250 = new() { Content = "+250 mL", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _add500 = new() { Content = "+500 mL", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _undoBtn = new() { Content = "Undo", Padding = new Thickness(10, 5, 10, 5) };
    private readonly HabitsModule? _module;

    public HabitsModuleView(HabitsModule? module)
    {
        _module = module;
        _undoBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _barBg.Child = _barFill;

        _add250.Click += (_, _) => { _module?.Store.TryLogAmount(HabitStore.WaterHabitId, 250, DateOnly.FromDateTime(DateTime.Now)); Refresh(); };
        _add500.Click += (_, _) => { _module?.Store.TryLogAmount(HabitStore.WaterHabitId, 500, DateOnly.FromDateTime(DateTime.Now)); Refresh(); };
        _undoBtn.Click += (_, _) => { _module?.Store.UndoLastLog(HabitStore.WaterHabitId, DateOnly.FromDateTime(DateTime.Now)); Refresh(); };

        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(_add250);
        btns.Children.Add(_add500);
        btns.Children.Add(_undoBtn);

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(_waterLbl);
        stack.Children.Add(_goalSub);
        stack.Children.Add(_barBg);
        stack.Children.Add(btns);
        _surface.Child = stack;
        Content = _surface;
        Refresh();
    }

    private void Refresh()
    {
        if (_module is null) return;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var total = _module.Store.GetTotalForDate(HabitStore.WaterHabitId, today);
        var goal = _module.Store.WaterTargetMl;
        _waterLbl.Text = $"{total} / {goal} mL";
        _goalSub.Text = "Personal daily hydration target";
        _barFill.Width = Math.Clamp(total / Math.Max(1.0, goal), 0, 1) * 320;
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _surface.Background = theme.SurfaceBrush;
        _waterLbl.Foreground = theme.TextPrimaryBrush;
        _goalSub.Foreground = theme.TextSecondaryBrush;
        _barBg.Background = theme.SubtleFillBrush;
        _barFill.Background = theme.AccentBrush;
        _add250.Background = theme.AccentBrush;
        _add250.Foreground = theme.AccentForegroundBrush;
        _add500.Background = theme.ElevatedSurfaceBrush;
        _add500.Foreground = theme.TextPrimaryBrush;
        _undoBtn.Foreground = theme.TextSecondaryBrush;
    }
}
