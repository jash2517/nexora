using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Nexora.Core;
using Nexora.Desktop.Themes;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using FolderBrowserDialog = System.Windows.Forms.FolderBrowserDialog;
using Orientation = System.Windows.Controls.Orientation;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public sealed class AiUsageModule : INexoraModule
{
    public string Id => "ai";
    public List<AiUsageProviderStatus> Statuses { get; } = [];
    public event Action? Changed;
    private ModuleContext? _ctx;
    private int _gen;

    public async Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        if (_ctx?.Generation != _gen) return;
        var claude = await ProbeCliAsync("claude", "Claude Code", ct).ConfigureAwait(false);
        var codex = await ProbeCliAsync("codex", "Codex CLI", ct).ConfigureAwait(false);
        if (_ctx?.Generation != _gen) return;
        Statuses.Clear();
        Statuses.Add(claude);
        Statuses.Add(codex);
        Changed?.Invoke();
    }

    private static async Task<AiUsageProviderStatus> ProbeCliAsync(string cmd, string name, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            var psi = new ProcessStartInfo(cmd)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("--version");
            using var p = Process.Start(psi);
            if (p is null) return new AiUsageProviderStatus(name, CapabilityStatus.unavailable, "CLI not detected", DateTimeOffset.UtcNow);
            var outTxt = (await p.StandardOutput.ReadToEndAsync(cts.Token).ConfigureAwait(false)).Trim();
            await p.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            return p.ExitCode == 0
                ? new AiUsageProviderStatus(name, CapabilityStatus.available, string.IsNullOrEmpty(outTxt) ? "Installed (quota unknown via CLI)" : $"{outTxt} · Quota via provider dashboard", DateTimeOffset.UtcNow)
                : new AiUsageProviderStatus(name, CapabilityStatus.unavailable, "Unavailable", DateTimeOffset.UtcNow);
        }
        catch
        {
            return new AiUsageProviderStatus(name, CapabilityStatus.unavailable, "CLI not installed locally", DateTimeOffset.UtcNow);
        }
    }

    public void OnVisibilityChanged(bool visible) { }
    public Task StopAsync(string reason, CancellationToken ct) { _gen++; Statuses.Clear(); _ctx?.UnregisterAll(); return Task.CompletedTask; }
}

public sealed class AiUsageModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12) };
    private readonly Button _refreshBtn = new() { Content = "Manual Refresh", Padding = new Thickness(10, 4, 10, 4), FontSize = 11.5 };
    private readonly StackPanel _list = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly AiUsageModule? _module;
    private ResolvedTheme? _lastTheme;

    public AiUsageModuleView(AiUsageModule? module)
    {
        _module = module;
        _refreshBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _refreshBtn.Click += async (_, _) => { if (_module is not null) await _module.RefreshAsync(); };

        var top = new DockPanel();
        DockPanel.SetDock(_refreshBtn, Dock.Right);
        top.Children.Add(_refreshBtn);
        top.Children.Add(new TextBlock { Text = "Consented AI CLI Monitor", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });

        var stack = new StackPanel();
        stack.Children.Add(top);
        stack.Children.Add(_list);
        _surface.Child = stack;
        Content = _surface;

        if (_module is not null) _module.Changed += () => Dispatcher.InvokeAsync(Refresh);
        Refresh();
    }

    private void Refresh()
    {
        _list.Children.Clear();
        var items = _module?.Statuses ?? [];
        foreach (var s in items)
        {
            var card = new Border { Background = _lastTheme?.ElevatedSurfaceBrush ?? Brushes.Transparent, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 3, 0, 3) };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = $"{s.ProviderName} · {s.Status}", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = _lastTheme?.TextPrimaryBrush ?? Brushes.White });
            sp.Children.Add(new TextBlock { Text = $"{s.Summary} (Checked {s.CheckedAtUtc.ToLocalTime():t})", FontSize = 11, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray, TextWrapping = TextWrapping.Wrap });
            card.Child = sp;
            _list.Children.Add(card);
        }
    }

    public void ApplyTheme(ResolvedTheme theme) { _lastTheme = theme; _surface.Background = theme.SurfaceBrush; _refreshBtn.Foreground = theme.TextPrimaryBrush; Refresh(); }
}

public sealed class DevDashboardModule(DeveloperConfigStore configStore) : INexoraModule
{
    public string Id => "devdashboard";
    public DeveloperConfigStore ConfigStore => configStore;
    public Dictionary<string, GitRepoStatus> RepoStatuses { get; } = new(StringComparer.Ordinal);
    public Dictionary<int, bool> PortStatuses { get; } = new();
    public event Action? Changed;
    private ModuleContext? _ctx;
    private int _gen;

    public async Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        await RefreshAllAsync(ct).ConfigureAwait(false);
    }

    public async Task RefreshAllAsync(CancellationToken ct = default)
    {
        if (_ctx?.Generation != _gen) return;
        foreach (var proj in configStore.Config.Projects.ToList())
        {
            var st = await GitInspector.ReadStatusAsync(proj.RootPath, ct).ConfigureAwait(false);
            if (_ctx?.Generation != _gen) return;
            RepoStatuses[proj.Id] = st;
            foreach (var port in proj.LocalPorts)
            {
                PortStatuses[port] = await LoopbackPortProbe.IsPortListeningAsync(port, ct).ConfigureAwait(false);
            }
        }
        Changed?.Invoke();
    }

    public void OnVisibilityChanged(bool visible) { }
    public Task StopAsync(string reason, CancellationToken ct) { _gen++; RepoStatuses.Clear(); PortStatuses.Clear(); _ctx?.UnregisterAll(); return Task.CompletedTask; }
}

public sealed class DevDashboardModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10) };
    private readonly Button _addRepoBtn = new() { Content = "Select Repo", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _refreshBtn = new() { Content = "Refresh", Padding = new Thickness(10, 4, 10, 4) };
    private readonly StackPanel _list = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly DevDashboardModule? _module;
    private ResolvedTheme? _lastTheme;

    public DevDashboardModuleView(DevDashboardModule? module)
    {
        _module = module;
        _addRepoBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _refreshBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");

        _addRepoBtn.Click += async (_, _) =>
        {
            using var dlg = new FolderBrowserDialog();
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && _module is not null)
            {
                if (_module.ConfigStore.TryAddProject(dlg.SelectedPath, [3000, 5173]))
                    await _module.RefreshAllAsync();
            }
        };
        _refreshBtn.Click += async (_, _) => { if (_module is not null) await _module.RefreshAllAsync(); };

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(_addRepoBtn);
        top.Children.Add(_refreshBtn);

        var stack = new StackPanel();
        stack.Children.Add(top);
        stack.Children.Add(new ScrollViewer { MaxHeight = 165, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _list });
        _surface.Child = stack;
        Content = _surface;

        if (_module is not null) _module.Changed += () => Dispatcher.InvokeAsync(Refresh);
        Refresh();
    }

    private void Refresh()
    {
        _list.Children.Clear();
        var projects = _module?.ConfigStore.Config.Projects ?? [];
        if (projects.Count == 0)
        {
            _list.Children.Add(new TextBlock { Text = "Select a local Git repository folder for read-only branch, dirty count, and localhost port status.", FontSize = 11.5, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray, TextWrapping = TextWrapping.Wrap });
            return;
        }

        foreach (var p in projects)
        {
            var card = new Border { Background = _lastTheme?.ElevatedSurfaceBrush ?? Brushes.Transparent, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 3, 0, 3) };
            var dock = new DockPanel();
            var openBtn = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "Folder", Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5 };
            openBtn.Click += (_, _) => { if (Directory.Exists(p.RootPath)) Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { p.RootPath } }); };
            DockPanel.SetDock(openBtn, Dock.Right);

            var sp = new StackPanel();
            _module!.RepoStatuses.TryGetValue(p.Id, out var st);
            var branchText = st?.Status == CapabilityStatus.available
                ? $"{p.DisplayName} · {st.BranchName} ({st.DirtyCount} dirty)"
                : $"{p.DisplayName} · {st?.ReasonCode ?? "Pending"}";
            sp.Children.Add(new TextBlock { Text = branchText, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _lastTheme?.TextPrimaryBrush ?? Brushes.White });
            if (st?.LastCommitSummary is not null)
                sp.Children.Add(new TextBlock { Text = st.LastCommitSummary, FontSize = 11, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray, TextTrimming = TextTrimming.CharacterEllipsis });

            dock.Children.Add(openBtn);
            dock.Children.Add(sp);
            card.Child = dock;
            _list.Children.Add(card);
        }
    }

    public void ApplyTheme(ResolvedTheme theme) { _lastTheme = theme; _surface.Background = theme.SurfaceBrush; _addRepoBtn.Foreground = theme.TextPrimaryBrush; _refreshBtn.Foreground = theme.TextPrimaryBrush; Refresh(); }
}
