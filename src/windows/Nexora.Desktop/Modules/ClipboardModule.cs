using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Nexora.Core;
using Nexora.Desktop.Themes;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Clipboard = System.Windows.Clipboard;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public sealed class ClipboardModule : INexoraModule
{
    public string Id => "clipboard";
    public ClipboardStore Store { get; } = new();
    public event Action? Changed;

    private HwndSource? _hwndSource;
    private ModuleContext? _ctx;
    private int _gen;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        context.Instrumentation.ActiveSubscriptions[Id] = 1;

        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var p = new HwndSourceParameters("NexoraClipboardListener") { Width = 0, Height = 0, WindowStyle = 0 };
            _hwndSource = new HwndSource(p);
            _hwndSource.AddHook(WndProc);
            AddClipboardFormatListener(_hwndSource.Handle);
        });
        return Task.CompletedTask;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmClipboardUpdate = 0x031D;
        if (msg == wmClipboardUpdate && _ctx?.Generation == _gen)
        {
            CaptureFromOsClipboard();
        }
        return IntPtr.Zero;
    }

    public void CaptureFromOsClipboard()
    {
        try
        {
            var data = Clipboard.GetDataObject();
            if (data is null) return;

            var excluded = data.GetDataPresent("ClipboardViewerIgnore") ||
                           data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") ||
                           (data.GetDataPresent("CanIncludeInClipboardHistory") &&
                            data.GetData("CanIncludeInClipboardHistory") is int allow && allow == 0);

            if (excluded) return;

            if (Clipboard.ContainsText())
            {
                if (Store.TryCaptureText(Clipboard.GetText(), isConcealedOrExcluded: false))
                    Changed?.Invoke();
            }
            else if (Clipboard.ContainsImage())
            {
                var img = Clipboard.GetImage();
                if (img is not null)
                {
                    using var ms = new MemoryStream();
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(img));
                    enc.Save(ms);
                    if (Store.TryCaptureImage(ms.ToArray(), isConcealedOrExcluded: false))
                        Changed?.Invoke();
                }
            }
        }
        catch { /* clipboard locked by another process */ }
    }

    public void CopyTextSafely(string text)
    {
        Store.MarkOwnWrite(text);
        try { Clipboard.SetText(text); } catch { }
    }

    public void OnVisibilityChanged(bool visible) { }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        _gen++;
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            if (_hwndSource is not null)
            {
                RemoveClipboardFormatListener(_hwndSource.Handle);
                _hwndSource.RemoveHook(WndProc);
                _hwndSource.Dispose();
                _hwndSource = null;
            }
        });
        _ctx?.UnregisterAll();
        return Task.CompletedTask;
    }
}

public sealed class ClipboardModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10) };
    private readonly TextBox _filterBox = new() { Margin = new Thickness(0, 0, 0, 8), ToolTip = "Filter clipboard items" };
    private readonly StackPanel _filterTabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
    private readonly StackPanel _list = new();
    private readonly ClipboardModule? _module;
    private readonly Action<string>? _askAiWithPreview;
    private string _activeFilter = "all";
    private ResolvedTheme? _lastTheme;

    public ClipboardModuleView(ClipboardModule? module, Action<string>? askAiWithPreview = null)
    {
        _module = module;
        _askAiWithPreview = askAiWithPreview;
        _filterBox.Style = (Style)System.Windows.Application.Current.FindResource("NexoraTextBoxStyle");
        _filterBox.Tag = "Filter clipboard items…";
        _filterBox.TextChanged += (_, _) => Refresh();

        var stack = new StackPanel();
        stack.Children.Add(_filterBox);
        stack.Children.Add(_filterTabs);
        stack.Children.Add(new ScrollViewer { MaxHeight = 165, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _list });
        _surface.Child = stack;
        Content = _surface;

        if (_module is not null) _module.Changed += () => Dispatcher.InvokeAsync(Refresh);
        Refresh();
    }

    private void RebuildTabs()
    {
        _filterTabs.Children.Clear();
        (string Key, string Label)[] tabs = [("all", "All"), ("text", "Text"), ("code", "Code"), ("link", "Links"), ("snippets", "Snippets")];
        foreach (var (k, lbl) in tabs)
        {
            var isSel = _activeFilter == k;
            var btn = new Button
            {
                Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"),
                Content = lbl,
                FontSize = 11,
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(0, 0, 4, 0),
                Background = isSel ? (_lastTheme?.ElevatedSurfaceBrush ?? Brushes.DarkGray) : Brushes.Transparent,
                Foreground = isSel ? (_lastTheme?.AccentBrush ?? Brushes.LightBlue) : (_lastTheme?.TextSecondaryBrush ?? Brushes.Gray)
            };
            btn.Click += (_, _) => { _activeFilter = k; Refresh(); };
            _filterTabs.Children.Add(btn);
        }
    }

    private void Refresh()
    {
        RebuildTabs();
        _list.Children.Clear();
        if (_module is null) return;
        var q = _filterBox.Text.Trim();

        if (_activeFilter == "snippets")
        {
            var snips = _module.Store.Snippets.Where(s => string.IsNullOrEmpty(q) || s.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Text.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            if (snips.Count == 0)
            {
                _list.Children.Add(new TextBlock { Text = "No snippets saved yet. Click Save on any clipboard item.", FontSize = 11.5, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray });
                return;
            }
            foreach (var sn in snips)
            {
                var card = new Border { Background = _lastTheme?.ElevatedSurfaceBrush ?? Brushes.Transparent, CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 6, 9, 6), Margin = new Thickness(0, 3, 0, 3) };
                var dock = new DockPanel();
                var copyBtn = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "Copy", Padding = new Thickness(8, 2, 8, 2), FontSize = 11 };
                copyBtn.Click += (_, _) => _module.CopyTextSafely(sn.Text);
                DockPanel.SetDock(copyBtn, Dock.Right);
                dock.Children.Add(copyBtn);
                dock.Children.Add(new TextBlock { Text = sn.Title, FontSize = 12, Foreground = _lastTheme?.TextPrimaryBrush ?? Brushes.White, VerticalAlignment = VerticalAlignment.Center });
                card.Child = dock;
                _list.Children.Add(card);
            }
            return;
        }

        var items = _module.Store.History
            .Where(h => _activeFilter == "all" || h.Kind.ToString() == _activeFilter)
            .Where(h => string.IsNullOrEmpty(q) || h.PreviewLabel.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (items.Count == 0)
        {
            _list.Children.Add(new TextBlock { Text = "Clipboard history is empty. Copy text or code while enabled.", FontSize = 11.5, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray });
            return;
        }

        foreach (var item in items.Take(20))
        {
            var card = new Border { Background = _lastTheme?.ElevatedSurfaceBrush ?? Brushes.Transparent, CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 6, 9, 6), Margin = new Thickness(0, 3, 0, 3) };
            var dock = new DockPanel();

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(actions, Dock.Right);

            if (item.TextContent is not null)
            {
                var copyBtn = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "Copy", Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5, Margin = new Thickness(0, 0, 3, 0) };
                copyBtn.Click += (_, _) => _module.CopyTextSafely(item.TextContent);
                actions.Children.Add(copyBtn);

                var snipBtn = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "Save", Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5, Margin = new Thickness(0, 0, 3, 0) };
                snipBtn.Click += (_, _) => { _module.Store.TryAddSnippet(item.PreviewLabel[..Math.Min(24, item.PreviewLabel.Length)], item.TextContent); Refresh(); };
                actions.Children.Add(snipBtn);

                if (_askAiWithPreview is not null)
                {
                    var aiBtn = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "AI", Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5, Margin = new Thickness(0, 0, 3, 0) };
                    aiBtn.Click += (_, _) => _askAiWithPreview(item.TextContent);
                    actions.Children.Add(aiBtn);
                }
            }

            var pinBtn = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = item.Pinned ? "★" : "☆", Padding = new Thickness(6, 2, 6, 2), FontSize = 10.5 };
            pinBtn.Click += (_, _) => { _module.Store.TogglePin(item.Id); Refresh(); };
            actions.Children.Add(pinBtn);

            dock.Children.Add(actions);
            dock.Children.Add(new TextBlock
            {
                Text = $"[{item.Kind}] {item.PreviewLabel}",
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = _lastTheme?.TextPrimaryBrush ?? Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            card.Child = dock;
            _list.Children.Add(card);
        }
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _lastTheme = theme;
        _surface.Background = theme.SurfaceBrush;
        Refresh();
    }
}
