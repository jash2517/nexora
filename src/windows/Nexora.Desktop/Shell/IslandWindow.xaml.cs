using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Nexora.Core;
using Nexora.Desktop.Infrastructure;
using Nexora.Desktop.Modules;
using Nexora.Desktop.Themes;
using Button = System.Windows.Controls.Button;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using PlacementMode = Nexora.Core.PlacementMode;
using Point = System.Windows.Point;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;
using TextBoxBase = System.Windows.Controls.Primitives.TextBoxBase;

namespace Nexora.Desktop.Shell;

public partial class IslandWindow : Window
{
    private readonly SettingsStore _settingsStore;
    private readonly ModuleLifecycleManager _lifecycle;
    private readonly NoteController _noteController;
    private readonly bool _demoMode;
    private readonly Action<string?> _openSettings;

    private readonly Dictionary<string, FrameworkElement> _pageCache = new(StringComparer.Ordinal);
    private QuickNotesView? _quickNotesView;

    private ShellPresentationState _presentationState = ShellPresentationState.resting;
    private IReadOnlyList<string> _visiblePageIds = [];
    private string? _selectedPageId;

    private readonly DispatcherTimer _hoverDwellTimer;
    private readonly DispatcherTimer _closeDelayTimer;
    private readonly DispatcherTimer _visibilityTimer;
    private bool _isPointerInside;
    private bool _isFullscreenSuppressed;
    private bool _isBrowserSuppressed;

    // Smooth interruptible geometry morph state
    private double _curX, _curY, _curW = 120, _curH = 28;
    private double _startX, _startY, _startW, _startH;
    private double _targetX, _targetY, _targetW, _targetH;
    private double _morphDurationMs;
    private readonly Stopwatch _morphWatch = new();
    private bool _isMorphing;
    private int _slideGeneration;

    // Gesture drag state
    private bool _isTrackingSwipe;
    private Point _dragStartPoint;
    private Stopwatch _dragWatch = new();

    public IslandWindow(
        SettingsStore settingsStore,
        ModuleLifecycleManager lifecycle,
        NoteController noteController,
        bool demoMode,
        Action<string?> openSettings)
    {
        _settingsStore = settingsStore;
        _lifecycle = lifecycle;
        _noteController = noteController;
        _demoMode = demoMode;
        _openSettings = openSettings;

        InitializeComponent();

        _hoverDwellTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _hoverDwellTimer.Tick += (_, _) =>
        {
            _hoverDwellTimer.Stop();
            if (_isPointerInside) Expand();
        };

        _closeDelayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _closeDelayTimer.Tick += (_, _) =>
        {
            _closeDelayTimer.Stop();
            if (!_isPointerInside && !_settingsStore.General.Pinned && !IsKeyboardFocusInsideEditor())
            {
                Collapse();
            }
        };

        _visibilityTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _visibilityTimer.Tick += (_, _) => CheckVisibilityPolicies();

        SourceInitialized += OnWindowSourceInitialized;
        _lifecycle.ActivitiesChanged += OnActivitiesChanged;
        Closed += (_, _) => _lifecycle.ActivitiesChanged -= OnActivitiesChanged;
        Loaded += (_, _) =>
        {
            ResolvePagesAndRender(animated: false);
            _visibilityTimer.Start();
        };
    }

    private void OnActivitiesChanged()
    {
        if (Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(() => RefreshCompactActivity(animated: true));
    }

    public ShellPresentationState PresentationState => _presentationState;
    public IReadOnlyList<string> VisiblePageIds => _visiblePageIds;
    public string? SelectedPageId => _selectedPageId;

    private void OnWindowSourceInitialized(object? sender, EventArgs e)
    {
        NativeInterop.ConfigureNonActivatingToolWindow(this);
        var hwndSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        hwndSource?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmMouseHWheel = 0x020E;
        if (msg == wmMouseHWheel && _presentationState is ShellPresentationState.expanded or ShellPresentationState.pageTransition)
        {
            var delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
            if (delta > 0) NavigateNext();
            else if (delta < 0) NavigatePrevious();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Expand(bool activateInput = false)
    {
        _closeDelayTimer.Stop();
        _presentationState = _visiblePageIds.Count == 0
            ? ShellPresentationState.emptyExpanded
            : ShellPresentationState.expanded;

        if (activateInput || _selectedPageId == "note")
        {
            NativeInterop.SetNoActivate(this, false);
        }
        else
        {
            NativeInterop.SetNoActivate(this, true);
        }

        UpdateChromeVisibility();
        NotifyModuleVisibilities();
        ApplyGeometryAndTheme(animated: true);
    }

    public void Collapse()
    {
        _hoverDwellTimer.Stop();
        _quickNotesView?.SaveSelectionState();
        _ = _noteController.FlushAsync();
        NativeInterop.SetNoActivate(this, true);
        _presentationState = ShellPresentationState.resting;
        UpdateChromeVisibility();
        NotifyModuleVisibilities();
        ApplyGeometryAndTheme(animated: true);
    }

    public void ToggleExpand()
    {
        if (_presentationState is ShellPresentationState.resting or ShellPresentationState.compactActivity)
            Expand(activateInput: true);
        else
            Collapse();
    }

    public void ResolvePagesAndRender(bool animated = true)
    {
        var g = _settingsStore.General;
        var p = _settingsStore.ActiveProfile;
        var res = NavigationReducer.Resolve(
            g.EnabledModuleIds, g.DeveloperMode, p.OrderedPageIds, p.HiddenPageIds, _selectedPageId ?? p.SelectedPageId);

        _visiblePageIds = res.VisiblePageIds;
        _selectedPageId = res.SelectedPageId;

        if (_presentationState is not ShellPresentationState.resting and not ShellPresentationState.compactActivity)
        {
            _presentationState = _visiblePageIds.Count == 0
                ? ShellPresentationState.emptyExpanded
                : ShellPresentationState.expanded;
        }

        RebuildFooterStrip();
        RenderActivePage(direction: 0);
        UpdateChromeVisibility();
        ApplyGeometryAndTheme(animated: animated);
    }

    public void SelectPage(string id, int direction = 0)
    {
        if (id == _selectedPageId) return;
        if (!_visiblePageIds.Contains(id)) return;

        if (_selectedPageId == "note")
        {
            _quickNotesView?.SaveSelectionState();
            _ = _noteController.FlushAsync();
        }

        var oldIndex = _selectedPageId is not null ? IndexOfPage(_selectedPageId) : -1;
        var newIndex = IndexOfPage(id);
        if (direction == 0 && oldIndex >= 0 && newIndex >= 0)
        {
            direction = newIndex > oldIndex ? 1 : -1;
        }

        _selectedPageId = id;
        _settingsStore.TryApplyChange(state =>
        {
            var idx = state.Profiles.Profiles.FindIndex(pr => pr.Id == state.General.ActiveProfileId);
            if (idx >= 0) state.Profiles.Profiles[idx] = state.Profiles.Profiles[idx] with { SelectedPageId = id };
            return state;
        }, recordUndo: false);

        RebuildFooterStrip();
        RenderActivePage(direction);
        NotifyModuleVisibilities();
        ApplyGeometryAndTheme(animated: true);
    }

    private void NotifyModuleVisibilities()
    {
        var isExpanded = _presentationState is not ShellPresentationState.resting and not ShellPresentationState.compactActivity;
        foreach (var id in _lifecycle.RegisteredIds)
        {
            _lifecycle.GetInstance(id)?.OnVisibilityChanged(isExpanded && id == _selectedPageId);
        }
    }

    public void NavigateNext()
    {
        if (_selectedPageId is null) return;
        var idx = IndexOfPage(_selectedPageId);
        if (idx >= 0 && idx + 1 < _visiblePageIds.Count)
        {
            SelectPage(_visiblePageIds[idx + 1], direction: 1);
        }
    }

    public void NavigatePrevious()
    {
        if (_selectedPageId is null) return;
        var idx = IndexOfPage(_selectedPageId);
        if (idx > 0)
        {
            SelectPage(_visiblePageIds[idx - 1], direction: -1);
        }
    }

    private int IndexOfPage(string id)
    {
        for (var i = 0; i < _visiblePageIds.Count; i++)
        {
            if (_visiblePageIds[i] == id) return i;
        }
        return -1;
    }

    private void RebuildFooterStrip()
    {
        ModuleStripPanel.Children.Clear();
        var theme = ThemeResolver.Resolve(_settingsStore.General);
        var ghostStyle = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton");

        foreach (var id in _visiblePageIds)
        {
            var desc = FeatureCatalog.ById.GetValueOrDefault(id);
            var isSelected = id == _selectedPageId;
            var labelText = desc?.DefaultTitle ?? id;

            var contentStack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            contentStack.Children.Add(new TextBlock
            {
                FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
                FontSize = 12,
                Text = ModuleIcons.GetGlyph(id),
                VerticalAlignment = VerticalAlignment.Center
            });

            if (isSelected)
            {
                contentStack.Children.Add(new TextBlock
                {
                    Text = labelText,
                    Margin = new Thickness(6, 0, 0, 0),
                    FontSize = 11.5 * theme.FontScale,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            var btn = new Button
            {
                Style = ghostStyle,
                Content = contentStack,
                Tag = id,
                ToolTip = labelText,
                Margin = new Thickness(3, 0, 3, 0),
                Padding = isSelected ? new Thickness(11, 4, 12, 4) : new Thickness(8, 4, 8, 4),
                MinWidth = 30,
                MinHeight = 28,
                Background = isSelected ? theme.ElevatedSurfaceBrush : System.Windows.Media.Brushes.Transparent,
                Foreground = isSelected ? theme.AccentBrush : theme.TextSecondaryBrush,
                BorderBrush = isSelected ? theme.DividerBrush : System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(1)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(btn, $"shell.page.{id}");
            System.Windows.Automation.AutomationProperties.SetName(btn, labelText);
            btn.Click += (_, _) => SelectPage(id);
            ModuleStripPanel.Children.Add(btn);
            if (isSelected)
            {
                Dispatcher.InvokeAsync(btn.BringIntoView, DispatcherPriority.Loaded);
            }
        }

        var curIdx = _selectedPageId is not null ? IndexOfPage(_selectedPageId) : -1;
        PrevPageButton.IsEnabled = curIdx > 0;
        NextPageButton.IsEnabled = curIdx >= 0 && curIdx + 1 < _visiblePageIds.Count;
    }

    private void RenderActivePage(int direction)
    {
        var theme = ThemeResolver.Resolve(_settingsStore.General);
        var outgoing = ActivePagePresenter.Content as FrameworkElement;
        FrameworkElement incoming;

        if (_selectedPageId is not null)
        {
            var desc = FeatureCatalog.ById.GetValueOrDefault(_selectedPageId);
            PageTitleText.Text = desc?.DefaultTitle ?? _selectedPageId;
            PageIconGlyph.Text = ModuleIcons.GetGlyph(_selectedPageId);
            PageIconGlyph.Visibility = Visibility.Visible;
            incoming = GetOrCreatePageView(_selectedPageId);
        }
        else
        {
            PageTitleText.Text = "Nexora";
            PageIconGlyph.Visibility = Visibility.Collapsed;
            incoming = new ModulePlaceholderView(
                "EMPTY",
                "No modules visible",
                "Enable or show a feature in Settings to personalize your island.",
                "Open Settings",
                () => _openSettings("Features"));
        }

        ApplyThemeToPage(incoming, theme);

        // Cancel any in-flight slide transition so rapid switching never leaves stale content
        var slideGen = ++_slideGeneration;
        OutgoingTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        ActiveTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        OutgoingTranslate.X = 0;
        ActiveTranslate.X = 0;

        var reduceMotion = IsReducedMotion();
        if (direction != 0 && !reduceMotion && outgoing is not null && !ReferenceEquals(outgoing, incoming))
        {
            var travel = Math.Max(260, ViewportClip.ActualWidth > 0 ? ViewportClip.ActualWidth : 400);
            OutgoingPagePresenter.Content = outgoing;
            ActivePagePresenter.Content = incoming;

            var dur = TimeSpan.FromMilliseconds(240 / _settingsStore.General.CustomAppearance.AnimationSpeed);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            OutgoingTranslate.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(0, -direction * travel, dur) { EasingFunction = ease });
            var inAnim = new DoubleAnimation(direction * travel, 0, dur) { EasingFunction = ease };
            inAnim.Completed += (_, _) =>
            {
                if (_slideGeneration == slideGen)
                {
                    OutgoingPagePresenter.Content = null;
                    OutgoingTranslate.BeginAnimation(TranslateTransform.XProperty, null);
                    ActiveTranslate.BeginAnimation(TranslateTransform.XProperty, null);
                    OutgoingTranslate.X = 0;
                    ActiveTranslate.X = 0;
                }
            };
            ActiveTranslate.BeginAnimation(TranslateTransform.XProperty, inAnim);
        }
        else
        {
            OutgoingPagePresenter.Content = null;
            ActivePagePresenter.Content = incoming;
        }

        if (_selectedPageId == "note")
        {
            _quickNotesView?.RestoreSelectionState();
        }
    }

    private FrameworkElement GetOrCreatePageView(string id)
    {
        if (id == "note")
        {
            _quickNotesView ??= new QuickNotesView(_noteController);
            return _quickNotesView;
        }

        if (_pageCache.TryGetValue(id, out var cached)) return cached;

        FrameworkElement view = id switch
        {
            "media" => new MediaModuleView(_lifecycle.GetInstance("media") as MediaModule, _demoMode),
            "volume" => new VolumeModuleView(_lifecycle.GetInstance("volume") as VolumeModule, _demoMode),
            "stats" => new StatsModuleView(_lifecycle.GetInstance("stats") as StatsModule, _demoMode),
            "colorpicker" => new ColorPickerModuleView(_lifecycle.GetInstance("colorpicker") as ColorPickerModule),
            "timer" => new PomodoroModuleView(_lifecycle.GetInstance("timer") as PomodoroModule),
            "filetray" => new FileTrayModuleView(_lifecycle.GetInstance("filetray") as FileTrayModule),
            "clipboard" => new ClipboardModuleView(_lifecycle.GetInstance("clipboard") as ClipboardModule, text =>
            {
                if (_lifecycle.GetInstance("assistant") is AssistantModule ai)
                {
                    ai.SetClipboardContextPreview(text);
                    SelectPage("assistant");
                }
            }),
            "tasks" => new TasksModuleView(_lifecycle.GetInstance("tasks") as TasksModule),
            "habits" => new HabitsModuleView(_lifecycle.GetInstance("habits") as HabitsModule),
            "assistant" => new AssistantModuleView(_lifecycle.GetInstance("assistant") as AssistantModule, () => _openSettings("AI Assistant")),
            "ai" => new AiUsageModuleView(_lifecycle.GetInstance("ai") as AiUsageModule),
            "devdashboard" => new DevDashboardModuleView(_lifecycle.GetInstance("devdashboard") as DevDashboardModule),
            _ => new ModulePlaceholderView(
                FeatureCatalog.ById.GetValueOrDefault(id)?.FeatureCode ?? "MODULE",
                FeatureCatalog.ById.GetValueOrDefault(id)?.DefaultTitle ?? id,
                "Module active and ready for native provider setup in Settings.",
                "Manage in Settings",
                () => _openSettings("Features"))
        };

        _pageCache[id] = view;
        return view;
    }

    private static void ApplyThemeToPage(FrameworkElement view, ResolvedTheme theme)
    {
        if (view is QuickNotesView qn) qn.ApplyTheme(theme);
        else if (view is IThemedModuleView themed) themed.ApplyTheme(theme);
    }

    public void ApplyGeometryAndTheme(bool animated)
    {
        var g = _settingsStore.General;
        var theme = ThemeResolver.Resolve(g);
        ThemeResolver.ApplyToAppResources(theme);

        ShellSurface.Background = theme.ShellBrush;
        ShellSurface.BorderBrush = theme.BorderBrush;
        ShellSurface.BorderThickness = new Thickness(theme.BorderWidth);
        HybridTopMask.Background = theme.HybridTopBlackBrush;
        HybridTopMask.Visibility = g.Material == MaterialPreset.hybrid && _presentationState is not ShellPresentationState.resting
            ? Visibility.Visible
            : Visibility.Collapsed;

        RestingHalo.Fill = theme.AccentBrush;
        RestingDot.Fill = theme.AccentBrush;
        RestingBrandText.Foreground = theme.TextPrimaryBrush;
        ActivitySegmentText.Foreground = theme.AccentBrush;
        PageIconGlyph.Foreground = theme.AccentBrush;
        PageTitleText.Foreground = theme.TextPrimaryBrush;
        PageTitleText.FontSize = 14.5 * theme.FontScale;

        SettingsButton.Background = theme.SubtleFillBrush;
        SettingsButton.Foreground = theme.TextPrimaryBrush;
        PinButton.Background = g.Pinned ? theme.ElevatedSurfaceBrush : System.Windows.Media.Brushes.Transparent;
        PinButton.Foreground = g.Pinned ? theme.AccentBrush : theme.TextSecondaryBrush;
        PrevPageButton.Background = System.Windows.Media.Brushes.Transparent;
        PrevPageButton.Foreground = theme.TextPrimaryBrush;
        NextPageButton.Background = System.Windows.Media.Brushes.Transparent;
        NextPageButton.Foreground = theme.TextPrimaryBrush;

        OnboardingBanner.Background = theme.SurfaceBrush;
        OnboardingHintText.Foreground = theme.TextSecondaryBrush;

        // Propagate theme consistently across active page + every cached module view
        if (_quickNotesView is not null) _quickNotesView.ApplyTheme(theme);
        foreach (var cachedPage in _pageCache.Values)
        {
            ApplyThemeToPage(cachedPage, theme);
        }
        if (ActivePagePresenter.Content is FrameworkElement fe &&
            !ReferenceEquals(fe, _quickNotesView) &&
            !_pageCache.Values.Contains(fe))
        {
            ApplyThemeToPage(fe, theme);
        }

        // Update Live Activity compact segment when collapsed
        var (actLabel, collapsedWidth) = UpdateCompactActivityLabel();

        // Update dock icon selection visuals
        RebuildFooterStrip();

        var metrics = DisplayPlacement.GetPrimaryOrSelectedMetrics(this);
        var isCollapsed = _presentationState is ShellPresentationState.resting or ShellPresentationState.compactActivity;
        var scale = g.CustomAppearance.SizeScale / 100.0;

        SizeSpec reqSize;
        if (isCollapsed)
        {
            reqSize = new SizeSpec(collapsedWidth, 28);
        }
        else if (_selectedPageId is not null && _settingsStore.ActiveProfile.PageSizes.TryGetValue(_selectedPageId, out var customSize))
        {
            reqSize = new SizeSpec(customSize.Width * scale, customSize.Height * scale);
        }
        else if (_selectedPageId is not null && FeatureCatalog.ById.TryGetValue(_selectedPageId, out var desc))
        {
            reqSize = new SizeSpec(desc.PreferredSize.Width * scale, desc.PreferredSize.Height * scale);
        }
        else
        {
            reqSize = new SizeSpec(380, 220);
        }

        var target = GeometryReducer.Resolve(
            "windows",
            g.PlacementMode,
            metrics.DisplayBoundsDip,
            metrics.WorkAreaDip,
            0,
            0,
            reqSize,
            g.HorizontalOffset,
            g.TopGap);

        ApplyTargetGeometry(target, theme, g, isCollapsed, animated);
    }

    private (string Label, double CollapsedWidth) UpdateCompactActivityLabel()
    {
        var g = _settingsStore.General;
        var activities = ActivityArbiter.Resolve(
            _lifecycle.GetAllActivities(),
            g.ActivityPriorities,
            g.ActivityDisplayMode,
            g.ActivityMaxSegments,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

        var isCollapsed = _presentationState is ShellPresentationState.resting or ShellPresentationState.compactActivity;
        var actLabel = string.Join(" · ", activities.Select(a => a.Label));
        if (activities.Count > 0 && isCollapsed)
        {
            ActivitySegmentText.Text = actLabel;
            ActivitySegmentText.Visibility = Visibility.Visible;
        }
        else
        {
            ActivitySegmentText.Text = string.Empty;
            ActivitySegmentText.Visibility = Visibility.Collapsed;
        }

        var collapsedWidth = activities.Count > 0
            ? Math.Clamp(118 + actLabel.Length * 6.5, 195, 310)
            : 118;
        return (actLabel, collapsedWidth);
    }

    private void RefreshCompactActivity(bool animated)
    {
        var (_, collapsedWidth) = UpdateCompactActivityLabel();
        var isCollapsed = _presentationState is ShellPresentationState.resting or ShellPresentationState.compactActivity;
        if (!isCollapsed || !IsLoaded) return;

        var g = _settingsStore.General;
        var theme = ThemeResolver.Resolve(g);
        var metrics = DisplayPlacement.GetPrimaryOrSelectedMetrics(this);
        var target = GeometryReducer.Resolve(
            "windows",
            g.PlacementMode,
            metrics.DisplayBoundsDip,
            metrics.WorkAreaDip,
            0,
            0,
            new SizeSpec(collapsedWidth, 28),
            g.HorizontalOffset,
            g.TopGap);

        ApplyTargetGeometry(target, theme, g, isCollapsed: true, animated);
    }

    private void ApplyTargetGeometry(
        GeometryTarget target,
        ResolvedTheme theme,
        GeneralSettings g,
        bool isCollapsed,
        bool animated)
    {
        var topRad = g.PlacementMode == PlacementMode.attached ? 0 : Math.Min(theme.CornerRadius, target.CornerRadiusTop);
        var botRad = isCollapsed ? target.Height / 2.0 : Math.Min(theme.CornerRadius, target.CornerRadiusBottom);
        ShellSurface.CornerRadius = new CornerRadius(topRad, topRad, botRad, botRad);

        // Hide Settings label if very narrow (< 320), always keep icon & accessible name
        SettingsLabelText.Visibility = target.Width >= 320 ? Visibility.Visible : Visibility.Collapsed;

        if (!animated || IsReducedMotion() || !_morphWatch.IsRunning && Width <= 1)
        {
            StopMorphLoop();
            _curX = target.X; _curY = target.Y; _curW = target.Width; _curH = target.Height;
            Left = _curX; Top = _curY; Width = _curW; Height = _curH;
            return;
        }

        _startX = _curX; _startY = _curY; _startW = _curW; _startH = _curH;
        _targetX = target.X; _targetY = target.Y; _targetW = target.Width; _targetH = target.Height;
        _morphDurationMs = (isCollapsed ? 250.0 : 320.0) / g.CustomAppearance.AnimationSpeed;
        _morphWatch.Restart();
        StartMorphLoop();
    }

    private void StartMorphLoop()
    {
        if (_isMorphing) return;
        _isMorphing = true;
        CompositionTarget.Rendering += OnMorphFrame;
    }

    private void StopMorphLoop()
    {
        if (!_isMorphing) return;
        _isMorphing = false;
        CompositionTarget.Rendering -= OnMorphFrame;
    }

    private void OnMorphFrame(object? sender, EventArgs e)
    {
        var t = Math.Clamp(_morphWatch.Elapsed.TotalMilliseconds / Math.Max(1.0, _morphDurationMs), 0.0, 1.0);
        // Smooth cubic ease-out
        var eased = 1.0 - Math.Pow(1.0 - t, 3.0);
        _curX = _startX + (_targetX - _startX) * eased;
        _curY = _startY + (_targetY - _startY) * eased;
        _curW = _startW + (_targetW - _startW) * eased;
        _curH = _startH + (_targetH - _startH) * eased;

        Left = _curX;
        Top = _curY;
        Width = _curW;
        Height = _curH;

        if (t >= 1.0)
        {
            StopMorphLoop();
            _morphWatch.Stop();
        }
    }

    private void UpdateChromeVisibility()
    {
        var isCollapsed = _presentationState is ShellPresentationState.resting or ShellPresentationState.compactActivity;
        CollapsedPanel.Visibility = isCollapsed ? Visibility.Visible : Visibility.Collapsed;
        ExpandedChrome.Visibility = isCollapsed ? Visibility.Collapsed : Visibility.Visible;
        OnboardingBanner.Visibility = !isCollapsed && !_settingsStore.General.OnboardingCompleted
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private bool IsReducedMotion() =>
        _settingsStore.General.ReducedMotionOverride == ReducedMotionOverride.on ||
        (_settingsStore.General.ReducedMotionOverride == ReducedMotionOverride.system && !SystemParameters.ClientAreaAnimation);

    private bool IsKeyboardFocusInsideEditor() =>
        Keyboard.FocusedElement is TextBoxBase;

    public void RefreshVisibilityPolicy() => CheckVisibilityPolicies();

    private void CheckVisibilityPolicies()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        var g = _settingsStore.General;
        _isBrowserSuppressed = g.HideWhenBrowserActive && NativeInterop.IsBrowserForegroundActive(hwnd);

        if (g.FullscreenMode == FullscreenPolicy.visible)
        {
            _isFullscreenSuppressed = false;
        }
        else
        {
            var metrics = DisplayPlacement.GetPrimaryOrSelectedMetrics(this);
            var busy = NativeInterop.IsFullscreenBusyOnCurrentDisplay(hwnd, metrics.DisplayBoundsPx);
            if (busy && g.FullscreenMode == FullscreenPolicy.hide)
            {
                _isFullscreenSuppressed = true;
            }
            else if (busy && g.FullscreenMode == FullscreenPolicy.compact)
            {
                _isFullscreenSuppressed = false;
                if (_presentationState is not ShellPresentationState.resting and not ShellPresentationState.compactActivity)
                {
                    Collapse();
                }
            }
            else
            {
                _isFullscreenSuppressed = false;
            }
        }

        var shouldHide = _isBrowserSuppressed || _isFullscreenSuppressed;
        if (shouldHide && IsVisible)
        {
            Hide();
        }
        else if (!shouldHide && !IsVisible)
        {
            Show();
        }
    }

    private void OnShellMouseEnter(object sender, MouseEventArgs e)
    {
        _isPointerInside = true;
        _closeDelayTimer.Stop();
        var mode = _settingsStore.General.OpeningMode;
        if (mode is OpeningMode.hover or OpeningMode.both &&
            _presentationState is ShellPresentationState.resting or ShellPresentationState.compactActivity)
        {
            _hoverDwellTimer.Interval = TimeSpan.FromMilliseconds(_settingsStore.General.HoverDwellMs);
            _hoverDwellTimer.Start();
        }
    }

    private void OnShellMouseLeave(object sender, MouseEventArgs e)
    {
        _isPointerInside = false;
        _hoverDwellTimer.Stop();
        if (_settingsStore.General.Pinned || IsKeyboardFocusInsideEditor()) return;
        if (_presentationState is not ShellPresentationState.resting and not ShellPresentationState.compactActivity)
        {
            _closeDelayTimer.Interval = TimeSpan.FromMilliseconds(_settingsStore.General.CloseDelayMs);
            _closeDelayTimer.Start();
        }
    }

    private void OnCollapsedPillClick(object sender, MouseButtonEventArgs e)
    {
        if (_settingsStore.General.OpeningMode is OpeningMode.click or OpeningMode.both)
        {
            Expand(activateInput: true);
        }
    }

    private void OnSettingsButtonClick(object sender, RoutedEventArgs e) => _openSettings(null);

    private void OnPinButtonClick(object sender, RoutedEventArgs e)
    {
        _settingsStore.TryApplyChange(s => (s.General with { Pinned = !s.General.Pinned }, s.Profiles));
        ApplyGeometryAndTheme(animated: false);
    }

    private void OnPrevPageClick(object sender, RoutedEventArgs e) => NavigatePrevious();
    private void OnNextPageClick(object sender, RoutedEventArgs e) => NavigateNext();

    private void OnDismissOnboardingClick(object sender, RoutedEventArgs e)
    {
        _settingsStore.TryApplyChange(s => (s.General with { OnboardingCompleted = true }, s.Profiles), recordUndo: false);
        UpdateChromeVisibility();
    }

    private void OnShellPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInteractiveTarget(e.OriginalSource as DependencyObject))
        {
            // If user clicked inside Quick Notes editor, allow window activation for typing
            if ((e.OriginalSource as DependencyObject) is DependencyObject dep && FindAncestor<TextBoxBase>(dep) is not null)
            {
                NativeInterop.SetNoActivate(this, false);
                Activate();
            }
            _isTrackingSwipe = false;
            return;
        }

        _isTrackingSwipe = true;
        _dragStartPoint = e.GetPosition(this);
        _dragWatch.Restart();
    }

    private void OnShellPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isTrackingSwipe || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(this);
        var dx = pos.X - _dragStartPoint.X;
        var dy = pos.Y - _dragStartPoint.Y;
        if (Math.Abs(dx) >= 12 && Math.Abs(dx) >= 1.5 * Math.Abs(dy))
        {
            ActiveTranslate.X = Math.Clamp(dx * 0.45, -140, 140);
        }
    }

    private void OnShellPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isTrackingSwipe) return;
        _isTrackingSwipe = false;
        var pos = e.GetPosition(this);
        var dx = pos.X - _dragStartPoint.X;
        var dy = pos.Y - _dragStartPoint.Y;
        var sec = Math.Max(0.05, _dragWatch.Elapsed.TotalSeconds);
        var eval = GestureArbiter.Evaluate(
            _selectedPageId is not null ? IndexOfPage(_selectedPageId) : 0,
            _visiblePageIds.Count,
            Math.Max(200, ViewportClip.ActualWidth),
            dx,
            dy,
            dx / sec,
            targetInteractiveControl: false);

        ActiveTranslate.X = 0;
        if (eval.Decision == GestureDecision.next) NavigateNext();
        else if (eval.Decision == GestureDecision.previous) NavigatePrevious();
    }

    private void OnShellPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Collapse();
            e.Handled = true;
            return;
        }

        // R10: Never hijack arrow keys when editing text or dragging a slider
        if (Keyboard.FocusedElement is TextBoxBase or Slider) return;

        if (e.Key == Key.Left)
        {
            NavigatePrevious();
            e.Handled = true;
        }
        else if (e.Key == Key.Right)
        {
            NavigateNext();
            e.Handled = true;
        }
    }

    private static bool IsInteractiveTarget(DependencyObject? source) =>
        source is not null &&
        (FindAncestor<TextBoxBase>(source) is not null ||
         FindAncestor<ButtonBase>(source) is not null ||
         FindAncestor<Slider>(source) is not null ||
         FindAncestor<ScrollBar>(source) is not null);

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        var node = current;
        while (node is not null)
        {
            if (node is T typed) return typed;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }
}
