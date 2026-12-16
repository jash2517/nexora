using System.Windows;
using System.Windows.Controls;
using Nexora.Core;
using Nexora.Desktop.Themes;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Clipboard = System.Windows.Clipboard;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public sealed class AssistantModule(AssistantConfigStore configStore, ISecretVault vault) : INexoraModule
{
    public string Id => "assistant";
    public AssistantConfigStore ConfigStore => configStore;
    public ISecretVault Vault => vault;
    public List<AiChatMessage> Messages { get; } = [];
    public bool IsStreaming { get; private set; }
    public string? LastError { get; private set; }
    public string? PendingClipboardContext { get; private set; }

    private readonly HttpAiClient _client = new();
    private CancellationTokenSource? _streamCts;
    private ModuleContext? _ctx;
    private int _gen;

    public event Action? Changed;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        configStore.Changed += OnConfigChanged;
        return Task.CompletedTask;
    }

    private void OnConfigChanged() => Changed?.Invoke();

    public void SetClipboardContextPreview(string text)
    {
        PendingClipboardContext = text.Length > 4000 ? text[..4000] : text;
        Changed?.Invoke();
    }

    public void ClearClipboardContext()
    {
        PendingClipboardContext = null;
        Changed?.Invoke();
    }

    public void ClearConversation()
    {
        CancelStream();
        Messages.Clear();
        LastError = null;
        Changed?.Invoke();
    }

    public void CancelStream()
    {
        var prev = Interlocked.Exchange(ref _streamCts, null);
        prev?.Cancel();
        prev?.Dispose();
        IsStreaming = false;
        Changed?.Invoke();
    }

    public async Task SendAsync(string userPrompt)
    {
        if (IsStreaming || string.IsNullOrWhiteSpace(userPrompt)) return;
        var fullPrompt = PendingClipboardContext is null
            ? userPrompt.Trim()
            : $"Context:\n{PendingClipboardContext}\n\nRequest:\n{userPrompt.Trim()}";
        PendingClipboardContext = null;
        LastError = null;

        Messages.Add(new AiChatMessage("user", fullPrompt, DateTimeOffset.UtcNow));
        Messages.Add(new AiChatMessage("assistant", "", DateTimeOffset.UtcNow));
        IsStreaming = true;
        Changed?.Invoke();

        var cts = new CancellationTokenSource();
        _streamCts = cts;
        var genAtStart = _gen;

        await _client.StreamChatAsync(
            Guid.NewGuid().ToString("N")[..8],
            configStore.Config,
            vault,
            Messages.Take(Messages.Count - 1).ToList(),
            ev =>
            {
                if (_ctx?.Generation != genAtStart) return;
                if (ev.DeltaText is not null && Messages.Count > 0)
                {
                    var last = Messages[^1];
                    Messages[^1] = last with { Text = last.Text + ev.DeltaText };
                }
                if (ev.IsComplete)
                {
                    IsStreaming = false;
                    if (ev.ErrorCode.HasValue) LastError = ev.ErrorMessage;
                }
                Changed?.Invoke();
            },
            cts.Token).ConfigureAwait(false);
    }

    public Task<(bool Ok, string Message)> TestConnectionAsync() =>
        _client.TestConnectionAsync(configStore.Config, vault);

    public void OnVisibilityChanged(bool visible) { }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        _gen++;
        configStore.Changed -= OnConfigChanged;
        CancelStream();
        if (!configStore.Config.HistoryEnabled) Messages.Clear();
        _ctx?.UnregisterAll();
        return Task.CompletedTask;
    }
}

public sealed class AssistantModuleView : UserControl, IThemedModuleView
{
    private readonly Border _surface = new() { Margin = new Thickness(4, 0, 4, 2), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10, 14, 10) };
    private readonly AssistantModule? _module;
    private readonly Action _onConfigure;
    private readonly StackPanel _root = new();
    private readonly StackPanel _transcript = new();
    private readonly TextBox _composer = new() { AcceptsReturn = false, ToolTip = "Ask Nexora AI" };
    private readonly Button _sendBtn = new() { Content = "Send", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(6, 0, 0, 0) };
    private readonly Button _clearBtn = new() { Content = "Clear", Padding = new Thickness(8, 3, 8, 3), FontSize = 11 };
    private readonly TextBlock _badge = new() { FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _errorText = new() { FontSize = 11, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Border _clipPreviewBanner = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
    private readonly TextBlock _clipPreviewText = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly DockPanel _topBar = new() { Margin = new Thickness(0, 0, 0, 6) };
    private readonly ScrollViewer _transcriptScroll = new() { MaxHeight = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly DockPanel _compRow = new() { Margin = new Thickness(0, 6, 0, 0) };
    private readonly Button _setupBtn = new() { Content = "Setup", Padding = new Thickness(8, 3, 8, 3), FontSize = 11, Margin = new Thickness(0, 0, 4, 0) };
    private ResolvedTheme? _lastTheme;

    public AssistantModuleView(AssistantModule? module, Action onConfigure)
    {
        _module = module;
        _onConfigure = onConfigure;
        _composer.Style = (Style)System.Windows.Application.Current.FindResource("NexoraTextBoxStyle");
        _composer.Tag = "Ask Nexora AI anything…";
        _clearBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _setupBtn.Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");
        _setupBtn.Click += (_, _) => _onConfigure();

        _sendBtn.Click += (_, _) =>
        {
            if (_module is null) return;
            if (_module.IsStreaming) _module.CancelStream();
            else
            {
                var p = _composer.Text;
                _composer.Text = string.Empty;
                _ = _module.SendAsync(p);
            }
        };
        _composer.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter && _module is not null && !_module.IsStreaming)
            {
                var p = _composer.Text;
                _composer.Text = string.Empty;
                _ = _module.SendAsync(p);
            }
        };
        _clearBtn.Click += (_, _) => _module?.ClearConversation();

        // Compose persistent child containers once to avoid logical-parent collisions on rebuilds
        DockPanel.SetDock(_clearBtn, Dock.Right);
        DockPanel.SetDock(_setupBtn, Dock.Right);
        _topBar.Children.Add(_clearBtn);
        _topBar.Children.Add(_setupBtn);
        _topBar.Children.Add(_badge);

        _transcriptScroll.Content = _transcript;

        var rmCtx = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "✕", Padding = new Thickness(5, 1, 5, 1), FontSize = 10 };
        rmCtx.Click += (_, _) => _module?.ClearClipboardContext();
        var cd = new DockPanel();
        DockPanel.SetDock(rmCtx, Dock.Right);
        cd.Children.Add(rmCtx);
        cd.Children.Add(_clipPreviewText);
        _clipPreviewBanner.Child = cd;

        DockPanel.SetDock(_sendBtn, Dock.Right);
        _compRow.Children.Add(_sendBtn);
        _compRow.Children.Add(_composer);

        _surface.Child = _root;
        Content = _surface;

        if (_module is not null) _module.Changed += () => Dispatcher.InvokeAsync(Rebuild);
        Rebuild();
    }

    public void RefreshFromConfig() => Rebuild();

    private void Rebuild()
    {
        _root.Children.Clear();
        var cfg = _module?.ConfigStore.Config;

        if (cfg is null || cfg.Provider == AiProviderKind.none)
        {
            var emblem = new Border
            {
                Width = 44, Height = 44, CornerRadius = new CornerRadius(22),
                Background = _lastTheme?.SubtleFillBrush ?? Brushes.DimGray,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 10),
                Child = new TextBlock { FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), Text = "\uE945", FontSize = 18, Foreground = _lastTheme?.AccentBrush ?? Brushes.LightBlue, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            var cta = new Button
            {
                Content = "Connect Provider →", HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(16, 7, 16, 7),
                Background = _lastTheme?.AccentBrush ?? Brushes.LightBlue,
                Foreground = _lastTheme?.AccentForegroundBrush ?? ThemeResolver.BrushFromHex("#09090B", "#09090B")
            };
            cta.Click += (_, _) => _onConfigure();

            _root.Children.Add(emblem);
            _root.Children.Add(new TextBlock { Text = "Nexora AI Assistant", FontSize = 15.5, FontWeight = FontWeights.SemiBold, Foreground = _lastTheme?.TextPrimaryBrush ?? Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            _root.Children.Add(new TextBlock { Text = "Disconnected by default · Switch between BYOK (Groq / Gemini) or Local Llama (default 70B) in Settings.", FontSize = 12, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(12, 5, 12, 14) });
            _root.Children.Add(cta);
            return;
        }

        _badge.Text = AiAssistantCatalog.FormatBadge(cfg);

        _transcript.Children.Clear();
        if (_module!.Messages.Count == 0)
        {
            _transcript.Children.Add(new TextBlock { Text = "Ready. Type a prompt below (history is local/session-only unless enabled).", FontSize = 11.5, Foreground = _lastTheme?.TextSecondaryBrush ?? Brushes.Gray, TextWrapping = TextWrapping.Wrap });
        }
        else
        {
            foreach (var msg in _module.Messages.TakeLast(10))
            {
                var isUser = msg.Role == "user";
                var bubble = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(isUser ? 36 : 0, 3, isUser ? 0 : 24, 3),
                    Background = isUser ? (_lastTheme?.ElevatedSurfaceBrush ?? Brushes.DarkSlateGray) : (_lastTheme?.ShellBrush ?? Brushes.Black)
                };
                var dock = new DockPanel();
                if (!isUser && !string.IsNullOrWhiteSpace(msg.Text))
                {
                    var cp = new Button { Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"), Content = "Copy", Padding = new Thickness(6, 2, 6, 2), FontSize = 10, VerticalAlignment = VerticalAlignment.Top };
                    cp.Click += (_, _) => { try { Clipboard.SetText(msg.Text); } catch { } };
                    DockPanel.SetDock(cp, Dock.Right);
                    dock.Children.Add(cp);
                }
                dock.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(msg.Text) ? "Thinking…" : msg.Text, FontSize = 12, Foreground = _lastTheme?.TextPrimaryBrush ?? Brushes.White, TextWrapping = TextWrapping.Wrap });
                bubble.Child = dock;
                _transcript.Children.Add(bubble);
            }
        }

        if (_module.PendingClipboardContext is not null)
        {
            _clipPreviewText.Text = $"Clipboard preview attached: {_module.PendingClipboardContext}";
            _clipPreviewBanner.Visibility = Visibility.Visible;
        }
        else
        {
            _clipPreviewBanner.Visibility = Visibility.Collapsed;
        }

        _errorText.Text = _module.LastError ?? "";
        _errorText.Visibility = string.IsNullOrWhiteSpace(_module.LastError) ? Visibility.Collapsed : Visibility.Visible;
        _sendBtn.Content = _module.IsStreaming ? "Cancel" : "Send";

        _root.Children.Add(_topBar);
        _root.Children.Add(_transcriptScroll);
        _root.Children.Add(_clipPreviewBanner);
        _root.Children.Add(_errorText);
        _root.Children.Add(_compRow);
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _lastTheme = theme;
        _surface.Background = theme.SurfaceBrush;
        _badge.Foreground = theme.AccentBrush;
        _errorText.Foreground = theme.ErrorBrush;
        _clipPreviewBanner.Background = theme.ElevatedSurfaceBrush;
        _clipPreviewText.Foreground = theme.AccentBrush;
        _sendBtn.Background = theme.AccentBrush;
        _sendBtn.Foreground = theme.AccentForegroundBrush;
        Rebuild();
    }
}
