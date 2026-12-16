namespace Nexora.Core;

public interface INexoraModule
{
    string Id { get; }
    Task StartAsync(ModuleContext context, CancellationToken ct);
    void OnVisibilityChanged(bool visible);
    Task StopAsync(string reason, CancellationToken ct);
}

public sealed class SharedLeaseManager
{
    private readonly Dictionary<string, HashSet<string>> _owners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Action> _releaseCallbacks = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public void Acquire(string serviceId, string ownerId, Action onAllReleased)
    {
        lock (_gate)
        {
            if (!_owners.TryGetValue(serviceId, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                _owners[serviceId] = set;
            }
            set.Add(ownerId);
            _releaseCallbacks[serviceId] = onAllReleased;
        }
    }

    public void Release(string serviceId, string ownerId)
    {
        Action? callback = null;
        lock (_gate)
        {
            if (!_owners.TryGetValue(serviceId, out var set)) return;
            set.Remove(ownerId);
            if (set.Count == 0)
            {
                _owners.Remove(serviceId);
                _releaseCallbacks.Remove(serviceId, out callback);
            }
        }
        callback?.Invoke();
    }

    public void ReleaseAll(string ownerId)
    {
        List<string> keys;
        lock (_gate) { keys = [.. _owners.Keys]; }
        foreach (var k in keys) Release(k, ownerId);
    }

    public int GetLeaseCount(string serviceId)
    {
        lock (_gate)
        {
            return _owners.TryGetValue(serviceId, out var set) ? set.Count : 0;
        }
    }
}

public sealed class ModuleInstrumentation
{
    public Dictionary<string, int> FactoryInvocations { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> ActiveWorkers { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> ActiveTimers { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> ActiveSubscriptions { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> ActivePageViews { get; } = new(StringComparer.Ordinal);

    public int GetTotalActiveResources(string ownerId) =>
        ActiveWorkers.GetValueOrDefault(ownerId) +
        ActiveTimers.GetValueOrDefault(ownerId) +
        ActiveSubscriptions.GetValueOrDefault(ownerId) +
        ActivePageViews.GetValueOrDefault(ownerId);
}

public sealed class ModuleContext
{
    private readonly Action<string> _onPageRegistered;
    private readonly Action<string> _onPageRemoved;
    private readonly Action<ActivityCandidate> _onActivityRegistered;
    private readonly Action<string> _onActivityRemoved;

    public string OwnerId { get; }
    public int Generation { get; }
    public SharedLeaseManager SharedLeases { get; }
    public ModuleInstrumentation Instrumentation { get; }

    public ModuleContext(
        string ownerId,
        int generation,
        SharedLeaseManager sharedLeases,
        ModuleInstrumentation instrumentation,
        Action<string> onPageRegistered,
        Action<string> onPageRemoved,
        Action<ActivityCandidate> onActivityRegistered,
        Action<string> onActivityRemoved)
    {
        OwnerId = ownerId;
        Generation = generation;
        SharedLeases = sharedLeases;
        Instrumentation = instrumentation;
        _onPageRegistered = onPageRegistered;
        _onPageRemoved = onPageRemoved;
        _onActivityRegistered = onActivityRegistered;
        _onActivityRemoved = onActivityRemoved;
    }

    public void RegisterPage()
    {
        Instrumentation.ActivePageViews[OwnerId] = Instrumentation.ActivePageViews.GetValueOrDefault(OwnerId) + 1;
        _onPageRegistered(OwnerId);
    }

    public void PublishActivity(ActivityCandidate activity) => _onActivityRegistered(activity);

    public void ClearActivities() => _onActivityRemoved(OwnerId);

    public void IncrementWorker() =>
        Instrumentation.ActiveWorkers[OwnerId] = Instrumentation.ActiveWorkers.GetValueOrDefault(OwnerId) + 1;

    public void UnregisterAll()
    {
        Instrumentation.ActivePageViews[OwnerId] = 0;
        Instrumentation.ActiveWorkers[OwnerId] = 0;
        Instrumentation.ActiveTimers[OwnerId] = 0;
        Instrumentation.ActiveSubscriptions[OwnerId] = 0;
        SharedLeases.ReleaseAll(OwnerId);
        _onPageRemoved(OwnerId);
        _onActivityRemoved(OwnerId);
    }
}

public sealed class ModuleLifecycleManager
{
    private readonly Dictionary<string, Func<string, INexoraModule>> _factories = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ModuleRunState> _states = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _generations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, INexoraModule> _instances = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CancellationTokenSource> _tokens = new(StringComparer.Ordinal);
    private readonly HashSet<string> _registeredPages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ActivityCandidate>> _activities = new(StringComparer.Ordinal);
    private readonly object _activityLock = new();
    private readonly SemaphoreSlim _reconcileGate = new(1, 1);

    public event Action? ActivitiesChanged;

    public SharedLeaseManager SharedLeases { get; } = new();
    public ModuleInstrumentation Instrumentation { get; } = new();

    public void RegisterFactory(string id, Func<string, INexoraModule> factory)
    {
        if (!FeatureCatalog.IsApprovedConfigurableId(id))
        {
            throw new InvalidOperationException($"Excluded or unknown module ID cannot be registered: {id}");
        }
        _factories[id] = factory;
        _states.TryAdd(id, ModuleRunState.off);
    }

    public IReadOnlyCollection<string> RegisteredIds => _factories.Keys;
    public ModuleRunState GetState(string id) => _states.GetValueOrDefault(id, ModuleRunState.off);
    public int GetGeneration(string id) => _generations.GetValueOrDefault(id, 0);
    public INexoraModule? GetInstance(string id) => _instances.GetValueOrDefault(id);

    public IReadOnlyList<ActivityCandidate> GetAllActivities()
    {
        lock (_activityLock)
        {
            return _activities.Values.SelectMany(v => v).ToList();
        }
    }

    public async Task ReconcileAsync(IReadOnlyCollection<string> enabledModuleIds, bool developerMode, CancellationToken ct = default)
    {
        await _reconcileGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var desired = enabledModuleIds
                .Where(id => NavigationReducer.IsEffectivelyEnabled(id, enabledModuleIds, developerMode))
                .ToHashSet(StringComparer.Ordinal);

            foreach (var id in _factories.Keys.ToList())
            {
                if (!desired.Contains(id) && GetState(id) != ModuleRunState.off)
                {
                    await StopModuleInternalAsync(id, "disabled", ct).ConfigureAwait(false);
                }
            }

            foreach (var desc in FeatureCatalog.ConfigurableCapabilities)
            {
                if (desired.Contains(desc.Id) && GetState(desc.Id) == ModuleRunState.off)
                {
                    await StartModuleInternalAsync(desc.Id, ct).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _reconcileGate.Release();
        }
    }

    private async Task StartModuleInternalAsync(string id, CancellationToken ct)
    {
        if (!_factories.TryGetValue(id, out var factory)) return;

        var gen = _generations.GetValueOrDefault(id, 0) + 1;
        _generations[id] = gen;
        _states[id] = ModuleRunState.starting;

        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _tokens[id] = cts;

        Instrumentation.FactoryInvocations[id] = Instrumentation.FactoryInvocations.GetValueOrDefault(id) + 1;
        var module = factory(id);
        _instances[id] = module;

        var context = new ModuleContext(
            id,
            gen,
            SharedLeases,
            Instrumentation,
            owner => _registeredPages.Add(owner),
            owner => _registeredPages.Remove(owner),
            act =>
            {
                bool changed;
                lock (_activityLock)
                {
                    if (!_activities.TryGetValue(act.OwnerId, out var list))
                    {
                        list = [];
                        _activities[act.OwnerId] = list;
                    }
                    var existing = list.FirstOrDefault(a => a.Id == act.Id);
                    changed = existing is null || !string.Equals(existing.Label, act.Label, StringComparison.Ordinal);
                    list.RemoveAll(a => a.Id == act.Id);
                    list.Add(act);
                }
                if (changed)
                {
                    ActivitiesChanged?.Invoke();
                }
            },
            owner =>
            {
                bool removed;
                lock (_activityLock)
                {
                    removed = _activities.Remove(owner);
                }
                if (removed)
                {
                    ActivitiesChanged?.Invoke();
                }
            });

        try
        {
            await module.StartAsync(context, cts.Token).ConfigureAwait(false);
            if (_generations[id] == gen && !cts.IsCancellationRequested)
            {
                _states[id] = ModuleRunState.on;
            }
        }
        catch
        {
            context.UnregisterAll();
            _instances.Remove(id);
            _tokens.Remove(id);
            cts.Dispose();
            _states[id] = ModuleRunState.error;
        }
    }

    private async Task StopModuleInternalAsync(string id, string reason, CancellationToken ct)
    {
        if (!_instances.TryGetValue(id, out var module))
        {
            _states[id] = ModuleRunState.off;
            return;
        }

        var gen = _generations.GetValueOrDefault(id, 0) + 1;
        _generations[id] = gen;
        _states[id] = ModuleRunState.stopping;

        if (_tokens.Remove(id, out var cts))
        {
            await cts.CancelAsync().ConfigureAwait(false);
            cts.Dispose();
        }

        using var stopTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stopTimeout.CancelAfter(TimeSpan.FromSeconds(5));

        try
        {
            await module.StopAsync(reason, stopTimeout.Token).ConfigureAwait(false);
            _registeredPages.Remove(id);
            bool activityRemoved;
            lock (_activityLock)
            {
                activityRemoved = _activities.Remove(id);
            }
            SharedLeases.ReleaseAll(id);
            Instrumentation.ActiveWorkers[id] = 0;
            Instrumentation.ActiveTimers[id] = 0;
            Instrumentation.ActiveSubscriptions[id] = 0;
            Instrumentation.ActivePageViews[id] = 0;
            _instances.Remove(id);
            _states[id] = ModuleRunState.off;
            if (activityRemoved)
            {
                ActivitiesChanged?.Invoke();
            }
        }
        catch
        {
            _states[id] = ModuleRunState.error;
        }
    }
}
