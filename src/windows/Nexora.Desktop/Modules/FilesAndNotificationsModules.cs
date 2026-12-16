using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using Nexora.Core;
using Nexora.Desktop.Themes;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using DragDropEffects = System.Windows.DragDropEffects;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using Orientation = System.Windows.Controls.Orientation;
using Rectangle = System.Windows.Shapes.Rectangle;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public sealed class FileTrayModule(string downloadDir) : INexoraModule
{
    public string Id => "filetray";
    public FileTrayStore Store { get; } = new();
    public LanShareServer ShareServer { get; } = new(new FileTrayStore(), downloadDir);
    private LanShareServer? _boundServer;
    private ModuleContext? _ctx;

    public event Action? Changed;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _boundServer ??= new LanShareServer(Store, downloadDir);
        _boundServer.FileUploaded += path =>
        {
            Store.AddReference(path);
            Changed?.Invoke();
        };
        context.RegisterPage();
        return Task.CompletedTask;
    }

    public LanShareServer ActiveServer => _boundServer ?? ShareServer;

    public LanShareSessionInfo StartLanShare()
    {
        var session = ActiveServer.Start(15);
        _ctx?.PublishActivity(new ActivityCandidate("act.fileshare", Id, "LAN Share Active", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), session.ExpiresAtUtc.ToUnixTimeMilliseconds()));
        Changed?.Invoke();
        return session;
    }

    public void StopLanShare()
    {
        ActiveServer.Stop();
        Changed?.Invoke();
    }

    public void OnVisibilityChanged(bool visible) { }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        ActiveServer.Stop();
        _ctx?.UnregisterAll();
        return Task.CompletedTask;
    }
}

public sealed class FileTrayModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10), AllowDrop = true };
    private readonly Button _addBtn = new() { Content = "Add File", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _shareBtn = new() { Content = "Phone Share (QR)", Padding = new Thickness(10, 4, 10, 4) };
    private readonly TextBlock _hintText = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
    private readonly Canvas _qrCanvas = new() { Width = 92, Height = 92, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 10, 0) };
    private readonly StackPanel _listPanel = new();
    private readonly FileTrayModule? _module;
    private ResolvedTheme? _lastTheme;

    public FileTrayModuleView(FileTrayModule? module)
    {
        _module = module;
        _addBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");

        _surface.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        _surface.Drop += (_, e) =>
        {
            if (e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files && _module is not null)
            {
                foreach (var f in files) _module.Store.AddReference(f);
                Refresh();
            }
        };

        _addBtn.Click += (_, _) =>
        {
            var dlg = new OpenFileDialog { Multiselect = true };
            if (dlg.ShowDialog() == true && _module is not null)
            {
                foreach (var f in dlg.FileNames) _module.Store.AddReference(f);
                Refresh();
            }
        };

        _shareBtn.Click += (_, _) =>
        {
            if (_module is null) return;
            if (_module.ActiveServer.CurrentSession is null) _module.StartLanShare();
            else _module.StopLanShare();
            Refresh();
        };

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(_addBtn);
        top.Children.Add(_shareBtn);

        var bodyRow = new DockPanel();
        DockPanel.SetDock(_qrCanvas, Dock.Left);
        bodyRow.Children.Add(_qrCanvas);
        bodyRow.Children.Add(new ScrollViewer { MaxHeight = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _listPanel });

        var stack = new StackPanel();
        stack.Children.Add(top);
        stack.Children.Add(_hintText);
        stack.Children.Add(bodyRow);
        _surface.Child = stack;
        Content = _surface;

        if (_module is not null) _module.Changed += () => Dispatcher.InvokeAsync(Refresh);
        Refresh();
    }

    private void Refresh()
    {
        _listPanel.Children.Clear();
        var session = _module?.ActiveServer.CurrentSession;
        if (session is not null)
        {
            _shareBtn.Content = "Stop Share";
            _hintText.Text = $"Trusted LAN HTTP (unencrypted): {session.ShareUrl}";
            RenderQr(session.ShareUrl);
            _qrCanvas.Visibility = Visibility.Visible;
        }
        else
        {
            _shareBtn.Content = "Phone Share (QR)";
            _hintText.Text = "Drop files here or click Add File. Start Phone Share to send/receive over local Wi-Fi.";
            _qrCanvas.Visibility = Visibility.Collapsed;
        }

        var items = _module?.Store.Items ?? [];
        if (items.Count == 0)
        {
            _listPanel.Children.Add(new TextBlock { Text = "Tray is empty", FontSize = 12, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray });
            return;
        }

        foreach (var item in items)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var rm = new Button
            {
                Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"),
                Content = "✕", Padding = new Thickness(6, 2, 6, 2), FontSize = 10.5
            };
            rm.Click += (_, _) => { _module?.Store.RemoveReference(item.Id); Refresh(); };
            DockPanel.SetDock(rm, Dock.Right);

            var openBtn = new Button
            {
                Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"),
                Content = "Reveal", Padding = new Thickness(8, 2, 8, 2), FontSize = 10.5, Margin = new Thickness(0, 0, 4, 0)
            };
            openBtn.Click += (_, _) =>
            {
                if (File.Exists(item.SourcePath))
                    Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { $"/select,{item.SourcePath}" } });
            };
            DockPanel.SetDock(openBtn, Dock.Right);

            row.Children.Add(rm);
            row.Children.Add(openBtn);
            row.Children.Add(new TextBlock
            {
                Text = item.Exists ? item.FileName : $"{item.FileName} (Missing)",
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = item.Exists ? (_lastTheme?.TextPrimaryBrush ?? Brushes.White) : (_lastTheme?.ErrorBrush ?? Brushes.Salmon),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            _listPanel.Children.Add(row);
        }
    }

    private void RenderQr(string url)
    {
        _qrCanvas.Children.Clear();
        bool[,] matrix;
        try { matrix = QrMatrixGenerator.Encode(url); }
        catch { return; }

        var n = matrix.GetLength(0);
        var cell = _qrCanvas.Width / (n + 2);
        _qrCanvas.Children.Add(new Rectangle { Width = _qrCanvas.Width, Height = _qrCanvas.Height, Fill = Brushes.White, RadiusX = 6, RadiusY = 6 });
        for (var r = 0; r < n; r++)
        for (var c = 0; c < n; c++)
        {
            if (!matrix[r, c]) continue;
            var rect = new Rectangle { Width = cell, Height = cell, Fill = Brushes.Black };
            Canvas.SetLeft(rect, (c + 1) * cell);
            Canvas.SetTop(rect, (r + 1) * cell);
            _qrCanvas.Children.Add(rect);
        }
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _lastTheme = theme;
        _surface.Background = theme.SurfaceBrush;
        _hintText.Foreground = theme.TextSecondaryBrush;
        _addBtn.Foreground = theme.TextPrimaryBrush;
        _shareBtn.Background = theme.AccentBrush;
        _shareBtn.Foreground = theme.AccentForegroundBrush;
        _shareBtn.BorderBrush = theme.AccentBrush;
        Refresh();
    }
}
