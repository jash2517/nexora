using System.IO;
using System.Windows;
using Nexora.Core;
using Nexora.Desktop.Modules;
using Nexora.Desktop.Providers;
using Nexora.Desktop.Settings;
using Nexora.Desktop.Shell;

namespace Nexora.Windows.Tests;

public sealed class WindowsShellTests
{
    [Fact]
    public void WindowsDpapiVaultRoundTripAndDeleteWorks()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"nexora-vault-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            var vault = new WindowsDpapiVault(tmp);
            Assert.False(vault.HasSecret("ai.groq.key"));

            vault.SaveSecret("ai.groq.key", "gsk_test_secret_123");
            Assert.True(vault.HasSecret("ai.groq.key"));
            Assert.Equal("gsk_test_secret_123", vault.ReadSecret("ai.groq.key"));

            // Stored file on disk must NOT contain plaintext secret
            var diskBytes = File.ReadAllBytes(Directory.GetFiles(tmp, "*.dpapi").Single());
            var asAscii = System.Text.Encoding.UTF8.GetString(diskBytes);
            Assert.DoesNotContain("gsk_test_secret_123", asAscii);

            vault.DeleteSecret("ai.groq.key");
            Assert.False(vault.HasSecret("ai.groq.key"));
            Assert.Null(vault.ReadSecret("ai.groq.key"));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void IslandWindowSettingsAndAll13ModulesWorkOnStaThread()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (System.Windows.Application.Current is null)
                {
                    var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary
                    {
                        Source = new Uri("pack://application:,,,/Nexora;component/Themes/NexoraDesignSystem.xaml", UriKind.Absolute)
                    });
                }

                var tmp = Path.Combine(Path.GetTempPath(), $"nexora-wpf-{Guid.NewGuid():N}");
                Directory.CreateDirectory(tmp);
                try
                {
                    var paths = new NexoraPaths(tmp, "wpf-test");
                    var store = new SettingsStore(paths);
                    var lifecycle = new ModuleLifecycleManager();
                    var noteCtrl = new NoteController(new FileNoteStorage(paths.NoteTextPath));
                    var audioCoord = new SharedAudioCoordinator(() => new DemoAudioProvider());
                    var aiConfig = new AssistantConfigStore(Path.Combine(tmp, "assistant.json"));
                    var vault = new WindowsDpapiVault(Path.Combine(tmp, "vault"));
                    var devConfig = new DeveloperConfigStore(Path.Combine(tmp, "developer.json"));

                    foreach (var desc in FeatureCatalog.ConfigurableCapabilities)
                    {
                        switch (desc.Id)
                        {
                            case "media": lifecycle.RegisterFactory(desc.Id, _ => new MediaModule(new DemoMediaProvider())); break;
                            case "volume": lifecycle.RegisterFactory(desc.Id, _ => new VolumeModule(audioCoord)); break;
                            case "stats": lifecycle.RegisterFactory(desc.Id, _ => new StatsModule(new DemoStatsProvider(), System.Windows.Threading.Dispatcher.CurrentDispatcher)); break;
                            case "note": lifecycle.RegisterFactory(desc.Id, _ => new QuickNotesModule(noteCtrl)); break;
                            case "colorpicker": lifecycle.RegisterFactory(desc.Id, _ => new ColorPickerModule()); break;
                            case "timer": lifecycle.RegisterFactory(desc.Id, _ => new PomodoroModule(System.Windows.Threading.Dispatcher.CurrentDispatcher)); break;
                            case "filetray": lifecycle.RegisterFactory(desc.Id, _ => new FileTrayModule(Path.Combine(tmp, "uploads"))); break;
                            case "clipboard": lifecycle.RegisterFactory(desc.Id, _ => new ClipboardModule()); break;
                            case "tasks": lifecycle.RegisterFactory(desc.Id, _ => new TasksModule(Path.Combine(tmp, "tasks.json"), System.Windows.Threading.Dispatcher.CurrentDispatcher)); break;
                            case "habits": lifecycle.RegisterFactory(desc.Id, _ => new HabitsModule(Path.Combine(tmp, "habits.json"))); break;
                            case "assistant": lifecycle.RegisterFactory(desc.Id, _ => new AssistantModule(aiConfig, vault)); break;
                            case "ai": lifecycle.RegisterFactory(desc.Id, _ => new AiUsageModule()); break;
                            case "devdashboard": lifecycle.RegisterFactory(desc.Id, _ => new DevDashboardModule(devConfig)); break;
                            default: lifecycle.RegisterFactory(desc.Id, id => new Phase1ShellModule(id)); break;
                        }
                    }

                    // 1. Default 5 modules
                    lifecycle.ReconcileAsync(store.General.EnabledModuleIds, store.General.DeveloperMode).GetAwaiter().GetResult();
                    var settings = new SettingsWindow(store, lifecycle, aiConfig, vault, () => { }, () => { }, () => { });
                    var island = new IslandWindow(store, lifecycle, noteCtrl, demoMode: true, s => settings.OpenOrFocusSection(s));

                    island.ResolvePagesAndRender(animated: false);
                    Assert.Equal(["media", "volume", "stats", "note", "assistant"], island.VisiblePageIds);

                    // 2. Enable ALL 13 modules + DeveloperMode and navigate every page
                    var all13 = FeatureCatalog.ConfigurableCapabilities.Select(c => c.Id).ToList();
                    store.TryApplyChange(s => (s.General with { DeveloperMode = true, EnabledModuleIds = all13 }, s.Profiles));
                    lifecycle.ReconcileAsync(all13, developerMode: true).GetAwaiter().GetResult();
                    island.ResolvePagesAndRender(animated: false);
                    Assert.Equal(13, island.VisiblePageIds.Count);

                    island.Expand();
                    foreach (var pid in island.VisiblePageIds)
                    {
                        island.SelectPage(pid);
                        Assert.Equal(pid, island.SelectedPageId);
                    }

                    // 3. Test AI Settings dynamic states + repeated live AssistantModuleView rebuilds
                    island.SelectPage("assistant");
                    settings.OpenOrFocusSection("AI Assistant");
                    Assert.True(settings.IsVisible);
                    aiConfig.Save(aiConfig.Config with { Provider = AiProviderKind.groq, ModelId = "" });
                    Assert.Equal("llama-3.3-70b-versatile", AiAssistantCatalog.ResolveModel(aiConfig.Config));
                    island.ApplyGeometryAndTheme(animated: false);
                    settings.OpenOrFocusSection("AI Assistant");
                    aiConfig.Save(aiConfig.Config with { Provider = AiProviderKind.gemini, ModelId = "" });
                    island.ApplyGeometryAndTheme(animated: false);
                    settings.OpenOrFocusSection("AI Assistant");
                    aiConfig.Save(aiConfig.Config with { Provider = AiProviderKind.ollama, ModelId = "" });
                    Assert.Equal("llama3.3:70b", AiAssistantCatalog.ResolveModel(aiConfig.Config));
                    island.ApplyGeometryAndTheme(animated: false);
                    settings.OpenOrFocusSection("AI Assistant");
                    aiConfig.Save(aiConfig.Config with { Provider = AiProviderKind.none, ModelId = "" });
                    island.ApplyGeometryAndTheme(animated: false);
                    settings.Close();

                    // 3b. Test Emerald Mint, Sunset Amber, Crimson Rose themes & HideWhenBrowserActive across Island + Settings
                    foreach (var themeId in new[] { "emerald", "amber", "rose", "obsidian" })
                    {
                        var preset = ThemePresetCatalog.Presets.First(p => p.Id == themeId);
                        store.TryApplyChange(s => (ThemePresetCatalog.Apply(preset, s.General) with { HideWhenBrowserActive = themeId == "emerald" }, s.Profiles));
                        island.ApplyGeometryAndTheme(animated: false);
                        settings.OpenOrFocusSection("Appearance");
                        settings.OpenOrFocusSection("Island");
                    }
                    settings.Close();

                    // 4. Disable all modules -> EmptyExpanded + zero active module resources
                    store.TryApplyChange(s => (s.General with { DeveloperMode = false, EnabledModuleIds = [] }, s.Profiles));
                    lifecycle.ReconcileAsync([], false).GetAwaiter().GetResult();
                    island.ResolvePagesAndRender(animated: false);
                    Assert.Empty(island.VisiblePageIds);
                    Assert.Equal(ShellPresentationState.emptyExpanded, island.PresentationState);
                    foreach (var desc in FeatureCatalog.ConfigurableCapabilities)
                    {
                        Assert.Equal(0, lifecycle.Instrumentation.GetTotalActiveResources(desc.Id));
                    }

                    island.Close();
                }
                finally
                {
                    Directory.Delete(tmp, recursive: true);
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            throw new Exception("STA WPF shell test failed", failure);
        }
    }
}
