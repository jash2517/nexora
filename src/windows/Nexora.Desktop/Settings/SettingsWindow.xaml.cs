using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nexora.Core;
using Nexora.Desktop.Infrastructure;
using Nexora.Desktop.Modules;
using Nexora.Desktop.Themes;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Color = System.Windows.Media.Color;
using ComboBox = System.Windows.Controls.ComboBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Key = System.Windows.Input.Key;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using Orientation = System.Windows.Controls.Orientation;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using TextBox = System.Windows.Controls.TextBox;
using ThemeMode = Nexora.Core.ThemeMode;

namespace Nexora.Desktop.Settings;

public sealed record CategoryItem(string Name, string Subtitle, string Glyph, Brush BadgeBg);

public partial class SettingsWindow : Window
{
    private readonly SettingsStore _settingsStore;
    private readonly ModuleLifecycleManager _lifecycle;
    private readonly AssistantConfigStore? _assistantConfigStore;
    private readonly ISecretVault? _secretVault;
    private readonly Action _onSettingsMutated;
    private readonly Action _onReplayOnboarding;
    private readonly Action _onResetIslandPosition;
    private string _aiTestStatus = "";

    private static readonly CategoryItem[] Categories =
    [
        new("General", "Startup, onboarding, tray access, and workspace defaults.", "\uE713", ThemeResolver.BrushFromHex("#4B5563", "#4B5563")),
        new("Appearance", "Material presets, themes, corner geometry, and Island Studio.", "\uE790", ThemeResolver.BrushFromHex("#5E8BF4", "#5E8BF4")),
        new("Island", "Placement mode, hover/click trigger, dwell timing, and pinning.", "\uE737", ThemeResolver.BrushFromHex("#3B82F6", "#3B82F6")),
        new("Module Layout Studio", "Reorder horizontal pages, adjust page sizes, and visibility.", "\uE8A9", ThemeResolver.BrushFromHex("#8B5CF6", "#8B5CF6")),
        new("Features", "Independently enable or disable Nexora capabilities.", "\uEA86", ThemeResolver.BrushFromHex("#10B981", "#10B981")),
        new("Workspaces", "Manual layout profiles and portable backup presets.", "\uE74C", ThemeResolver.BrushFromHex("#6366F1", "#6366F1")),
        new("Animations", "Transition speed, reduced motion, and motion preview.", "\uE945", ThemeResolver.BrushFromHex("#EC4899", "#EC4899")),
        new("Live Activities", "Deterministic priority order, compact capacity, and quiet hours.", "\uEA8F", ThemeResolver.BrushFromHex("#F59E0B", "#F59E0B")),
        new("Displays", "Multi-monitor placement, fullscreen policy, and safe rescue.", "\uE7F4", ThemeResolver.BrushFromHex("#06B6D4", "#06B6D4")),
        new("Media & Audio", "Media controls and output volume preferences.", "\uE8D6", ThemeResolver.BrushFromHex("#EF4444", "#EF4444")),
        new("Productivity", "Quick Notes, Pomodoro, Tasks, and habit goals.", "\uE70B", ThemeResolver.BrushFromHex("#F97316", "#F97316")),
        new("AI Assistant", "Choose BYOK Cloud (Groq / Gemini) or Local Llama (default: 70B).", "\uE99A", ThemeResolver.BrushFromHex("#7C3AED", "#7C3AED")),
        new("Developer", "Opt-in Developer Mode gate, AI CLI usage, and project dashboard.", "\uE90F", ThemeResolver.BrushFromHex("#64748B", "#64748B")),
        new("Shortcuts", "Keyboard navigation and global toggle preferences.", "\uE765", ThemeResolver.BrushFromHex("#475569", "#475569")),
        new("Privacy", "Local-first storage, data minimization, and explicit clear actions.", "\uE72E", ThemeResolver.BrushFromHex("#0EA5E9", "#0EA5E9")),
        new("Backup & Restore", "Export safe portable config or import validated presets.", "\uE896", ThemeResolver.BrushFromHex("#14B8A6", "#14B8A6")),
        new("About & Updates", "Nexora 1.0 MIT open-source info and manual update choice.", "\uE946", ThemeResolver.BrushFromHex("#52525B", "#52525B"))
    ];

    private string _selectedCategory = "Appearance";
    private bool _isUpdatingList;
    private IntPtr _previousForegroundHwnd;
    private AiProviderKind _lastByokProvider = AiProviderKind.groq;
    private readonly Action? _onOpenAiInIsland;

    public SettingsWindow(
        SettingsStore settingsStore,
        ModuleLifecycleManager lifecycle,
        AssistantConfigStore? assistantConfigStore,
        ISecretVault? secretVault,
        Action onSettingsMutated,
        Action onReplayOnboarding,
        Action onResetIslandPosition,
        Action? onOpenAiInIsland = null)
    {
        _settingsStore = settingsStore;
        _lifecycle = lifecycle;
        _assistantConfigStore = assistantConfigStore;
        _secretVault = secretVault;
        _onSettingsMutated = onSettingsMutated;
        _onReplayOnboarding = onReplayOnboarding;
        _onResetIslandPosition = onResetIslandPosition;
        _onOpenAiInIsland = onOpenAiInIsland;

        InitializeComponent();
        RefreshCategoryList();
        RenderSelectedCategory();
    }

    public void OpenOrFocusSection(string? section)
    {
        if (!IsVisible)
        {
            _previousForegroundHwnd = NativeInterop.CaptureForegroundWindow();
            Show();
        }
        if (!string.IsNullOrWhiteSpace(section) && Categories.Any(c => c.Name == section))
        {
            _selectedCategory = section;
            RefreshCategoryList();
            RenderSelectedCategory();
        }
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Focus();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
        NativeInterop.RestoreForegroundWindow(_previousForegroundHwnd);
    }

    private void RefreshCategoryList()
    {
        _isUpdatingList = true;
        var q = (SearchBox.Text ?? string.Empty).Trim();
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;

        var filtered = string.IsNullOrEmpty(q)
            ? Categories
            : Categories.Where(c => c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || c.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase)).ToArray();

        CategoryList.ItemsSource = filtered;
        var selected = filtered.FirstOrDefault(c => c.Name == _selectedCategory) ?? filtered.FirstOrDefault();
        if (selected is not null)
        {
            _selectedCategory = selected.Name;
            CategoryList.SelectedItem = selected;
        }
        _isUpdatingList = false;
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshCategoryList();
        RenderSelectedCategory();
    }

    private void OnCategorySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingList || CategoryList.SelectedItem is not CategoryItem item) return;
        _selectedCategory = item.Name;
        RenderSelectedCategory();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !string.IsNullOrEmpty(SearchBox.Text))
        {
            SearchBox.Text = string.Empty;
            e.Handled = true;
        }
    }

    private void OnUndoClick(object sender, RoutedEventArgs e)
    {
        if (_settingsStore.Undo())
        {
            _onSettingsMutated();
            RenderSelectedCategory();
        }
    }

    private void OnRedoClick(object sender, RoutedEventArgs e)
    {
        if (_settingsStore.Redo())
        {
            _onSettingsMutated();
            RenderSelectedCategory();
        }
    }

    private void OnResetSectionClick(object sender, RoutedEventArgs e)
    {
        if (_settingsStore.ResetToDefaultsPreservingUserContent())
        {
            _onSettingsMutated();
            RenderSelectedCategory();
        }
    }

    private void ApplyAndRefresh(Func<(GeneralSettings General, ProfilesDocument Profiles), (GeneralSettings General, ProfilesDocument Profiles)> mutate)
    {
        if (!_settingsStore.TryApplyChange(mutate))
        {
            MessageBox.Show(this, _settingsStore.LastPersistenceError ?? "Failed to save settings.", "Nexora Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _onSettingsMutated();
        RenderSelectedCategory();
    }

    private void RenderSelectedCategory()
    {
        var theme = ThemeResolver.Resolve(_settingsStore.General);
        ThemeResolver.ApplyToAppResources(theme);
        RootGrid.Background = theme.ShellBrush;
        SidebarPanel.Background = theme.SurfaceBrush;
        SidebarDivider.Background = theme.DividerBrush;
        TopActionBar.BorderBrush = theme.DividerBrush;
        BrandTitle.Foreground = theme.TextPrimaryBrush;
        VersionBadge.Background = theme.SubtleFillBrush;
        VersionBadgeText.Foreground = theme.AccentBrush;

        SearchContainer.Background = theme.ShellBrush;
        SearchContainer.BorderBrush = theme.DividerBrush;
        SearchGlyph.Foreground = theme.TextSecondaryBrush;
        SearchPlaceholder.Foreground = theme.TextSecondaryBrush;
        SearchBox.Foreground = theme.TextPrimaryBrush;
        SearchBox.CaretBrush = theme.AccentBrush;

        SectionTitleText.Foreground = theme.TextPrimaryBrush;
        SectionSubtitleText.Foreground = theme.TextSecondaryBrush;
        CategoryList.Foreground = theme.TextPrimaryBrush;

        UndoButton.Foreground = theme.TextPrimaryBrush;
        RedoButton.Foreground = theme.TextPrimaryBrush;
        ResetButton.Foreground = theme.TextPrimaryBrush;
        UndoButton.IsEnabled = _settingsStore.CanUndo;
        RedoButton.IsEnabled = _settingsStore.CanRedo;
        System.Windows.Automation.AutomationProperties.SetAutomationId(ResetButton, $"settings.reset.{_selectedCategory.ToLowerInvariant().Replace(" ", "")}");

        var meta = Categories.FirstOrDefault(c => c.Name == _selectedCategory);
        SectionTitleText.Text = meta?.Name ?? _selectedCategory;
        SectionSubtitleText.Text = meta?.Subtitle ?? string.Empty;

        ContentHost.Children.Clear();
        var g = _settingsStore.General;

        switch (_selectedCategory)
        {
            case "Appearance":
                ContentHost.Children.Add(BuildIslandStudioPreview(theme));
                ContentHost.Children.Add(BuildSectionLabel("READY-TO-USE THEMES", theme));
                var themeGrid = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
                foreach (var preset in ThemePresetCatalog.Presets)
                {
                    themeGrid.Children.Add(BuildThemeSwatchCard(preset, g, theme));
                }
                ContentHost.Children.Add(themeGrid);

                ContentHost.Children.Add(BuildSectionLabel("SURFACE MATERIAL", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Surface Material", "Choose solid obsidian, translucent glass, or hybrid.", theme,
                        CreateSegmentedControl(["Solid", "Glass", "Hybrid", "Custom"], (int)g.Material, theme, idx =>
                            ApplyAndRefresh(s => (s.General with { Material = (MaterialPreset)idx }, s.Profiles))))
                ]));

                ContentHost.Children.Add(BuildSectionLabel("GEOMETRY & SCALE", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSliderRow("Corner Radius", g.CustomAppearance.CornerRadius, 8, 32, "px", theme,
                        v => ApplyAndRefresh(s => (s.General with { CustomAppearance = s.General.CustomAppearance with { CornerRadius = (int)v } }, s.Profiles))),
                    BuildSliderRow("Surface Opacity", g.CustomAppearance.Opacity, 60, 100, "%", theme,
                        v => ApplyAndRefresh(s => (s.General with { CustomAppearance = s.General.CustomAppearance with { Opacity = (int)v } }, s.Profiles))),
                    BuildSliderRow("Island Scale", g.CustomAppearance.SizeScale, 85, 125, "%", theme,
                        v => ApplyAndRefresh(s => (s.General with { CustomAppearance = s.General.CustomAppearance with { SizeScale = (int)v } }, s.Profiles))),
                    BuildSliderRow("Typography Scale", g.CustomAppearance.FontScale, 90, 130, "%", theme,
                        v => ApplyAndRefresh(s => (s.General with { CustomAppearance = s.General.CustomAppearance with { FontScale = (int)v } }, s.Profiles)))
                ]));
                break;

            case "Island":
                ContentHost.Children.Add(BuildIslandStudioPreview(theme));
                ContentHost.Children.Add(BuildSectionLabel("INTERACTION & PLACEMENT", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Placement Mode", "Float beneath top edge or attach flush.", theme,
                        CreateSegmentedControl(["Floating", "Attached"], g.PlacementMode == PlacementMode.attached ? 1 : 0, theme, idx =>
                            ApplyAndRefresh(s => (s.General with { PlacementMode = idx == 1 ? PlacementMode.attached : PlacementMode.floating }, s.Profiles)))),
                    BuildSettingRow("Expand Trigger", "How pointer hover or click opens the island.", theme,
                        CreateSegmentedControl(["Both", "Hover", "Click"], (int)g.OpeningMode, theme, idx =>
                            ApplyAndRefresh(s => (s.General with { OpeningMode = (OpeningMode)idx }, s.Profiles)))),
                    BuildToggleRow("Pin Island Expanded", "Keep island open when pointer moves away.", g.Pinned, theme,
                        on => ApplyAndRefresh(s => (s.General with { Pinned = on }, s.Profiles))),
                    BuildToggleRow("Hide When Browsing Tabs (Optional)", "Off by default. Turn on if the island gets in the way while switching multiple tabs in Chrome, Edge, Brave, or Firefox.", g.HideWhenBrowserActive, theme,
                        on => ApplyAndRefresh(s => (s.General with { HideWhenBrowserActive = on }, s.Profiles))),
                    BuildSliderRow("Hover Dwell Delay", g.HoverDwellMs, 0, 500, "ms", theme,
                        v => ApplyAndRefresh(s => (s.General with { HoverDwellMs = (int)v }, s.Profiles))),
                    BuildSliderRow("Leave Close Delay", g.CloseDelayMs, 100, 1200, "ms", theme,
                        v => ApplyAndRefresh(s => (s.General with { CloseDelayMs = (int)v }, s.Profiles)))
                ]));
                break;

            case "Module Layout Studio":
                ContentHost.Children.Add(BuildSectionLabel("HORIZONTAL PAGE SEQUENCE", theme));
                var layoutRows = new List<UIElement>();
                var profile = _settingsStore.ActiveProfile;
                for (var idx = 0; idx < profile.OrderedPageIds.Count; idx++)
                {
                    var id = profile.OrderedPageIds[idx];
                    var desc = FeatureCatalog.ById.GetValueOrDefault(id);
                    var isEnabled = NavigationReducer.IsEffectivelyEnabled(id, g.EnabledModuleIds, g.DeveloperMode);
                    var isHidden = profile.HiddenPageIds.Contains(id);

                    var controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    var leftBtn = CreateIconGhostButton("\uE76B", idx > 0, theme, () => MovePage(id, -1));
                    System.Windows.Automation.AutomationProperties.SetAutomationId(leftBtn, $"settings.layout.moveLeft.{id}");
                    var rightBtn = CreateIconGhostButton("\uE76C", idx + 1 < profile.OrderedPageIds.Count, theme, () => MovePage(id, 1));
                    System.Windows.Automation.AutomationProperties.SetAutomationId(rightBtn, $"settings.layout.moveRight.{id}");

                    var curPreset = profile.PageSizes.TryGetValue(id, out var ps) ? ps.Preset : "standard";
                    var sizeIdx = curPreset switch { "small" => 0, "large" => 2, _ => 1 };
                    var sizeSegmented = CreateSegmentedControl(["S", "M", "L"], sizeIdx, theme, sIdx =>
                    {
                        if (desc is null) return;
                        var (pName, sz) = sIdx switch
                        {
                            0 => ("small", desc.MinSize),
                            2 => ("large", desc.MaxSize),
                            _ => ("standard", desc.PreferredSize)
                        };
                        ApplyAndRefresh(s =>
                        {
                            var pIdx = s.Profiles.Profiles.FindIndex(pr => pr.Id == s.General.ActiveProfileId);
                            if (pIdx >= 0) s.Profiles.Profiles[pIdx].PageSizes[id] = new PageSizePreference(pName, sz.Width, sz.Height);
                            return s;
                        });
                    });
                    sizeSegmented.Margin = new Thickness(8, 0, 8, 0);
                    System.Windows.Automation.AutomationProperties.SetAutomationId(sizeSegmented, $"settings.layout.size.{id}");

                    var visBtn = CreatePillButton(isHidden ? "Show" : "Hide", theme, () =>
                        ApplyAndRefresh(s =>
                        {
                            var pIdx = s.Profiles.Profiles.FindIndex(pr => pr.Id == s.General.ActiveProfileId);
                            if (pIdx >= 0)
                            {
                                if (s.Profiles.Profiles[pIdx].HiddenPageIds.Contains(id))
                                    s.Profiles.Profiles[pIdx].HiddenPageIds.Remove(id);
                                else
                                    s.Profiles.Profiles[pIdx].HiddenPageIds.Add(id);
                            }
                            return s;
                        }));

                    controls.Children.Add(leftBtn);
                    controls.Children.Add(rightBtn);
                    controls.Children.Add(sizeSegmented);
                    controls.Children.Add(visBtn);

                    var statusSuffix = !isEnabled ? "Disabled" : isHidden ? "Hidden" : "Visible in dock";
                    layoutRows.Add(BuildSettingRow($"{desc?.DefaultTitle ?? id}", $"{desc?.FeatureCode ?? id} · {statusSuffix}", theme, controls));
                }
                ContentHost.Children.Add(BuildGroupedCard(theme, layoutRows));
                break;

            case "Features":
                ContentHost.Children.Add(BuildSectionLabel("DEVELOPER OPT-IN GATE", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildToggleRow("Developer Mode", "Unlocks F17 AI Usage and F19 Developer Dashboard.", g.DeveloperMode, theme,
                        on => ApplyAndRefresh(s => (s.General with { DeveloperMode = on }, s.Profiles)))
                ]));

                ContentHost.Children.Add(BuildSectionLabel("ALL 13 CONFIGURABLE CAPABILITIES", theme));
                var featRows = new List<UIElement>();
                foreach (var desc in FeatureCatalog.ConfigurableCapabilities)
                {
                    var isChecked = g.EnabledModuleIds.Contains(desc.Id);
                    var runState = _lifecycle.GetState(desc.Id);
                    var toggle = new CheckBox
                    {
                        Style = (Style)System.Windows.Application.Current.FindResource("NexoraToggleSwitch"),
                        IsChecked = isChecked,
                        IsEnabled = !desc.DeveloperOnly || g.DeveloperMode,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    System.Windows.Automation.AutomationProperties.SetAutomationId(toggle, $"settings.feature.{desc.Id}");
                    System.Windows.Automation.AutomationProperties.SetName(toggle, desc.DefaultTitle);
                    toggle.Checked += (_, _) => ToggleFeature(desc.Id, true);
                    toggle.Unchecked += (_, _) => ToggleFeature(desc.Id, false);

                    var subtitle = $"{desc.FeatureCode} · State: {runState}" + (desc.DeveloperOnly ? " · Requires Developer Mode" : "");
                    featRows.Add(BuildSettingRow(desc.DefaultTitle, subtitle, theme, toggle));
                }
                ContentHost.Children.Add(BuildGroupedCard(theme, featRows));

                ContentHost.Children.Add(BuildSectionLabel("OPTIONAL BROWSER BEHAVIOR", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildToggleRow("Hide When Browsing Tabs (Optional)", "Off by default. Turn on if you face difficulty clicking multiple top tabs in Chrome, Edge, Brave, or Firefox.", g.HideWhenBrowserActive, theme,
                        on => ApplyAndRefresh(s => (s.General with { HideWhenBrowserActive = on }, s.Profiles)))
                ]));
                break;

            case "Workspaces":
                ContentHost.Children.Add(BuildSectionLabel("MANUAL PROFILES", theme));
                var profRows = new List<UIElement>();
                foreach (var wp in _settingsStore.Profiles.Profiles)
                {
                    var isActive = wp.Id == g.ActiveProfileId;
                    var rowCtrl = new StackPanel { Orientation = Orientation.Horizontal };
                    rowCtrl.Children.Add(CreatePillButton(isActive ? "Active" : "Switch", theme,
                        () => ApplyAndRefresh(s => (s.General with { ActiveProfileId = wp.Id }, s.Profiles)), accent: isActive));
                    if (wp.Id != WorkspaceProfile.DefaultProfileId)
                    {
                        var del = CreatePillButton("Delete", theme, () =>
                            ApplyAndRefresh(s =>
                            {
                                s.Profiles.Profiles.RemoveAll(p => p.Id == wp.Id);
                                return (s.General with { ActiveProfileId = WorkspaceProfile.DefaultProfileId }, s.Profiles);
                            }));
                        del.Margin = new Thickness(8, 0, 0, 0);
                        rowCtrl.Children.Add(del);
                    }
                    profRows.Add(BuildSettingRow(wp.Name, $"{wp.OrderedPageIds.Count} page slots · Manual switch only", theme, rowCtrl));
                }
                ContentHost.Children.Add(BuildGroupedCard(theme, profRows));

                ContentHost.Children.Add(BuildSectionLabel("NEW WORKSPACE", theme));
                var newName = new TextBox
                {
                    Style = (Style)System.Windows.Application.Current.FindResource("NexoraTextBoxStyle"),
                    Width = 220,
                    Text = "Focus Workspace"
                };
                var createBtn = CreatePillButton("Create Profile", theme, () =>
                {
                    var trimmed = newName.Text.Trim();
                    if (trimmed.Length is >= 1 and <= 64 && _settingsStore.Profiles.Profiles.Count < 30)
                    {
                        var newId = Guid.NewGuid().ToString();
                        ApplyAndRefresh(s =>
                        {
                            var clone = _settingsStore.ActiveProfile.DeepClone() with { Id = newId, Name = trimmed };
                            s.Profiles.Profiles.Add(clone);
                            return (s.General with { ActiveProfileId = newId }, s.Profiles);
                        });
                    }
                }, accent: true);
                createBtn.Margin = new Thickness(10, 0, 0, 0);
                var addWrap = new StackPanel { Orientation = Orientation.Horizontal };
                addWrap.Children.Add(newName);
                addWrap.Children.Add(createBtn);
                ContentHost.Children.Add(BuildGroupedCard(theme, [BuildSettingRow("Profile Name", "Clones current layout without auto-enabling modules.", theme, addWrap)]));
                break;

            case "Animations":
                ContentHost.Children.Add(BuildIslandStudioPreview(theme));
                ContentHost.Children.Add(BuildSectionLabel("MOTION ENGINE", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSliderRow("Animation Speed", Math.Round(g.CustomAppearance.AnimationSpeed * 100), 75, 150, "%", theme,
                        v => ApplyAndRefresh(s => (s.General with { CustomAppearance = s.General.CustomAppearance with { AnimationSpeed = v / 100.0 } }, s.Profiles))),
                    BuildSettingRow("Reduced Motion", "Respects OS accessibility or forces snap/fade.", theme,
                        CreateSegmentedControl(["System", "On", "Off"], (int)g.ReducedMotionOverride, theme, idx =>
                            ApplyAndRefresh(s => (s.General with { ReducedMotionOverride = (ReducedMotionOverride)idx }, s.Profiles))))
                ]));
                break;

            case "Displays":
                ContentHost.Children.Add(BuildSectionLabel("DISPLAY & FULLSCREEN SAFETY", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Fullscreen Policy", "Behavior when a fullscreen app or game is active.", theme,
                        CreateSegmentedControl(["Hide", "Compact", "Visible"], (int)g.FullscreenMode, theme, idx =>
                            ApplyAndRefresh(s => (s.General with { FullscreenMode = (FullscreenPolicy)idx }, s.Profiles)))),
                    BuildToggleRow("Hide When Browsing Tabs (Optional)", "Off by default. Turn on if the island gets in the way while switching multiple tabs in Chrome, Edge, Brave, or Firefox.", g.HideWhenBrowserActive, theme,
                        on => ApplyAndRefresh(s => (s.General with { HideWhenBrowserActive = on }, s.Profiles))),
                    BuildSliderRow("Horizontal Anchor Offset", g.HorizontalOffset, -400, 400, "px", theme,
                        v => ApplyAndRefresh(s => (s.General with { HorizontalOffset = v }, s.Profiles))),
                    BuildSettingRow("Safe Rescue", "Immediately recenter the island at top of primary display.", theme,
                        CreatePillButton("Rescue Position", theme, _onResetIslandPosition, accent: true))
                ]));
                break;

            case "General":
                ContentHost.Children.Add(BuildSectionLabel("SHELL & ACCESS", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildToggleRow("Show System Tray Icon", "Quick access menu even if island is hidden.", g.ShowTrayOrMenuBarIcon, theme,
                        on => ApplyAndRefresh(s => (s.General with { ShowTrayOrMenuBarIcon = on }, s.Profiles))),
                    BuildSettingRow("Onboarding Walkthrough", "Replay the quick 1-step island tour.", theme,
                        CreatePillButton("Replay Tour", theme, _onReplayOnboarding)),
                    BuildSettingRow("Isolated Storage Path", _settingsStore.Paths.DataRoot, theme, new TextBlock { Text = "Local Only", Foreground = theme.SuccessBrush, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center })
                ]));
                break;

            case "Backup & Restore":
                ContentHost.Children.Add(BuildSectionLabel("PORTABLE CONFIGURATION", theme));
                var exportBtn = CreatePillButton("Export JSON…", theme, ExportSettingsDialog, accent: true);
                var importBtn = CreatePillButton("Import JSON…", theme, ImportSettingsDialog);
                importBtn.Margin = new Thickness(8, 0, 0, 0);
                var bPanel = new StackPanel { Orientation = Orientation.Horizontal };
                bPanel.Children.Add(exportBtn);
                bPanel.Children.Add(importBtn);
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Portable Backup", "Exports layout & appearance only. Never exports keys or permissions.", theme, bPanel)
                ]));
                break;

            case "AI Assistant":
                if (_assistantConfigStore is null || _secretVault is null) break;
                RenderAiAssistantSettings(theme);
                break;

            case "Live Activities":
                ContentHost.Children.Add(BuildSectionLabel("COMPACT PILL DISPLAY", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Activity Layout", "Show only the highest-ranked activity or multiple compact pills.", theme,
                        CreateSegmentedControl(["Single", "Multiple"], g.ActivityDisplayMode == ActivityDisplayMode.multiple ? 1 : 0, theme, idx =>
                            ApplyAndRefresh(s => (s.General with { ActivityDisplayMode = idx == 1 ? ActivityDisplayMode.multiple : ActivityDisplayMode.single }, s.Profiles)))),
                    BuildSliderRow("Max Compact Segments", g.ActivityMaxSegments, 1, 3, "", theme,
                        v => ApplyAndRefresh(s => (s.General with { ActivityMaxSegments = (int)v }, s.Profiles))),
                    BuildToggleRow("Quiet Hours", "Suppress non-urgent compact alerts during quiet hours (22:00–07:00).", g.QuietHours.Enabled, theme,
                        on => ApplyAndRefresh(s => (s.General with { QuietHours = s.General.QuietHours with { Enabled = on } }, s.Profiles)))
                ]));
                break;

            case "Media & Audio":
                ContentHost.Children.Add(BuildSectionLabel("PLAYBACK & OUTPUT", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildToggleRow("Media Player (F01)", "Native Windows media transport controls and album artwork.", g.EnabledModuleIds.Contains("media"), theme,
                        on => ToggleFeature("media", on)),
                    BuildToggleRow("Volume Control (F03)", "Master output slider and mute via shared Core Audio lease.", g.EnabledModuleIds.Contains("volume"), theme,
                        on => ToggleFeature("volume", on))
                ]));
                break;

            case "Productivity":
                ContentHost.Children.Add(BuildSectionLabel("NOTES, TASKS, POMODORO & HABITS", theme));
                var habitsMod = _lifecycle.GetInstance("habits") as HabitsModule;
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildToggleRow("Quick Notes (F10)", "500 ms debounced atomic local scratchpad (100k scalar cap).", g.EnabledModuleIds.Contains("note"), theme,
                        on => ToggleFeature("note", on)),
                    BuildToggleRow("Pomodoro Timer (F11)", "Wall-clock focus timer with sleep/wake reconciliation.", g.EnabledModuleIds.Contains("timer"), theme,
                        on => ToggleFeature("timer", on)),
                    BuildToggleRow("Tasks & Reminders (F13)", "Local task list with recurrence and internal reminders.", g.EnabledModuleIds.Contains("tasks"), theme,
                        on => ToggleFeature("tasks", on)),
                    BuildSettingRow("Daily Hydration Target", habitsMod is not null ? $"Current target: {habitsMod.Store.WaterTargetMl} mL" : "Enable Habits & Water to customize daily target.", theme,
                        CreateSegmentedControl(["1.5 L", "2.0 L", "2.5 L", "3.0 L"],
                            habitsMod?.Store.WaterTargetMl switch { 1500 => 0, 2500 => 2, 3000 => 3, _ => 1 }, theme, idx =>
                            {
                                int[] targets = [1500, 2000, 2500, 3000];
                                habitsMod?.Store.SetWaterGoal(targets[idx], HydrationUnit.ml);
                                RenderSelectedCategory();
                            }))
                ]));
                break;

            case "Developer":
                ContentHost.Children.Add(BuildSectionLabel("DEVELOPER MODE GATE", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildToggleRow("Enable Developer Mode", "Required gate for F17 AI Usage and F19 Developer Dashboard.", g.DeveloperMode, theme,
                        on => ApplyAndRefresh(s => (s.General with { DeveloperMode = on }, s.Profiles))),
                    BuildToggleRow("AI Usage Monitor (F17)", "Consented local CLI status checks (no background polling).", g.EnabledModuleIds.Contains("ai"), theme,
                        on => ToggleFeature("ai", on)),
                    BuildToggleRow("Mini Developer Dashboard (F19)", "Read-only Git branch/dirty status and localhost port health.", g.EnabledModuleIds.Contains("devdashboard"), theme,
                        on => ToggleFeature("devdashboard", on))
                ]));
                break;

            case "Shortcuts":
                ContentHost.Children.Add(BuildSectionLabel("BUILT-IN NAVIGATION & ACCESSIBILITY", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Switch Modules", "Horizontal trackpad swipe, horizontal mouse wheel, Left/Right arrows, or click dock icons.", theme,
                        new TextBlock { Text = "← / →", Foreground = theme.AccentBrush, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }),
                    BuildSettingRow("Collapse / Cancel", "Collapses the expanded island (or cancels Color Picker / Search).", theme,
                        new TextBlock { Text = "Esc", Foreground = theme.AccentBrush, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }),
                    BuildSettingRow("System Tray Backup", "Double-click or right-click tray icon anytime if island is hidden.", theme,
                        new TextBlock { Text = "Tray Icon", Foreground = theme.TextSecondaryBrush, VerticalAlignment = VerticalAlignment.Center })
                ]));
                break;

            case "Privacy":
                ContentHost.Children.Add(BuildSectionLabel("LOCAL DATA & PRIVACY CONTROLS", theme));
                var clearClipBtn = CreatePillButton("Clear Clipboard", theme, () =>
                {
                    (_lifecycle.GetInstance("clipboard") as ClipboardModule)?.Store.ClearAll();
                    MessageBox.Show(this, "In-memory clipboard history cleared.", "Nexora Privacy", MessageBoxButton.OK, MessageBoxImage.Information);
                });
                var clearAiBtn = CreatePillButton("Clear AI Chat", theme, () =>
                {
                    (_lifecycle.GetInstance("assistant") as AssistantModule)?.ClearConversation();
                    MessageBox.Show(this, "AI conversation cleared.", "Nexora Privacy", MessageBoxButton.OK, MessageBoxImage.Information);
                });
                var openDataBtn = CreatePillButton("Open Data Folder", theme, () =>
                {
                    Directory.CreateDirectory(_settingsStore.Paths.DataRoot);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { _settingsStore.Paths.DataRoot } });
                }, accent: true);
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Zero Telemetry Guarantee", "Nexora sends zero analytics or background traffic. All notes, tasks, and preferences stay local.", theme,
                        openDataBtn),
                    BuildSettingRow("Smart Clipboard History", "Optional history lives in memory only unless explicitly saved as snippets.", theme, clearClipBtn),
                    BuildSettingRow("AI Transcript", "Clears active conversation messages immediately.", theme, clearAiBtn)
                ]));
                break;

            case "About & Updates":
                var aboutBrand = new StackPanel { Orientation = Orientation.Horizontal };
                var logoImg = new System.Windows.Controls.Image
                {
                    Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Nexora;component/Assets/nexora-logo.png")),
                    Width = 38,
                    Height = 38,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                System.Windows.Media.RenderOptions.SetBitmapScalingMode(logoImg, System.Windows.Media.BitmapScalingMode.HighQuality);
                var brandTextStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                brandTextStack.Children.Add(new TextBlock { Text = "Nexora Desktop", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = theme.TextPrimaryBrush });
                brandTextStack.Children.Add(new TextBlock { Text = "Your island. Your rules.", FontSize = 12, Foreground = theme.TextSecondaryBrush });
                aboutBrand.Children.Add(logoImg);
                aboutBrand.Children.Add(brandTextStack);
                ContentHost.Children.Add(new Border
                {
                    Background = theme.SurfaceBrush,
                    BorderBrush = theme.DividerBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(16, 14, 16, 14),
                    Margin = new Thickness(0, 0, 0, 16),
                    Child = aboutBrand
                });

                ContentHost.Children.Add(BuildSectionLabel("NEXORA 1.0", theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow("Version", "Nexora 1.0.0 · Open-source MIT License · Native .NET 10 WPF (Windows x64)", theme,
                        new TextBlock { Text = "v1.0.0", Foreground = theme.AccentBrush, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center }),
                    BuildSettingRow("Update Checks", "Choose whether Nexora checks for new releases or stays completely offline.", theme,
                        CreateSegmentedControl(["Manual", "Notify", "Off"], (int)g.UpdateChoice, theme, idx =>
                            ApplyAndRefresh(s => (s.General with { UpdateChoice = (UpdateChoice)idx }, s.Profiles))))
                ]));
                break;

            default:
                ContentHost.Children.Add(BuildSectionLabel(_selectedCategory.ToUpperInvariant(), theme));
                ContentHost.Children.Add(BuildGroupedCard(theme,
                [
                    BuildSettingRow($"{_selectedCategory} Preferences", "All changes apply immediately and persist atomically.", theme,
                        new TextBlock { Text = "Ready", Foreground = theme.AccentBrush, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center })
                ]));
                break;
        }
    }

    private void RenderAiAssistantSettings(ResolvedTheme theme)
    {
        var ac = _assistantConfigStore!.Config;
        if (AiAssistantCatalog.IsByok(ac.Provider)) _lastByokProvider = ac.Provider;
        var mode = AiAssistantCatalog.GetMode(ac.Provider);
        var resolvedModel = AiAssistantCatalog.ResolveModel(ac);

        // 1. Live Status Banner with resolved active model
        var secretKey = AiAssistantCatalog.SecretKeyFor(ac.Provider);
        var hasKey = secretKey is null || _secretVault!.HasSecret(secretKey);
        var (statusTitle, statusDesc, statusColor) = ac.Provider switch
        {
            AiProviderKind.none => ("Disconnected · Zero Network Traffic", "Choose BYOK Cloud (API key) or Local Llama below. Nothing is sent until you ask a question.", theme.TextSecondaryBrush),
            AiProviderKind.ollama => ($"Ready · Local Llama ({resolvedModel})", $"Offline Ollama endpoint {ac.OllamaBaseUrl}. Default: Llama 3.3 70B.", theme.SuccessBrush),
            _ when hasKey => ($"Ready · BYOK {ac.Provider.ToString().ToUpperInvariant()} ({resolvedModel})", "API key encrypted in Windows DPAPI Vault. Click Test Connection below to verify.", theme.SuccessBrush),
            _ => ($"API Key Required · {ac.Provider.ToString().ToUpperInvariant()}", $"Model `{resolvedModel}` selected. Paste your personal key below and click Save Key.", theme.WarningBrush)
        };

        var statusBanner = new Border
        {
            Background = theme.SurfaceBrush,
            BorderBrush = theme.DividerBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 16)
        };
        var stStack = new StackPanel();
        var stTop = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        stTop.Children.Add(new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = statusColor, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        stTop.Children.Add(new TextBlock { Text = statusTitle, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = theme.TextPrimaryBrush });
        stStack.Children.Add(stTop);
        stStack.Children.Add(new TextBlock { Text = statusDesc, FontSize = 12, Foreground = theme.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap });
        statusBanner.Child = stStack;
        ContentHost.Children.Add(statusBanner);

        // 2. Mode Selection (Off / BYOK Cloud / Local Llama)
        ContentHost.Children.Add(BuildSectionLabel("AI MODE (BYOK OR LOCAL LLAMA)", theme));
        ContentHost.Children.Add(BuildGroupedCard(theme,
        [
            BuildSettingRow("Assistant Mode", "Use your own cloud key (BYOK) or run Llama locally via Ollama.", theme,
                CreateSegmentedControl(["Off", "BYOK Cloud", "Local Llama"], (int)mode, theme, idx =>
                {
                    _aiTestStatus = "";
                    var targetProvider = idx switch
                    {
                        1 => _lastByokProvider,
                        2 => AiProviderKind.ollama,
                        _ => AiProviderKind.none
                    };
                    var nextModelId = targetProvider == ac.Provider ? ac.ModelId : "";
                    _assistantConfigStore.Save(_assistantConfigStore.Config with { Provider = targetProvider, ModelId = nextModelId });
                    (_lifecycle.GetInstance("assistant") as AssistantModule)?.ClearConversation();
                    _onSettingsMutated();
                    RenderSelectedCategory();
                }))
        ]));

        // 3. Context-Aware Provider & Model Settings
        if (mode == AiMode.off)
        {
            ContentHost.Children.Add(BuildSectionLabel("CHOOSE HOW TO RUN NEXORA AI", theme));
            ContentHost.Children.Add(BuildGroupedCard(theme,
            [
                BuildSettingRow("BYOK Cloud (Groq / Gemini)", $"Fast cloud inference defaulting to Llama 3.3 70B (`{AiAssistantCatalog.DefaultCloudLlama70B}`). Key stored in OS Vault.", theme,
                    CreatePillButton("Use BYOK", theme, () =>
                    {
                        _aiTestStatus = "";
                        _assistantConfigStore.Save(_assistantConfigStore.Config with { Provider = _lastByokProvider, ModelId = "" });
                        _onSettingsMutated();
                        RenderSelectedCategory();
                    }, accent: true)),
                BuildSettingRow("Local Llama (Ollama)", $"100% private offline inference defaulting to Llama 3.3 70B (`{AiAssistantCatalog.DefaultLocalLlama70B}`).", theme,
                    CreatePillButton("Use Local Llama", theme, () =>
                    {
                        _aiTestStatus = "";
                        _assistantConfigStore.Save(_assistantConfigStore.Config with { Provider = AiProviderKind.ollama, ModelId = "" });
                        _onSettingsMutated();
                        RenderSelectedCategory();
                    }))
            ]));
            return;
        }

        ContentHost.Children.Add(BuildSectionLabel(mode == AiMode.byok ? "BYOK PROVIDER & KEY" : "LOCAL LLAMA ENDPOINT", theme));
        var setupRows = new List<UIElement>();

        if (mode == AiMode.byok)
        {
            setupRows.Add(BuildSettingRow("Cloud Provider", "Select your personal API provider.", theme,
                CreateSegmentedControl(["Groq", "Gemini"], ac.Provider == AiProviderKind.gemini ? 1 : 0, theme, idx =>
                {
                    _aiTestStatus = "";
                    var nextProv = idx == 1 ? AiProviderKind.gemini : AiProviderKind.groq;
                    _lastByokProvider = nextProv;
                    _assistantConfigStore.Save(_assistantConfigStore.Config with { Provider = nextProv, ModelId = "" });
                    (_lifecycle.GetInstance("assistant") as AssistantModule)?.ClearConversation();
                    _onSettingsMutated();
                    RenderSelectedCategory();
                })));

            var keyBox = new PasswordBox { Style = (Style)System.Windows.Application.Current.FindResource("NexoraPasswordBoxStyle"), Width = 180 };
            var saveKeyBtn = CreatePillButton("Save Key", theme, () =>
            {
                if (!string.IsNullOrWhiteSpace(keyBox.Password) && secretKey is not null)
                {
                    _secretVault!.SaveSecret(secretKey, keyBox.Password.Trim());
                    keyBox.Clear();
                    _aiTestStatus = "Saved securely in Windows DPAPI Vault ✓";
                    RenderSelectedCategory();
                }
            }, accent: true);
            saveKeyBtn.Margin = new Thickness(6, 0, 0, 0);
            var delKeyBtn = CreatePillButton("Remove", theme, () =>
            {
                if (secretKey is not null) _secretVault!.DeleteSecret(secretKey);
                _aiTestStatus = "Key removed from Vault";
                RenderSelectedCategory();
            });
            delKeyBtn.Margin = new Thickness(6, 0, 0, 0);
            var keyRow = new StackPanel { Orientation = Orientation.Horizontal };
            keyRow.Children.Add(keyBox);
            keyRow.Children.Add(saveKeyBtn);
            if (hasKey) keyRow.Children.Add(delKeyBtn);

            var hint = ac.Provider == AiProviderKind.groq
                ? (hasKey ? "Encrypted key saved ✓ · console.groq.com" : "Paste your Groq key from console.groq.com")
                : (hasKey ? "Encrypted key saved ✓ · aistudio.google.com" : "Paste your Gemini key from aistudio.google.com");
            setupRows.Add(BuildSettingRow("API Key (OS Vault)", hint, theme, keyRow));
        }
        else
        {
            var urlBox = new TextBox
            {
                Style = (Style)System.Windows.Application.Current.FindResource("NexoraTextBoxStyle"),
                Width = 200,
                Text = ac.OllamaBaseUrl,
                Tag = "http://127.0.0.1:11434"
            };
            var applyUrlBtn = CreatePillButton("Apply", theme, () =>
            {
                var nextUrl = string.IsNullOrWhiteSpace(urlBox.Text) ? "http://127.0.0.1:11434" : urlBox.Text.Trim();
                _assistantConfigStore.Save(_assistantConfigStore.Config with { OllamaBaseUrl = nextUrl });
                _aiTestStatus = $"Endpoint updated to {nextUrl}";
                _onSettingsMutated();
                RenderSelectedCategory();
            });
            applyUrlBtn.Margin = new Thickness(6, 0, 0, 0);
            var urlRow = new StackPanel { Orientation = Orientation.Horizontal };
            urlRow.Children.Add(urlBox);
            urlRow.Children.Add(applyUrlBtn);
            setupRows.Add(BuildSettingRow("Ollama URL", $"Run `ollama serve` locally. Pull 70B: `ollama pull {AiAssistantCatalog.DefaultLocalLlama70B}`.", theme, urlRow));
        }
        ContentHost.Children.Add(BuildGroupedCard(theme, setupRows));

        // 4. Easy Model Selection (One-Tap Presets + Custom Override)
        var defaultModel = AiAssistantCatalog.DefaultModelFor(ac.Provider);
        ContentHost.Children.Add(BuildSectionLabel($"MODEL (DEFAULT: {defaultModel})", theme));

        var presetWrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var preset in AiAssistantCatalog.GetPresets(ac.Provider))
        {
            var isActive = string.Equals(resolvedModel, preset.ModelId, StringComparison.OrdinalIgnoreCase);
            var chip = CreatePillButton($"{preset.Label} · {preset.Badge}", theme, () =>
            {
                var saveId = preset.ModelId == defaultModel ? "" : preset.ModelId;
                _assistantConfigStore.Save(_assistantConfigStore.Config with { ModelId = saveId });
                _aiTestStatus = $"Active model set to {preset.ModelId}";
                _onSettingsMutated();
                RenderSelectedCategory();
            }, accent: isActive);
            chip.Margin = new Thickness(0, 2, 6, 2);
            presetWrap.Children.Add(chip);
        }

        var modelBox = new TextBox
        {
            Style = (Style)System.Windows.Application.Current.FindResource("NexoraTextBoxStyle"),
            Width = 210,
            Text = ac.ModelId,
            Tag = $"Default: {defaultModel}"
        };
        var applyModelBtn = CreatePillButton("Apply", theme, () =>
        {
            var trimmed = modelBox.Text.Trim();
            var saveId = trimmed == defaultModel ? "" : trimmed;
            _assistantConfigStore.Save(_assistantConfigStore.Config with { ModelId = saveId });
            _aiTestStatus = $"Active model set to {(string.IsNullOrEmpty(saveId) ? defaultModel : saveId)}";
            _onSettingsMutated();
            RenderSelectedCategory();
        });
        applyModelBtn.Margin = new Thickness(6, 0, 0, 0);
        var modelInputRow = new StackPanel { Orientation = Orientation.Horizontal };
        modelInputRow.Children.Add(modelBox);
        modelInputRow.Children.Add(applyModelBtn);
        if (!string.IsNullOrWhiteSpace(ac.ModelId))
        {
            var resetDefaultBtn = CreatePillButton("Reset 70B", theme, () =>
            {
                _assistantConfigStore.Save(_assistantConfigStore.Config with { ModelId = "" });
                _aiTestStatus = $"Reset to default ({defaultModel})";
                _onSettingsMutated();
                RenderSelectedCategory();
            });
            resetDefaultBtn.Margin = new Thickness(6, 0, 0, 0);
            modelInputRow.Children.Add(resetDefaultBtn);
        }

        ContentHost.Children.Add(BuildGroupedCard(theme,
        [
            BuildSettingRow("Quick Presets", "Click any model preset to switch immediately.", theme, presetWrap),
            BuildSettingRow("Custom Model Slug", $"Leave blank for `{defaultModel}`.", theme, modelInputRow)
        ]));

        // 5. Privacy & Connection Verification
        ContentHost.Children.Add(BuildSectionLabel("VERIFY & LAUNCH", theme));
        var actionRow = new StackPanel { Orientation = Orientation.Horizontal };
        var testBtn = CreatePillButton("Test Connection", theme, () =>
        {
            _aiTestStatus = "Testing connection…";
            RenderSelectedCategory();
            _ = Task.Run(async () =>
            {
                using var client = new HttpAiClient();
                var (_, msg) = await client.TestConnectionAsync(_assistantConfigStore.Config, _secretVault!);
                _aiTestStatus = msg;
                await Dispatcher.InvokeAsync(RenderSelectedCategory);
            });
        }, accent: true);
        actionRow.Children.Add(testBtn);

        if (_onOpenAiInIsland is not null)
        {
            var openBtn = CreatePillButton("Open in Island →", theme, _onOpenAiInIsland);
            openBtn.Margin = new Thickness(8, 0, 0, 0);
            actionRow.Children.Add(openBtn);
        }

        ContentHost.Children.Add(BuildGroupedCard(theme,
        [
            BuildToggleRow("Keep Local Chat History", "Off by default — clears transcript when Nexora exits or module disables.", ac.HistoryEnabled, theme,
                on => _assistantConfigStore.Save(_assistantConfigStore.Config with { HistoryEnabled = on })),
            BuildSettingRow("Connection Check", string.IsNullOrEmpty(_aiTestStatus) ? "Manual check only — zero background requests." : _aiTestStatus, theme, actionRow)
        ]));
    }

    private Border BuildIslandStudioPreview(ResolvedTheme theme)
    {
        var backdropBg = theme.SurfaceBrush is SolidColorBrush sc && theme.ShellBrush is SolidColorBrush sh
            ? new LinearGradientBrush(sc.Color, sh.Color, 45)
            : theme.SurfaceBrush;
        var backdrop = new Border
        {
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(24, 18, 24, 22),
            Margin = new Thickness(0, 0, 0, 18),
            BorderBrush = theme.DividerBrush,
            BorderThickness = new Thickness(1),
            Background = backdropBg
        };

        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(new TextBlock
        {
            Text = "ISLAND STUDIO · LIVE PREVIEW",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = theme.AccentBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 12)
        });

        // Mini resting pill preview
        var pill = new Border
        {
            Width = 106,
            Height = 24,
            CornerRadius = new CornerRadius(12),
            Background = theme.ShellBrush,
            BorderBrush = theme.BorderBrush,
            BorderThickness = new Thickness(theme.BorderWidth),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 12)
        };
        var pillStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        pillStack.Children.Add(new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = theme.AccentBrush, Margin = new Thickness(0, 0, 6, 0) });
        pillStack.Children.Add(new TextBlock { Text = "nexora", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = theme.TextPrimaryBrush });
        pill.Child = pillStack;
        stack.Children.Add(pill);

        // Mini expanded preview
        var previewIsland = new Border
        {
            Width = 390,
            Background = theme.ShellBrush,
            BorderBrush = theme.BorderBrush,
            BorderThickness = new Thickness(theme.BorderWidth),
            CornerRadius = new CornerRadius(theme.CornerRadius),
            Padding = new Thickness(16, 12, 16, 12)
        };
        var inner = new StackPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        top.Children.Add(new TextBlock { Text = "♪  Media", Foreground = theme.TextPrimaryBrush, FontWeight = FontWeights.SemiBold, FontSize = 13 });
        var gearHint = new TextBlock { Text = "⚙ Settings", Foreground = theme.AccentBrush, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Right };
        top.Children.Add(gearHint);
        inner.Children.Add(top);

        var card = new Border { Background = theme.SurfaceBrush, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9) };
        var cardStack = new StackPanel();
        cardStack.Children.Add(new TextBlock { Text = DemoSnapshotData.Sample.MediaTitle, Foreground = theme.TextPrimaryBrush, FontWeight = FontWeights.SemiBold, FontSize = 12.5 });
        cardStack.Children.Add(new TextBlock { Text = DemoSnapshotData.Sample.MediaArtist, Foreground = theme.TextSecondaryBrush, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) });
        card.Child = cardStack;
        inner.Children.Add(card);

        previewIsland.Child = inner;
        stack.Children.Add(previewIsland);
        backdrop.Child = stack;
        return backdrop;
    }

    private UIElement BuildThemeSwatchCard(ThemePresetDefinition preset, GeneralSettings g, ResolvedTheme theme)
    {
        var isActive = ThemePresetCatalog.IsActive(preset, g);
        var card = new Border
        {
            Width = 216,
            Margin = new Thickness(0, 0, 10, 10),
            Padding = new Thickness(12, 10, 12, 10),
            CornerRadius = new CornerRadius(12),
            Background = isActive ? theme.ElevatedSurfaceBrush : theme.SurfaceBrush,
            BorderBrush = isActive ? theme.AccentBrush : theme.DividerBrush,
            BorderThickness = new Thickness(isActive ? 1.5 : 1),
            Cursor = System.Windows.Input.Cursors.Hand
        };

        var root = new StackPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = ThemeResolver.BrushFromHex(preset.BackgroundHex, "#09090B"), Stroke = theme.DividerBrush, StrokeThickness = 1, Margin = new Thickness(0, 0, -4, 0) });
        dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = ThemeResolver.BrushFromHex(preset.SurfaceHex, "#141418"), Stroke = theme.DividerBrush, StrokeThickness = 1, Margin = new Thickness(0, 0, -4, 0) });
        dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = ThemeResolver.BrushFromHex(preset.AccentHex, "#8AB4FF"), Stroke = theme.DividerBrush, StrokeThickness = 1 });
        DockPanel.SetDock(dots, Dock.Left);
        top.Children.Add(dots);

        if (isActive)
        {
            var badge = new TextBlock { Text = "✓ Active", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = theme.AccentBrush, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(badge, Dock.Right);
            top.Children.Add(badge);
        }

        root.Children.Add(top);
        root.Children.Add(new TextBlock { Text = preset.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = theme.TextPrimaryBrush });
        root.Children.Add(new TextBlock { Text = preset.Tagline, FontSize = 11, Foreground = theme.TextSecondaryBrush, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });

        var btn = new Button
        {
            Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"),
            Content = root,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0)
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(btn, $"settings.theme.{preset.Id}");
        System.Windows.Automation.AutomationProperties.SetName(btn, preset.Name);
        btn.Click += (_, _) => ApplyAndRefresh(s => (ThemePresetCatalog.Apply(preset, s.General), s.Profiles));
        card.Child = btn;
        return card;
    }

    private static TextBlock BuildSectionLabel(string text, ResolvedTheme theme) => new()
    {
        Text = text,
        FontSize = 11,
        FontWeight = FontWeights.SemiBold,
        Foreground = theme.TextSecondaryBrush,
        Margin = new Thickness(4, 4, 0, 8)
    };

    private static Border BuildGroupedCard(ResolvedTheme theme, IReadOnlyList<UIElement> rows)
    {
        var card = new Border
        {
            Background = theme.SurfaceBrush,
            BorderBrush = theme.DividerBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(0, 0, 0, 18),
            Padding = new Thickness(16, 4, 16, 4)
        };

        var stack = new StackPanel();
        for (var i = 0; i < rows.Count; i++)
        {
            stack.Children.Add(rows[i]);
            if (i + 1 < rows.Count)
            {
                stack.Children.Add(new Border { Height = 1, Background = theme.DividerBrush, Opacity = 0.6 });
            }
        }
        card.Child = stack;
        return card;
    }

    private static Grid BuildSettingRow(string title, string subtitle, ResolvedTheme theme, UIElement rightControl)
    {
        var grid = new Grid { Margin = new Thickness(0, 11, 0, 11) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.Medium, Foreground = theme.TextPrimaryBrush });
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            left.Children.Add(new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = theme.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        }

        Grid.SetColumn(left, 0);
        Grid.SetColumn(rightControl, 1);
        grid.Children.Add(left);
        grid.Children.Add(rightControl);
        return grid;
    }

    private static Grid BuildToggleRow(string title, string subtitle, bool value, ResolvedTheme theme, Action<bool> onChanged)
    {
        var toggle = new CheckBox
        {
            Style = (Style)System.Windows.Application.Current.FindResource("NexoraToggleSwitch"),
            IsChecked = value,
            VerticalAlignment = VerticalAlignment.Center
        };
        System.Windows.Automation.AutomationProperties.SetName(toggle, title);
        toggle.Checked += (_, _) => onChanged(true);
        toggle.Unchecked += (_, _) => onChanged(false);
        return BuildSettingRow(title, subtitle, theme, toggle);
    }

    private static StackPanel BuildSliderRow(string title, double value, double min, double max, string unit, ResolvedTheme theme, Action<double> onCommit)
    {
        var wrap = new StackPanel { Margin = new Thickness(0, 11, 0, 11) };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        top.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.Medium, Foreground = theme.TextPrimaryBrush });
        var valText = new TextBlock { Text = $"{value:0}{unit}", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = theme.AccentBrush, HorizontalAlignment = HorizontalAlignment.Right };
        top.Children.Add(valText);

        var slider = new Slider { Minimum = min, Maximum = max, Value = value, IsSnapToTickEnabled = true, TickFrequency = 1 };
        slider.ValueChanged += (_, e) => valText.Text = $"{e.NewValue:0}{unit}";
        slider.PreviewMouseLeftButtonUp += (_, _) => onCommit(slider.Value);
        slider.KeyUp += (_, _) => onCommit(slider.Value);

        wrap.Children.Add(top);
        wrap.Children.Add(slider);
        return wrap;
    }

    private static Border CreateSegmentedControl(IReadOnlyList<string> labels, int selectedIndex, ResolvedTheme theme, Action<int> onSelect)
    {
        var outer = new Border
        {
            Background = theme.ShellBrush,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(3),
            VerticalAlignment = VerticalAlignment.Center
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < labels.Count; i++)
        {
            var idx = i;
            var isSel = i == selectedIndex;
            var btn = new Button
            {
                Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"),
                Content = labels[i],
                FontSize = 12,
                FontWeight = isSel ? FontWeights.SemiBold : FontWeights.Normal,
                Padding = new Thickness(11, 5, 11, 5),
                Background = isSel ? theme.ElevatedSurfaceBrush : System.Windows.Media.Brushes.Transparent,
                Foreground = isSel ? theme.AccentBrush : theme.TextSecondaryBrush,
                BorderBrush = isSel ? theme.DividerBrush : System.Windows.Media.Brushes.Transparent
            };
            btn.Click += (_, _) => onSelect(idx);
            row.Children.Add(btn);
        }
        outer.Child = row;
        return outer;
    }

    private static Button CreatePillButton(string label, ResolvedTheme theme, Action onClick, bool accent = false)
    {
        var btn = new Button
        {
            Content = label,
            MinHeight = 30,
            Padding = new Thickness(13, 5, 13, 5),
            Background = accent ? theme.AccentBrush : theme.ElevatedSurfaceBrush,
            Foreground = accent ? theme.AccentForegroundBrush : theme.TextPrimaryBrush,
            BorderBrush = accent ? theme.AccentBrush : theme.DividerBrush
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Button CreateIconGhostButton(string glyph, bool enabled, ResolvedTheme theme, Action onClick)
    {
        var btn = new Button
        {
            Style = (Style)System.Windows.Application.Current.FindResource("NexoraGhostButton"),
            Content = new TextBlock { FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 11, Text = glyph },
            IsEnabled = enabled,
            Width = 30,
            Height = 30,
            Padding = new Thickness(0),
            Margin = new Thickness(2, 0, 2, 0),
            Foreground = theme.TextPrimaryBrush
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private void MovePage(string id, int delta)
    {
        ApplyAndRefresh(s =>
        {
            var idx = s.Profiles.Profiles.FindIndex(pr => pr.Id == s.General.ActiveProfileId);
            if (idx < 0) return s;
            var list = s.Profiles.Profiles[idx].OrderedPageIds;
            var pos = list.IndexOf(id);
            var next = pos + delta;
            if (pos >= 0 && next >= 0 && next < list.Count)
            {
                (list[pos], list[next]) = (list[next], list[pos]);
            }
            return s;
        });
    }

    private void ToggleFeature(string id, bool enable)
    {
        ApplyAndRefresh(s =>
        {
            if (enable && !s.General.EnabledModuleIds.Contains(id))
            {
                s.General.EnabledModuleIds.Add(id);
                var pIdx = s.Profiles.Profiles.FindIndex(pr => pr.Id == s.General.ActiveProfileId);
                if (pIdx >= 0 && !s.Profiles.Profiles[pIdx].OrderedPageIds.Contains(id))
                {
                    s.Profiles.Profiles[pIdx].OrderedPageIds.Add(id);
                }
            }
            else if (!enable)
            {
                s.General.EnabledModuleIds.RemoveAll(x => x == id);
            }
            return s;
        });
    }

    private void ExportSettingsDialog()
    {
        var dlg = new SaveFileDialog { Filter = "JSON Files (*.json)|*.json", FileName = "nexora-portable-settings.json" };
        if (dlg.ShowDialog(this) == true)
        {
            File.WriteAllText(dlg.FileName, _settingsStore.ExportPortableJson());
        }
    }

    private void ImportSettingsDialog()
    {
        var dlg = new OpenFileDialog { Filter = "JSON Files (*.json)|*.json" };
        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                var json = File.ReadAllText(dlg.FileName);
                _settingsStore.ImportPortableJson(json);
                _onSettingsMutated();
                RenderSelectedCategory();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Import rejected: {ex.Message}", "Nexora Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
