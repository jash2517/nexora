using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Nexora.Core;
using Nexora.Desktop.Infrastructure;
using Nexora.Desktop.Modules;
using Nexora.Desktop.Providers;
using Nexora.Desktop.Settings;
using Nexora.Desktop.Shell;
using Application = System.Windows.Application;
using Forms = System.Windows.Forms;

namespace Nexora.Desktop;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private Forms.NotifyIcon? _trayIcon;
    private SettingsStore? _settingsStore;
    private ModuleLifecycleManager? _lifecycle;
    private NoteController? _noteController;
    private SharedAudioCoordinator? _audioCoordinator;
    private AssistantConfigStore? _assistantConfigStore;
    private ISecretVault? _secretVault;
    private DeveloperConfigStore? _developerConfigStore;
    private IslandWindow? _islandWindow;
    private SettingsWindow? _settingsWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var sw = Stopwatch.StartNew();

        var args = Environment.GetCommandLineArgs();
        var paths = NexoraPaths.Resolve(args);
        var demoMode = args.Contains("--demo", StringComparer.OrdinalIgnoreCase);
        var openSettings = args.Contains("--open-settings", StringComparer.OrdinalIgnoreCase);
        var measureMode = args.Contains("--measure", StringComparer.OrdinalIgnoreCase);
        var smokeDir = GetArgValue(args, "--smoke-test");
        var snapshotDir = GetArgValue(args, "--snapshot");

        _instanceMutex = new Mutex(true, $"Local\\Nexora_{paths.InstanceId}", out var createdNew);
        if (!createdNew && smokeDir is null && snapshotDir is null)
        {
            Shutdown(0);
            return;
        }

        _settingsStore = new SettingsStore(paths);
        _lifecycle = new ModuleLifecycleManager();
        _noteController = new NoteController(
            new FileNoteStorage(paths.NoteTextPath),
            new UiThreadNoteDebouncer(Dispatcher));
        _audioCoordinator = new SharedAudioCoordinator(() =>
            demoMode ? new DemoAudioProvider() : new WindowsAudioProvider());
        _assistantConfigStore = new AssistantConfigStore(Path.Combine(paths.DataRoot, "assistant.json"));
        _secretVault = new WindowsDpapiVault(Path.Combine(paths.DataRoot, "vault"));
        _developerConfigStore = new DeveloperConfigStore(Path.Combine(paths.DataRoot, "developer.json"));

        RegisterAllApprovedModules(paths, demoMode);

        await _lifecycle.ReconcileAsync(
            _settingsStore.General.EnabledModuleIds,
            _settingsStore.General.DeveloperMode);

        _settingsWindow = new SettingsWindow(
            _settingsStore,
            _lifecycle,
            _assistantConfigStore,
            _secretVault,
            onSettingsMutated: () => _ = ReconcileAndRefreshAsync(),
            onReplayOnboarding: () =>
            {
                _settingsStore.TryApplyChange(s => (s.General with { OnboardingCompleted = false }, s.Profiles), recordUndo: false);
                _islandWindow?.Expand(activateInput: false);
                _islandWindow?.ResolvePagesAndRender(animated: true);
            },
            onResetIslandPosition: () =>
            {
                _settingsStore.TryApplyChange(s => (s.General with { HorizontalOffset = 0, TopGap = 8, PlacementMode = PlacementMode.floating }, s.Profiles));
                _islandWindow?.ApplyGeometryAndTheme(animated: true);
            },
            onOpenAiInIsland: () =>
            {
                _islandWindow?.Expand();
                _islandWindow?.SelectPage("assistant");
            });

        _islandWindow = new IslandWindow(
            _settingsStore,
            _lifecycle,
            _noteController,
            demoMode,
            section => _settingsWindow.OpenOrFocusSection(section));

        SetupTrayIcon();
        _islandWindow.Show();
        sw.Stop();

        if (openSettings)
        {
            _settingsWindow.OpenOrFocusSection(null);
        }

        if (!string.IsNullOrWhiteSpace(smokeDir))
        {
            await RunSmokeTestAsync(smokeDir, sw.ElapsedMilliseconds);
            Shutdown(0);
            return;
        }

        if (!string.IsNullOrWhiteSpace(snapshotDir))
        {
            await CaptureSnapshotsAsync(snapshotDir);
            Shutdown(0);
            return;
        }

        if (measureMode)
        {
            var proc = Process.GetCurrentProcess();
            var payload = JsonSerializer.Serialize(new
            {
                platform = "windows",
                startupMs = sw.ElapsedMilliseconds,
                privateWorkingSetMb = Math.Round(proc.PrivateMemorySize64 / (1024.0 * 1024.0), 2),
                workingSetMb = Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 2)
            }, new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine(payload);
            Shutdown(0);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _noteController?.DeactivateAsync().GetAwaiter().GetResult();
        }
        catch { /* best effort flush */ }

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void RegisterAllApprovedModules(NexoraPaths paths, bool demoMode)
    {
        if (_lifecycle is null || _noteController is null || _audioCoordinator is null) return;
        foreach (var desc in FeatureCatalog.ConfigurableCapabilities)
        {
            switch (desc.Id)
            {
                case "media":
                    _lifecycle.RegisterFactory(desc.Id, _ => new MediaModule(
                        demoMode ? new DemoMediaProvider() : new WindowsMediaProvider()));
                    break;
                case "volume":
                    _lifecycle.RegisterFactory(desc.Id, _ => new VolumeModule(_audioCoordinator));
                    break;
                case "stats":
                    _lifecycle.RegisterFactory(desc.Id, _ => new StatsModule(
                        demoMode ? new DemoStatsProvider() : new WindowsStatsProvider(), Dispatcher));
                    break;
                case "note":
                    _lifecycle.RegisterFactory(desc.Id, _ => new QuickNotesModule(_noteController));
                    break;
                case "colorpicker":
                    _lifecycle.RegisterFactory(desc.Id, _ => new ColorPickerModule());
                    break;
                case "timer":
                    _lifecycle.RegisterFactory(desc.Id, _ => new PomodoroModule(Dispatcher));
                    break;
                case "filetray":
                    _lifecycle.RegisterFactory(desc.Id, _ => new FileTrayModule(
                        Path.Combine(paths.DataRoot, "Uploads")));
                    break;
                case "clipboard":
                    _lifecycle.RegisterFactory(desc.Id, _ => new ClipboardModule());
                    break;
                case "tasks":
                    _lifecycle.RegisterFactory(desc.Id, _ => new TasksModule(
                        Path.Combine(paths.DataRoot, "tasks.json"), Dispatcher));
                    break;
                case "habits":
                    _lifecycle.RegisterFactory(desc.Id, _ => new HabitsModule(
                        Path.Combine(paths.DataRoot, "habits.json")));
                    break;
                case "assistant":
                    _lifecycle.RegisterFactory(desc.Id, _ => new AssistantModule(_assistantConfigStore!, _secretVault!));
                    break;
                case "ai":
                    _lifecycle.RegisterFactory(desc.Id, _ => new AiUsageModule());
                    break;
                case "devdashboard":
                    _lifecycle.RegisterFactory(desc.Id, _ => new DevDashboardModule(_developerConfigStore!));
                    break;
                default:
                    _lifecycle.RegisterFactory(desc.Id, id => new Phase1ShellModule(id));
                    break;
            }
        }
    }

    private async Task ReconcileAndRefreshAsync()
    {
        if (_lifecycle is null || _settingsStore is null) return;
        await _lifecycle.ReconcileAsync(_settingsStore.General.EnabledModuleIds, _settingsStore.General.DeveloperMode);
        _islandWindow?.ResolvePagesAndRender(animated: true);
        _islandWindow?.RefreshVisibilityPolicy();
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = _settingsStore.General.ShowTrayOrMenuBarIcon;
        }
    }

    private void SetupTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Toggle Island", null, (_, _) => Dispatcher.Invoke(() => _islandWindow?.ToggleExpand()));
        menu.Items.Add("Open Nexora Settings…", null, (_, _) => Dispatcher.Invoke(() => _settingsWindow?.OpenOrFocusSection(null)));
        var hideBrowserItem = new Forms.ToolStripMenuItem("Hide When Browsing Tabs")
        {
            CheckOnClick = true,
            Checked = _settingsStore?.General.HideWhenBrowserActive ?? false
        };
        hideBrowserItem.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            _settingsStore?.TryApplyChange(s => (s.General with { HideWhenBrowserActive = hideBrowserItem.Checked }, s.Profiles));
            _islandWindow?.RefreshVisibilityPolicy();
        });
        menu.Opening += (_, _) => hideBrowserItem.Checked = _settingsStore?.General.HideWhenBrowserActive ?? false;
        menu.Items.Add(hideBrowserItem);
        menu.Items.Add("Reset Island Position", null, (_, _) => Dispatcher.Invoke(() =>
        {
            _settingsStore?.TryApplyChange(s => (s.General with { HorizontalOffset = 0, TopGap = 8 }, s.Profiles));
            _islandWindow?.ApplyGeometryAndTheme(animated: true);
        }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quit Nexora", null, (_, _) => Dispatcher.Invoke(() => Shutdown(0)));

        System.Drawing.Icon trayIconHandle;
        try
        {
            var res = GetResourceStream(new Uri("pack://application:,,,/Nexora;component/Assets/nexora-logo.png"));
            if (res is not null)
            {
                using var srcBmp = new Bitmap(res.Stream);
                using var trayBmp = new Bitmap(srcBmp, new System.Drawing.Size(32, 32));
                trayIconHandle = System.Drawing.Icon.FromHandle(trayBmp.GetHicon());
            }
            else
            {
                using var fallbackBmp = new Bitmap(16, 16);
                trayIconHandle = System.Drawing.Icon.FromHandle(fallbackBmp.GetHicon());
            }
        }
        catch
        {
            using var fallbackBmp = new Bitmap(16, 16);
            trayIconHandle = System.Drawing.Icon.FromHandle(fallbackBmp.GetHicon());
        }

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = trayIconHandle,
            Text = "Nexora — Your island. Your rules.",
            ContextMenuStrip = menu,
            Visible = _settingsStore?.General.ShowTrayOrMenuBarIcon ?? true
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(() => _islandWindow?.ToggleExpand());
    }

    private async Task RunSmokeTestAsync(string outDir, long startupMs)
    {
        Directory.CreateDirectory(outDir);
        if (_islandWindow is null || _settingsStore is null || _noteController is null || _settingsWindow is null)
            throw new InvalidOperationException("Shell not initialized");

        // 1. Expand default page (Media)
        _islandWindow.Expand();
        await Task.Delay(120);
        var defaultPages = _islandWindow.VisiblePageIds.ToArray();

        // 2. Navigate across default pages to Quick Notes and test real persistence
        _islandWindow.SelectPage("note");
        await Task.Delay(80);
        _noteController.OnUserEdit("Smoke test note persistence ✓");
        var flushed = await _noteController.FlushAsync();

        // 3. Open singleton Settings and close
        _settingsWindow.OpenOrFocusSection("Appearance");
        await Task.Delay(100);
        var settingsVisible = _settingsWindow.IsVisible;
        _settingsWindow.Hide();

        // 4. Enable ALL 19 modules + DeveloperMode and visit every page
        var all19 = FeatureCatalog.ConfigurableCapabilities.Select(c => c.Id).ToList();
        _settingsStore.TryApplyChange(s => (s.General with { DeveloperMode = true, EnabledModuleIds = all19 }, s.Profiles));
        await ReconcileAndRefreshAsync();
        var allPagesCount = _islandWindow.VisiblePageIds.Count;
        foreach (var pid in _islandWindow.VisiblePageIds.ToArray())
        {
            _islandWindow.SelectPage(pid);
            await Task.Delay(25);
        }

        // 5. Disable all modules -> verify EmptyExpanded + Settings remains reachable
        _settingsStore.TryApplyChange(s => (s.General with { DeveloperMode = false, EnabledModuleIds = [] }, s.Profiles));
        await ReconcileAndRefreshAsync();
        var emptyState = _islandWindow.PresentationState;

        // Restore defaults
        _settingsStore.ResetToDefaultsPreservingUserContent();
        await ReconcileAndRefreshAsync();

        var report = new
        {
            platform = "windows",
            status = flushed && settingsVisible && allPagesCount == 13 && emptyState == ShellPresentationState.emptyExpanded ? "PASS" : "FAIL",
            startupMs,
            defaultPages,
            all13PagesVerified = allPagesCount,
            noteSavedToDisk = flushed,
            settingsSingletonOpened = settingsVisible,
            zeroModuleEmptyState = emptyState.ToString()
        };

        await File.WriteAllTextAsync(
            Path.Combine(outDir, "smoke-report.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private async Task CaptureSnapshotsAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        if (_islandWindow is null || _settingsWindow is null) return;

        // Keep Island pinned + visible policy neutral during deterministic screenshot capture
        _settingsStore?.TryApplyChange(s => (s.General with { Pinned = true, FullscreenMode = FullscreenPolicy.visible }, s.Profiles));

        // 1. Collapsed resting pill
        _islandWindow.Collapse();
        await Task.Delay(350);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "01-collapsed-resting.png"));

        // 2. Expanded Media (demo)
        _islandWindow.Expand();
        _islandWindow.SelectPage("media");
        await Task.Delay(350);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "02-expanded-media.png"));

        // 3. Expanded Volume
        _islandWindow.SelectPage("volume");
        await Task.Delay(350);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "03-expanded-volume.png"));

        // 4. Expanded System Stats
        _islandWindow.SelectPage("stats");
        await Task.Delay(350);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "04-expanded-stats.png"));

        // 5. Expanded Quick Notes
        _islandWindow.SelectPage("note");
        await Task.Delay(350);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "05-expanded-notes.png"));

        // 6. Expanded AI disconnected
        _islandWindow.SelectPage("assistant");
        await Task.Delay(350);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "06-expanded-ai-disconnected.png"));

        // 7. Full Settings window (Appearance + Island Studio)
        _settingsWindow.OpenOrFocusSection("Appearance");
        await Task.Delay(250);
        RenderVisualToPng(_settingsWindow, Path.Combine(outDir, "07-settings-appearance.png"));

        // 8. Full Settings window (Features toggles)
        _settingsWindow.OpenOrFocusSection("Features");
        await Task.Delay(200);
        RenderVisualToPng(_settingsWindow, Path.Combine(outDir, "08-settings-features.png"));

        // 9. Full Settings window (Module Layout Studio)
        _settingsWindow.OpenOrFocusSection("Module Layout Studio");
        await Task.Delay(200);
        RenderVisualToPng(_settingsWindow, Path.Combine(outDir, "09-settings-layout.png"));

        // 10. Full Settings window (AI Assistant - Off state + Groq dynamic state)
        _settingsWindow.OpenOrFocusSection("AI Assistant");
        await Task.Delay(200);
        RenderVisualToPng(_settingsWindow, Path.Combine(outDir, "10-settings-ai-off.png"));

        if (_assistantConfigStore is not null)
        {
            _assistantConfigStore.Save(_assistantConfigStore.Config with { Provider = AiProviderKind.groq, ModelId = "" });
            _settingsWindow.OpenOrFocusSection("AI Assistant");
            await Task.Delay(200);
            RenderVisualToPng(_settingsWindow, Path.Combine(outDir, "10b-settings-ai-byok.png"));
            _assistantConfigStore.Save(_assistantConfigStore.Config with { Provider = AiProviderKind.ollama, ModelId = "" });
            _settingsWindow.OpenOrFocusSection("AI Assistant");
            await Task.Delay(200);
            RenderVisualToPng(_settingsWindow, Path.Combine(outDir, "10c-settings-ai-local-llama.png"));
            _assistantConfigStore.Save(_assistantConfigStore.Config with { Provider = AiProviderKind.none, ModelId = "" });
        }
        _settingsWindow.Hide();

        // 11. Sample Phase 2 modules (Pomodoro, Habits, File Tray + QR, Clipboard, Tasks)
        var sampleIds = new[] { "media", "volume", "stats", "note", "assistant", "timer", "habits", "filetray", "clipboard", "tasks" };
        _settingsStore?.TryApplyChange(s => (s.General with { EnabledModuleIds = [.. sampleIds] }, s.Profiles));
        await ReconcileAndRefreshAsync();
        _islandWindow.Expand();
        _islandWindow.SelectPage("timer");
        await Task.Delay(300);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "11-expanded-pomodoro.png"));
        _islandWindow.SelectPage("habits");
        await Task.Delay(300);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "12-expanded-habits.png"));
        _islandWindow.SelectPage("clipboard");
        await Task.Delay(300);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "13-expanded-clipboard.png"));

        if (_lifecycle?.GetInstance("filetray") is FileTrayModule ft)
        {
            ft.StartLanShare();
            _islandWindow.SelectPage("filetray");
            await Task.Delay(300);
            RenderVisualToPng(_islandWindow, Path.Combine(outDir, "14-expanded-filetray-qr.png"));
            ft.StopLanShare();
        }

        _islandWindow.SelectPage("tasks");
        await Task.Delay(300);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "15-expanded-tasks.png"));

        // 12. Visual theme preset checks (Emerald Mint idle pill + expanded, Sunset Amber notes, Crimson Rose Settings)
        var emerald = ThemePresetCatalog.Presets.First(p => p.Id == "emerald");
        _settingsStore?.TryApplyChange(s => (ThemePresetCatalog.Apply(emerald, s.General), s.Profiles));
        _islandWindow.Collapse();
        _islandWindow.ApplyGeometryAndTheme(animated: false);
        await Task.Delay(350);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "16-theme-emerald-pill.png"));
        _islandWindow.Expand();
        _islandWindow.SelectPage("media");
        await Task.Delay(400);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "17-theme-emerald-expanded.png"));

        var amber = ThemePresetCatalog.Presets.First(p => p.Id == "amber");
        _settingsStore?.TryApplyChange(s => (ThemePresetCatalog.Apply(amber, s.General), s.Profiles));
        _islandWindow.SelectPage("note");
        _islandWindow.ApplyGeometryAndTheme(animated: false);
        await Task.Delay(400);
        RenderVisualToPng(_islandWindow, Path.Combine(outDir, "18-theme-amber-expanded.png"));

        var rose = ThemePresetCatalog.Presets.First(p => p.Id == "rose");
        _settingsStore?.TryApplyChange(s => (ThemePresetCatalog.Apply(rose, s.General), s.Profiles));
        _settingsWindow.OpenOrFocusSection("Appearance");
        await Task.Delay(300);
        RenderVisualToPng(_settingsWindow, Path.Combine(outDir, "19-theme-rose-settings.png"));
        _settingsWindow.Hide();

        _settingsStore?.ResetToDefaultsPreservingUserContent();
        await ReconcileAndRefreshAsync();
    }

    private static void RenderVisualToPng(Window win, string path)
    {
        win.UpdateLayout();
        var w = Math.Max(1, (int)Math.Ceiling(win.ActualWidth));
        var h = Math.Max(1, (int)Math.Ceiling(win.ActualHeight));
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(win);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static string? GetArgValue(string[] args, string flag)
    {
        for (var i = 1; i + 1 < args.Length; i++)
        {
            if (args[i] == flag) return args[i + 1];
        }
        return null;
    }
}
