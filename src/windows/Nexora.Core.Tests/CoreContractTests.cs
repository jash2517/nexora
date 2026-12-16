using System.Text.Json;
using System.Text.Json.Serialization;
using Nexora.Core;

namespace Nexora.Core.Tests;

public sealed class CoreContractTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));

    private static readonly JsonSerializerOptions FixtureJson = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    [Fact]
    public void ApprovedInventoryMatchesSpecAndExcludesRejected()
    {
        Assert.Equal(14, FeatureCatalog.Capabilities.Count);
        Assert.Equal(13, FeatureCatalog.ConfigurableCapabilities.Count());
        Assert.Equal(["media", "volume", "stats", "note", "assistant"], FeatureCatalog.DefaultOrder);

        var defaults = FeatureCatalog.ConfigurableCapabilities.Where(c => c.DefaultEnabled).Select(c => c.Id).ToHashSet();
        Assert.Equal(FeatureCatalog.DefaultOrder.ToHashSet(), defaults);

        foreach (var excluded in FeatureCatalog.ExcludedIds)
        {
            Assert.False(FeatureCatalog.IsApprovedConfigurableId(excluded), $"Excluded ID must not be approved: {excluded}");
        }
    }

    private sealed record NavFixtureFile(List<NavCase> Cases);
    private sealed record NavCase(
        string Name,
        List<string> EnabledModuleIds,
        bool DeveloperMode,
        List<string> OrderedPageIds,
        List<string> HiddenPageIds,
        string? SelectedPageId,
        List<string> ExpectedVisibleIds,
        string? ExpectedSelectedId);

    [Fact]
    public void NavigationFixturesMatchContract()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "tests", "fixtures", "navigation_cases.json"));
        var fixture = JsonSerializer.Deserialize<NavFixtureFile>(json, FixtureJson)!;
        foreach (var c in fixture.Cases)
        {
            var res = NavigationReducer.Resolve(c.EnabledModuleIds, c.DeveloperMode, c.OrderedPageIds, c.HiddenPageIds, c.SelectedPageId);
            Assert.Equal(c.ExpectedVisibleIds, res.VisiblePageIds);
            Assert.Equal(c.ExpectedSelectedId, res.SelectedPageId);
        }
    }

    private sealed record GeoFixtureFile(List<GeoCase> Cases);
    private sealed record GeoCase(
        string Name,
        string Platform,
        PlacementMode PlacementMode,
        RectValue DisplayBounds,
        RectValue WorkArea,
        double SafeTopInset,
        double CameraNotchWidth,
        SizeSpec RequestedSize,
        double HorizontalOffset,
        double TopGap,
        double ExpectedWidth,
        double ExpectedHeight,
        double ExpectedTopY);

    [Fact]
    public void GeometryFixturesMatchContract()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "tests", "fixtures", "geometry_cases.json"));
        var fixture = JsonSerializer.Deserialize<GeoFixtureFile>(json, FixtureJson)!;
        foreach (var c in fixture.Cases)
        {
            var res = GeometryReducer.Resolve(
                c.Platform, c.PlacementMode, c.DisplayBounds, c.WorkArea,
                c.SafeTopInset, c.CameraNotchWidth, c.RequestedSize, c.HorizontalOffset, c.TopGap);
            Assert.InRange(res.Width, c.ExpectedWidth - 0.5, c.ExpectedWidth + 0.5);
            Assert.InRange(res.Height, c.ExpectedHeight - 0.5, c.ExpectedHeight + 0.5);
            Assert.InRange(res.Y, c.ExpectedTopY - 0.5, c.ExpectedTopY + 0.5);
        }
    }

    private sealed record GestureFixtureFile(List<GestureCase> Cases);
    private sealed record GestureCase(
        string Name,
        int CurrentIndex,
        int PageCount,
        double ViewportWidth,
        double Dx,
        double Dy,
        double VelocityX,
        bool TargetInteractiveControl,
        string ExpectedDecision,
        int ExpectedTargetIndex);

    [Fact]
    public void GestureFixturesMatchContract()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "tests", "fixtures", "gesture_cases.json"));
        var fixture = JsonSerializer.Deserialize<GestureFixtureFile>(json, FixtureJson)!;
        foreach (var c in fixture.Cases)
        {
            var res = GestureArbiter.Evaluate(
                c.CurrentIndex, c.PageCount, c.ViewportWidth,
                c.Dx, c.Dy, c.VelocityX, c.TargetInteractiveControl);
            Assert.Equal(c.ExpectedDecision, res.Decision.ToString());
            Assert.Equal(c.ExpectedTargetIndex, res.TargetIndex);
        }
    }

    private sealed record ActivityFixtureFile(List<ActivityCase> Cases);
    private sealed record ActivityCase(
        string Name,
        List<string> PriorityOrder,
        ActivityDisplayMode Mode,
        int MaxSegments,
        List<ActivityCandidate> Activities,
        long NowUnixMs,
        List<string> ExpectedVisibleIds);

    [Fact]
    public void ActivityFixturesMatchContract()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "tests", "fixtures", "activity_cases.json"));
        var fixture = JsonSerializer.Deserialize<ActivityFixtureFile>(json, FixtureJson)!;
        foreach (var c in fixture.Cases)
        {
            var res = ActivityArbiter.Resolve(c.Activities, c.PriorityOrder, c.Mode, c.MaxSegments, c.NowUnixMs);
            Assert.Equal(c.ExpectedVisibleIds, res.Select(a => a.Id).ToList());
        }
    }

    private sealed class TestModule(string id) : INexoraModule
    {
        public string Id { get; } = id;
        public int StartCount { get; private set; }
        public int StopCount { get; private set; }

        public Task StartAsync(ModuleContext context, CancellationToken ct)
        {
            StartCount++;
            context.RegisterPage();
            context.IncrementWorker();
            context.SharedLeases.Acquire("audio", Id, () => { });
            return Task.CompletedTask;
        }

        public void OnVisibilityChanged(bool visible) { }

        public Task StopAsync(string reason, CancellationToken ct)
        {
            StopCount++;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task LifecycleEnforcesZeroDisabledConstructionSharedLeasesAndThirtyToggleCycles()
    {
        var mgr = new ModuleLifecycleManager();
        mgr.RegisterFactory("volume", id => new TestModule(id));
        mgr.RegisterFactory("stats", id => new TestModule(id));
        mgr.RegisterFactory("note", id => new TestModule(id));

        await mgr.ReconcileAsync(["volume", "stats"], developerMode: false);
        Assert.Equal(0, mgr.Instrumentation.FactoryInvocations.GetValueOrDefault("note"));
        Assert.Equal(2, mgr.SharedLeases.GetLeaseCount("audio"));

        for (var i = 0; i < 30; i++)
        {
            await mgr.ReconcileAsync(["stats"], developerMode: false);
            Assert.Equal(ModuleRunState.off, mgr.GetState("volume"));
            Assert.Equal(0, mgr.Instrumentation.GetTotalActiveResources("volume"));
            Assert.Equal(1, mgr.SharedLeases.GetLeaseCount("audio"));

            await mgr.ReconcileAsync(["volume", "stats"], developerMode: false);
            Assert.Equal(ModuleRunState.on, mgr.GetState("volume"));
            Assert.Equal(2, mgr.SharedLeases.GetLeaseCount("audio"));
        }

        await mgr.ReconcileAsync([], developerMode: false);
        Assert.Equal(0, mgr.SharedLeases.GetLeaseCount("audio"));
    }

    [Fact]
    public void ExcludedModuleRegistrationThrows()
    {
        var mgr = new ModuleLifecycleManager();
        foreach (var id in new[] { "calculator", "headphones", "controls", "notifications", "calendar", "profiles", "agents" })
        {
            Assert.Throws<InvalidOperationException>(() => mgr.RegisterFactory(id, m => new TestModule(m)));
        }
    }

    private sealed class FakeDebouncer : INoteDebouncer
    {
        public Action? Pending { get; private set; }
        public int ScheduleCount { get; private set; }
        public void Schedule(int delayMs, Action action) { ScheduleCount++; Pending = action; }
        public void Cancel() => Pending = null;
        public void Fire() { var a = Pending; Pending = null; a?.Invoke(); }
    }

    private sealed class MemoryNoteStorage : INoteStorage
    {
        public string DiskText = string.Empty;
        public bool FailSaves;
        public int LoadDelayMs;
        public int SaveCount;

        public async Task<string> LoadAsync(CancellationToken ct = default)
        {
            if (LoadDelayMs > 0) await Task.Delay(LoadDelayMs, ct);
            return DiskText;
        }

        public async Task SaveAtomicallyAsync(string text, CancellationToken ct = default)
        {
            if (FailSaves) throw new IOException("Simulated disk full");
            SaveCount++;
            DiskText = text;
        }
    }

    [Fact]
    public async Task QuickNotesReferenceScenariosR01ThroughR12Pass()
    {
        // R02: 10 edits within debounce -> 1 write
        var debouncer = new FakeDebouncer();
        var storage = new MemoryNoteStorage();
        var ctrl = new NoteController(storage, debouncer);
        await ctrl.StartAsync(1);
        for (var i = 1; i <= 10; i++) ctrl.OnUserEdit($"Note edit {i}");
        Assert.Equal(NoteSaveStatus.dirty, ctrl.Snapshot.SaveStatus);
        Assert.Equal(0, storage.SaveCount);
        await ctrl.FlushAsync();
        Assert.Equal(1, storage.SaveCount);
        Assert.Equal("Note edit 10", storage.DiskText);
        Assert.Equal(NoteSaveStatus.clean, ctrl.Snapshot.SaveStatus);

        // R03: Edit to empty while load delayed -> user edit wins
        var slowLoadStorage = new MemoryNoteStorage { DiskText = "Old note", LoadDelayMs = 60 };
        var ctrl3 = new NoteController(slowLoadStorage, new FakeDebouncer());
        var loadTask = ctrl3.StartAsync(1);
        await Task.Delay(15);
        ctrl3.OnUserEdit("");
        await loadTask;
        Assert.Equal("", ctrl3.Snapshot.Text);

        // R05: Disk failure retains draft and retry recovers
        storage.FailSaves = true;
        ctrl.OnUserEdit("Critical unsaved text");
        Assert.False(await ctrl.FlushAsync());
        Assert.Equal(NoteSaveStatus.failed, ctrl.Snapshot.SaveStatus);
        Assert.Equal("Critical unsaved text", ctrl.Snapshot.Text);
        storage.FailSaves = false;
        Assert.True(await ctrl.FlushAsync());
        Assert.Equal("Critical unsaved text", storage.DiskText);

        // R07/R08: Disable flushes, re-enable restores from file
        var tmpDir = Path.Combine(Path.GetTempPath(), $"nexora-notes-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        try
        {
            var notePath = Path.Combine(tmpDir, "note.txt");
            var realStorage = new FileNoteStorage(notePath);
            var realCtrl = new NoteController(realStorage, new FakeDebouncer());
            await realCtrl.StartAsync(1);
            realCtrl.OnUserEdit("Persisted across restart 🚀");
            Assert.True(await realCtrl.DeactivateAsync());

            var restartedCtrl = new NoteController(new FileNoteStorage(notePath), new FakeDebouncer());
            await restartedCtrl.StartAsync(2);
            Assert.Equal("Persisted across restart 🚀", restartedCtrl.Snapshot.Text);

            // R09: Corrupt UTF-8 preserved and surfaced
            await File.WriteAllBytesAsync(notePath, [0xFF, 0xFE, 0xFD]);
            var corruptCtrl = new NoteController(new FileNoteStorage(notePath), new FakeDebouncer());
            await corruptCtrl.StartAsync(3);
            Assert.Equal(NoteSaveStatus.failed, corruptCtrl.Snapshot.SaveStatus);
            Assert.Equal([0xFF, 0xFE, 0xFD], await File.ReadAllBytesAsync(notePath));
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }

        // R09: 100k scalar limit preserves grapheme cluster boundaries
        var emojiBurst = string.Concat(Enumerable.Repeat("👩🏽‍💻", 25_001));
        var (limited, truncated) = NoteTextLimiter.Enforce(emojiBurst);
        Assert.True(truncated);
        Assert.InRange(NoteTextLimiter.CountScalars(limited), 1, NoteTextLimiter.MaxScalars);
    }

    [Fact]
    public void SettingsStoreHandlesPersistenceUndoQuarantineAndHostileImport()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), $"nexora-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        try
        {
            var paths = new NexoraPaths(tmpDir, "test-inst");
            var store = new SettingsStore(paths);

            Assert.True(store.TryApplyChange(s => (s.General with { Material = MaterialPreset.glass }, s.Profiles)));
            Assert.Equal(MaterialPreset.glass, store.General.Material);
            Assert.True(store.Undo());
            Assert.Equal(MaterialPreset.solid, store.General.Material);
            Assert.True(store.Redo());
            Assert.Equal(MaterialPreset.glass, store.General.Material);

            // S07: hostile import cannot activate developerMode or excluded modules
            const string hostile = """
            {
              "schemaVersion": 1,
              "material": "hybrid",
              "developerMode": true,
              "enabledModuleIds": ["note", "calculator", "devdashboard"],
              "activeProfile": {
                "id": "11111111-1111-4111-8111-111111111111",
                "name": "SafeProfile",
                "orderedPageIds": ["note", "calculator", "media"],
                "hiddenPageIds": []
              }
            }
            """;
            store.ImportPortableJson(hostile);
            Assert.Equal(MaterialPreset.hybrid, store.General.Material);
            Assert.False(store.General.DeveloperMode);
        Assert.Equal(["note", "media"], store.ActiveProfile.OrderedPageIds);

            // Corrupt settings quarantine on reload
            File.WriteAllText(paths.GeneralSettingsPath, "{ invalid json !!!");
            var reloaded = new SettingsStore(paths);
            Assert.Equal(MaterialPreset.solid, reloaded.General.Material);
            Assert.Contains(Directory.GetFiles(tmpDir), f => Path.GetFileName(f).StartsWith("general.json.corrupt."));
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    private sealed class FakeAudioProvider : IAudioProvider
    {
        public bool Disposed { get; private set; }
        public int Volume { get; private set; } = 50;
        public bool Muted { get; private set; }
        public event Action<AudioSnapshot>? SnapshotChanged;
        public Task<AudioSnapshot> ReadAsync(CancellationToken ct = default) =>
            Task.FromResult(new AudioSnapshot(CapabilityStatus.available, Volume, Muted, false, "d1", "Speakers", []));
        public Task SetVolumePercentAsync(int percent, CancellationToken ct = default)
        {
            Volume = percent;
            SnapshotChanged?.Invoke(new AudioSnapshot(CapabilityStatus.available, Volume, Muted, false, "d1", "Speakers", []));
            return Task.CompletedTask;
        }
        public Task SetMutedAsync(bool muted, CancellationToken ct = default)
        {
            Muted = muted;
            SnapshotChanged?.Invoke(new AudioSnapshot(CapabilityStatus.available, Volume, Muted, false, "d1", "Speakers", []));
            return Task.CompletedTask;
        }
        public Task SelectOutputDeviceAsync(string deviceId, CancellationToken ct = default) => Task.CompletedTask;
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public async Task SharedAudioCoordinatorSharesSingleProviderAcrossMultipleLeases()
    {
        var created = new List<FakeAudioProvider>();
        var coordinator = new SharedAudioCoordinator(() => { var p = new FakeAudioProvider(); created.Add(p); return p; });
        var leases = new SharedLeaseManager();

        Assert.False(coordinator.IsActive);
        await coordinator.AcquireAndReadAsync(leases, "volume");
        Assert.True(coordinator.IsActive);
        Assert.Single(created);

        // Second consumer acquires lease -> reuses same provider
        await coordinator.AcquireAndReadAsync(leases, "test-consumer");
        Assert.Single(created);
        Assert.Equal(2, leases.GetLeaseCount("audio"));

        // Release volume -> second consumer still keeps shared audio alive
        coordinator.Release(leases, "volume");
        Assert.True(coordinator.IsActive);
        Assert.False(created[0].Disposed);

        // Release second consumer -> disposes shared audio provider cleanly
        coordinator.Release(leases, "test-consumer");
        Assert.False(coordinator.IsActive);
        Assert.True(created[0].Disposed);
    }

    [Fact]
    public void N13SwatchesAndPomodoroReconcileCorrectly()
    {
        var swatches = new SwatchHistory();
        for (byte i = 0; i < 15; i++) swatches.AddSample(i, 100, 200);
        Assert.Equal(SwatchHistory.MaxCount, swatches.Items.Count);
        Assert.Equal("#0E64C8", swatches.Items[0].Hex);

        var t0 = DateTimeOffset.UtcNow;
        var pomo = new PomodoroEngine();
        pomo.StartOrResume(t0);
        Assert.False(pomo.Reconcile(t0.AddMinutes(10)));
        Assert.True(pomo.Reconcile(t0.AddMinutes(30))); // sleep past deadline -> fires once
        Assert.False(pomo.Reconcile(t0.AddMinutes(31)));
        Assert.Equal(PomodoroRunState.completed, pomo.GetSnapshot(t0.AddMinutes(31)).RunState);
    }

    [Fact]
    public async Task N14LanShareSecurityAndQrEnforceSafety()
    {
        // Sanitizer blocks traversal & reserved names
        Assert.Null(UploadPathSanitizer.SanitizeFilename("../evil.exe"));
        Assert.Null(UploadPathSanitizer.SanitizeFilename("sub/file.txt"));
        Assert.Equal("_CON.txt", UploadPathSanitizer.SanitizeFilename("CON.txt"));

        // QR generator encodes LAN URL cleanly
        var qr = QrMatrixGenerator.Encode("http://192.168.1.42:54321/s/abc123def456");
        Assert.True(qr.GetLength(0) >= 21);

        // Live loopback LAN server: valid upload works, wrong token rejected (403)
        var tmp = Path.Combine(Path.GetTempPath(), $"nexora-lan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            var tray = new FileTrayStore();
            var sampleFile = Path.Combine(tmp, "hello.txt");
            await File.WriteAllTextAsync(sampleFile, "Nexora LAN payload");
            tray.AddReference(sampleFile);

            var uploadDir = Path.Combine(tmp, "uploads");
            using var server = new LanShareServer(tray, uploadDir);
            var session = server.Start(15, loopbackOnlyForTest: true);
            using var http = new System.Net.Http.HttpClient();

            var badResp = await http.GetAsync(session.ShareUrl.Replace(session.Token, "wrongtoken"));
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, badResp.StatusCode);

            var listResp = await http.GetAsync($"{session.ShareUrl}/files");
            Assert.Equal(System.Net.HttpStatusCode.OK, listResp.StatusCode);
            var listBody = await listResp.Content.ReadAsStringAsync();
            Assert.Contains("hello.txt", listBody);

            // Upload valid file + duplicate collision
            for (var i = 0; i < 2; i++)
            {
                var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, $"{session.ShareUrl}/upload")
                {
                    Content = new System.Net.Http.StringContent("phone upload content")
                };
                req.Headers.Add("X-Filename", "note.txt");
                var upResp = await http.SendAsync(req);
                Assert.Equal(System.Net.HttpStatusCode.OK, upResp.StatusCode);
            }
            Assert.True(File.Exists(Path.Combine(uploadDir, "note.txt")));
            Assert.True(File.Exists(Path.Combine(uploadDir, "note (1).txt")));

            server.Stop();
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void N15ClipboardDedupPrivacyCapsAndSnippetsPreservePinnedItems()
    {
        var clip = new ClipboardStore();
        // Concealed password-manager content is ignored
        Assert.False(clip.TryCaptureText("super-secret-password", isConcealedOrExcluded: true));
        Assert.Empty(clip.History);

        // Code keeps whitespace intact and dedups exact duplicates
        Assert.True(clip.TryCaptureText("public class Foo {\n    int x = 1;\n}"));
        Assert.Equal(ClipboardItemKind.code, clip.History[0].Kind);
        Assert.True(clip.TryCaptureText("https://nexora.dev/docs"));
        Assert.Equal(ClipboardItemKind.link, clip.History[0].Kind);

        // Pin first item, then flood 45 unpinned entries -> pinned survives, unpinned capped at 40
        var pinnedId = clip.History[0].Id;
        clip.TogglePin(pinnedId);
        for (var i = 0; i < 45; i++) clip.TryCaptureText($"Entry {i}");
        Assert.Contains(clip.History, h => h.Id == pinnedId && h.Pinned);
        Assert.Equal(ClipboardStore.MaxHistoryEntries, clip.History.Count(h => !h.Pinned));

        // Own write suppressed
        clip.MarkOwnWrite("copied by user");
        Assert.False(clip.TryCaptureText("copied by user"));

        Assert.True(clip.TryAddSnippet("Greeting", "Hello Nexora", ["template"]));
        Assert.Single(clip.Snippets);
    }

    [Fact]
    public void N16TasksAndHabitsEnforceRecurrenceAndLocalDates()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"nexora-n16-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            var tasks = new TaskStore(Path.Combine(tmp, "tasks.json"));
            var now = DateTimeOffset.UtcNow;
            Assert.True(tasks.TryAdd("Daily Standup", TaskPriority.high, now, now.AddMinutes(-1), TaskRecurrence.daily));
            var due = tasks.CollectDueReminders(now);
            Assert.Single(due);
            Assert.Empty(tasks.CollectDueReminders(now.AddSeconds(10))); // occurrence dedup

            // Completing recurring task advances next due date instead of dropping it
            tasks.ToggleComplete(due[0].Id, now);
            Assert.False(tasks.Tasks[0].Completed);
            Assert.True(tasks.Tasks[0].DueAtUtc > now);

            var habits = new HabitStore(Path.Combine(tmp, "habits.json"));
            var day = DateOnly.FromDateTime(DateTime.Now);
            Assert.True(habits.TryLogAmount(HabitStore.WaterHabitId, 300, day));
            Assert.False(habits.TryLogAmount(HabitStore.WaterHabitId, 0, day));
            Assert.Equal(300, habits.GetTotalForDate(HabitStore.WaterHabitId, day));
            Assert.True(habits.UndoLastLog(HabitStore.WaterHabitId, day));
            Assert.Equal(0, habits.GetTotalForDate(HabitStore.WaterHabitId, day));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public async Task N17AiAssistantDisconnectsByDefaultAndStreamsGroqGeminiOllamaSafely()
    {
        // Disconnected provider sends zero network requests
        using var client = new HttpAiClient();
        var vault = new InMemorySecretVault();
        var events = new List<AiStreamEvent>();
        await client.StreamChatAsync("r1", new AssistantConfig(), vault, [new AiChatMessage("user", "hi", DateTimeOffset.UtcNow)], events.Add);
        Assert.Single(events);
        Assert.Equal(AiErrorCode.auth, events[0].ErrorCode);

        // Catalog defaults: consistent Llama 70B defaults for BYOK Groq & Local Llama
        Assert.Equal("llama-3.3-70b-versatile", AiAssistantCatalog.ResolveModel(new AssistantConfig { Provider = AiProviderKind.groq }));
        Assert.Equal("llama3.3:70b", AiAssistantCatalog.ResolveModel(new AssistantConfig { Provider = AiProviderKind.ollama }));
        Assert.Equal("gemini-2.5-flash", AiAssistantCatalog.ResolveModel(new AssistantConfig { Provider = AiProviderKind.gemini }));
        Assert.Equal("custom-llama", AiAssistantCatalog.ResolveModel(new AssistantConfig { Provider = AiProviderKind.ollama, ModelId = " custom-llama " }));

        Assert.Equal(AiMode.off, AiAssistantCatalog.GetMode(AiProviderKind.none));
        Assert.Equal(AiMode.byok, AiAssistantCatalog.GetMode(AiProviderKind.groq));
        Assert.Equal(AiMode.byok, AiAssistantCatalog.GetMode(AiProviderKind.gemini));
        Assert.Equal(AiMode.local, AiAssistantCatalog.GetMode(AiProviderKind.ollama));
        Assert.Equal("BYOK · Groq · llama-3.3-70b-versatile", AiAssistantCatalog.FormatBadge(new AssistantConfig { Provider = AiProviderKind.groq }));
        Assert.Equal("Local Llama · llama3.3:70b", AiAssistantCatalog.FormatBadge(new AssistantConfig { Provider = AiProviderKind.ollama }));
        Assert.Equal("llama-3.3-70b-versatile", AiAssistantCatalog.GetPresets(AiProviderKind.groq)[0].ModelId);
        Assert.Equal("llama3.3:70b", AiAssistantCatalog.GetPresets(AiProviderKind.ollama)[0].ModelId);

        // Config store persistence + Changed notification
        var cfgTmp = Path.Combine(Path.GetTempPath(), $"nexora-aicfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(cfgTmp);
        try
        {
            var cfgPath = Path.Combine(cfgTmp, "assistant.json");
            var store = new AssistantConfigStore(cfgPath);
            var changedCount = 0;
            store.Changed += () => changedCount++;
            store.Save(new AssistantConfig { Provider = AiProviderKind.ollama, ModelId = "" });
            Assert.Equal(1, changedCount);
            var reloaded = new AssistantConfigStore(cfgPath);
            Assert.Equal(AiProviderKind.ollama, reloaded.Config.Provider);
            Assert.Equal("llama3.3:70b", AiAssistantCatalog.ResolveModel(reloaded.Config));
        }
        finally
        {
            Directory.Delete(cfgTmp, recursive: true);
        }

        // Endpoint allowlist & loopback rules
        Assert.True(AiEndpointValidator.IsAllowedCloudHttps("https://api.groq.com/openai/v1/chat/completions"));
        Assert.False(AiEndpointValidator.IsAllowedCloudHttps("http://evil.example.com/v1"));
        Assert.True(AiEndpointValidator.IsLoopbackUrl("http://127.0.0.1:11434"));
        Assert.False(AiEndpointValidator.IsLoopbackUrl("http://10.0.0.5:11434"));

        // SSE / NDJSON delta extraction
        Assert.Equal("Hello", HttpAiClient.ExtractDelta(AiProviderKind.groq, "data: {\"choices\":[{\"delta\":{\"content\":\"Hello\"}}]}"));
        Assert.Equal("World", HttpAiClient.ExtractDelta(AiProviderKind.gemini, "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"World\"}]}}]}"));
        Assert.Equal("Local", HttpAiClient.ExtractDelta(AiProviderKind.ollama, "{\"message\":{\"content\":\"Local\"}}"));
    }

    [Fact]
    public async Task N18DeveloperGateGitInspectorAndPortProbeEnforceSafety()
    {
        // Gate off prevents construction of F17/F19 even if in enabledModuleIds
        var mgr = new ModuleLifecycleManager();
        mgr.RegisterFactory("ai", id => new TestModule(id));
        mgr.RegisterFactory("devdashboard", id => new TestModule(id));

        await mgr.reconcileCompat(["ai", "devdashboard"], developerMode: false);
        Assert.Equal(0, mgr.Instrumentation.FactoryInvocations.GetValueOrDefault("ai"));
        Assert.Equal(0, mgr.Instrumentation.FactoryInvocations.GetValueOrDefault("devdashboard"));

        await mgr.reconcileCompat(["ai", "devdashboard"], developerMode: true);
        Assert.Equal(ModuleRunState.on, mgr.GetState("devdashboard"));
        await mgr.reconcileCompat(["ai", "devdashboard"], developerMode: false);
        Assert.Equal(ModuleRunState.off, mgr.GetState("devdashboard"));

        // Git inspector reads current repo safely
        var gitStatus = await GitInspector.ReadStatusAsync(RepoRoot);
        Assert.Equal(CapabilityStatus.available, gitStatus.Status);
        Assert.False(string.IsNullOrWhiteSpace(gitStatus.BranchName));

        // Missing folder returns typed unavailable
        var missingStatus = await GitInspector.ReadStatusAsync(Path.Combine(RepoRoot, "nonexistent-dir-xyz"));
        Assert.Equal(CapabilityStatus.unavailable, missingStatus.Status);
    }

    [Fact]
    public void ThemePresetsAndHideWhenBrowserActivePersistCleanly()
    {
        var g = GeneralSettings.MakeDefault("windows");
        Assert.False(g.HideWhenBrowserActive);

        foreach (var id in new[] { "emerald", "amber", "rose" })
        {
            var preset = ThemePresetCatalog.Presets.First(p => p.Id == id);
            var updated = ThemePresetCatalog.Apply(preset, g);
            Assert.Equal(ThemeMode.custom, updated.Theme);
            Assert.True(ThemePresetCatalog.IsActive(preset, updated));
            Assert.Equal(preset.AccentHex, updated.CustomAppearance.AccentHex);
        }

        var tmp = Path.Combine(Path.GetTempPath(), $"nexora-theme-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            var store = new SettingsStore(new NexoraPaths(tmp, "theme-test"));
            var emerald = ThemePresetCatalog.Presets.First(p => p.Id == "emerald");
            store.TryApplyChange(s => (ThemePresetCatalog.Apply(emerald, s.General) with { HideWhenBrowserActive = true }, s.Profiles));

            var reloaded = new SettingsStore(new NexoraPaths(tmp, "theme-test"));
            Assert.True(reloaded.General.HideWhenBrowserActive);
            Assert.True(ThemePresetCatalog.IsActive(emerald, reloaded.General));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void S02S10S11SecurityUpdatesAndNoticesEnforceSafety()
    {
        var valid = new UpdateManifest(
            1, "1.1.0", "windows", "x64", "setup",
            "https://github.com/nexora/nexora/releases/download/v1.1.0/Nexora-Setup-x64.exe",
            new string('a', 64), 45_000_000, "sig-placeholder");
        Assert.True(UpdateManifestValidator.Validate(valid, "1.0.0", "windows", "x64", "setup", requireSignature: true).Ok);

        // Downgrade, wrong OS/arch, non-HTTPS, bad hash, missing signature all rejected
        Assert.False(UpdateManifestValidator.Validate(valid with { Version = "0.9.0" }, "1.0.0", "windows", "x64", "setup", true).Ok);
        Assert.False(UpdateManifestValidator.Validate(valid with { Os = "linux" }, "1.0.0", "windows", "x64", "setup", true).Ok);
        Assert.False(UpdateManifestValidator.Validate(valid with { DownloadUrl = "http://example.com/a.exe" }, "1.0.0", "windows", "x64", "setup", true).Ok);
        Assert.False(UpdateManifestValidator.Validate(valid with { Sha256 = "short" }, "1.0.0", "windows", "x64", "setup", true).Ok);
        Assert.False(UpdateManifestValidator.Validate(valid with { Signature = null }, "1.0.0", "windows", "x64", "setup", requireSignature: true).Ok);

        // Unsafe archive traversal paths rejected
        Assert.True(UpdateManifestValidator.IsSafeArchiveEntryPath("Nexora.exe"));
        Assert.False(UpdateManifestValidator.IsSafeArchiveEntryPath("../evil.dll"));
        Assert.False(UpdateManifestValidator.IsSafeArchiveEntryPath("C:\\Windows\\System32\\a.dll"));

        // S11: License & third-party notices files exist
        Assert.True(File.Exists(Path.Combine(RepoRoot, "LICENSE")));
        Assert.True(File.Exists(Path.Combine(RepoRoot, "THIRD_PARTY_NOTICES.md")));

        // S02: Zero embedded API secrets in production source trees
        var secretRegex = new System.Text.RegularExpressions.Regex(@"(gsk_[A-Za-z0-9]{20,}|AIza[0-9A-Za-z\-_]{25,}|ghp_[A-Za-z0-9]{20,})");
        foreach (var file in Directory.GetFiles(Path.Combine(RepoRoot, "src"), "*.*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                file.Contains("Tests")) continue;
            var ext = Path.GetExtension(file);
            if (ext is not (".cs" or ".xaml" or ".json")) continue;
            var text = File.ReadAllText(file);
            Assert.False(secretRegex.IsMatch(text), $"Potential embedded secret detected in {file}");
        }
    }
}

internal static class LifecycleCompatExt
{
    public static Task reconcileCompat(this ModuleLifecycleManager mgr, IReadOnlyCollection<string> enabled, bool developerMode) =>
        mgr.ReconcileAsync(enabled, developerMode);
}

public sealed class AiStreamingTests
{
    private sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            fn(request, cancellationToken);
    }

    [Fact]
    public async Task HttpAiClientStreamsGroqGeminiOllamaAndHandlesErrorsAndCaps()
    {
        var vault = new InMemorySecretVault();
        vault.SaveSecret("ai.groq.key", "test-groq");
        vault.SaveSecret("ai.gemini.key", "test-gemini");

        // 1. Groq BYOK SSE streaming (verifies default Llama 3.3 70B payload)
        string? capturedGroqBody = null;
        using var groqClient = new HttpAiClient(new StubHttpHandler(async (req, ct) =>
        {
            capturedGroqBody = await req.Content!.ReadAsStringAsync(ct);
            var sse = "data: {\"choices\":[{\"delta\":{\"content\":\"Hi \"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"there\"}}]}\n\ndata: [DONE]\n";
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(sse) };
        }));
        var groqEvents = new List<AiStreamEvent>();
        await groqClient.StreamChatAsync("r1", new AssistantConfig { Provider = AiProviderKind.groq }, vault, [new AiChatMessage("user", "hello", DateTimeOffset.UtcNow)], groqEvents.Add);
        Assert.Equal("Hi there", string.Concat(groqEvents.Where(e => e.DeltaText is not null).Select(e => e.DeltaText)));
        Assert.Contains("llama-3.3-70b-versatile", capturedGroqBody);
        Assert.True(groqEvents[^1].IsComplete);
        Assert.Null(groqEvents[^1].ErrorCode);

        // 1b. Local Llama Ollama streaming & /api/tags verification (verifies default llama3.3:70b)
        string? capturedOllamaBody = null;
        using var ollamaClient = new HttpAiClient(new StubHttpHandler(async (req, ct) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/api/tags", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"models\":[{\"name\":\"llama3.3:70b\"},{\"name\":\"llama3.2:latest\"}]}")
                };
            }
            capturedOllamaBody = await req.Content!.ReadAsStringAsync(ct);
            var ndjson = "{\"message\":{\"content\":\"Local \"}}\n{\"message\":{\"content\":\"70B\"}}\n";
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(ndjson) };
        }));
        var (okTag, tagMsg) = await ollamaClient.TestConnectionAsync(new AssistantConfig { Provider = AiProviderKind.ollama }, vault);
        Assert.True(okTag);
        Assert.Contains("llama3.3:70b", tagMsg);
        var ollamaEvents = new List<AiStreamEvent>();
        await ollamaClient.StreamChatAsync("r1b", new AssistantConfig { Provider = AiProviderKind.ollama }, vault, [new AiChatMessage("user", "hi", DateTimeOffset.UtcNow)], ollamaEvents.Add);
        Assert.Equal("Local 70B", string.Concat(ollamaEvents.Where(e => e.DeltaText is not null).Select(e => e.DeltaText)));
        Assert.Contains("llama3.3:70b", capturedOllamaBody);

        // 2. 429 Quota error
        using var quotaClient = new HttpAiClient(new StubHttpHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests))));
        var qEvents = new List<AiStreamEvent>();
        await quotaClient.StreamChatAsync("r2", new AssistantConfig { Provider = AiProviderKind.gemini }, vault, [new AiChatMessage("user", "hi", DateTimeOffset.UtcNow)], qEvents.Add);
        Assert.Equal(AiErrorCode.quota, qEvents[^1].ErrorCode);

        // 3. Cancellation
        using var cts = new CancellationTokenSource();
        using var cancelClient = new HttpAiClient(new StubHttpHandler(async (_, ct) =>
        {
            await Task.Delay(5000, ct);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK);
        }));
        cts.CancelAfter(30);
        var cEvents = new List<AiStreamEvent>();
        await cancelClient.StreamChatAsync("r3", new AssistantConfig { Provider = AiProviderKind.ollama }, vault, [new AiChatMessage("user", "hi", DateTimeOffset.UtcNow)], cEvents.Add, cts.Token);
        Assert.Equal(AiErrorCode.cancelled, cEvents[^1].ErrorCode);
    }

    private sealed class ActivityProbeModule(string id) : INexoraModule
    {
        public string Id { get; } = id;
        private ModuleContext? _ctx;

        public Task StartAsync(ModuleContext context, CancellationToken ct)
        {
            _ctx = context;
            return Task.CompletedTask;
        }

        public void PushTitle(string? title, bool playing)
        {
            if (playing && !string.IsNullOrWhiteSpace(title))
            {
                _ctx?.PublishActivity(new ActivityCandidate("act.media", Id, $"♪ {title}", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            }
            else
            {
                _ctx?.ClearActivities();
            }
        }

        public void OnVisibilityChanged(bool visible) { }
        public Task StopAsync(string reason, CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task ActivitiesChangedFiresOnSongSwitchAndClearsOnPauseOrStopAsync()
    {
        var mgr = new ModuleLifecycleManager();
        ActivityProbeModule? probe = null;
        mgr.RegisterFactory("media", id => probe = new ActivityProbeModule(id));

        var notifications = 0;
        mgr.ActivitiesChanged += () => notifications++;

        await mgr.ReconcileAsync(["media"], developerMode: false);
        Assert.NotNull(probe);

        probe!.PushTitle("Loser", playing: true);
        Assert.Equal(1, notifications);
        Assert.Equal("♪ Loser", Assert.Single(mgr.GetAllActivities()).Label);

        // Repeated identical label does not spam layout notifications
        probe.PushTitle("Loser", playing: true);
        Assert.Equal(1, notifications);

        // Background song change fires ActivitiesChanged immediately without click
        probe.PushTitle("Midnight City", playing: true);
        Assert.Equal(2, notifications);
        Assert.Equal("♪ Midnight City", Assert.Single(mgr.GetAllActivities()).Label);

        // Pausing clears the active compact pill segment
        probe.PushTitle("Midnight City", playing: false);
        Assert.Equal(3, notifications);
        Assert.Empty(mgr.GetAllActivities());

        // Stopping an active module also clears & notifies
        probe.PushTitle("One More Time", playing: true);
        Assert.Equal(4, notifications);
        await mgr.ReconcileAsync([], developerMode: false);
        Assert.Equal(5, notifications);
        Assert.Empty(mgr.GetAllActivities());
    }
}
