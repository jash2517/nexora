using System.Windows.Threading;
using Nexora.Core;

namespace Nexora.Desktop.Modules;

public sealed class MediaModule(IMediaProvider provider) : INexoraModule
{
    public string Id => "media";
    public IMediaProvider Provider => provider;
    public event Action<MediaSessionSnapshot>? SnapshotChanged;

    private ModuleContext? _ctx;
    private int _gen;

    public async Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        context.Instrumentation.ActiveSubscriptions[Id] = 1;
        provider.SnapshotChanged += OnProviderSnapshot;
        var initial = await provider.GetCurrentAsync(ct).ConfigureAwait(false);
        OnProviderSnapshot(initial);
    }

    public void OnVisibilityChanged(bool visible) { }

    private void OnProviderSnapshot(MediaSessionSnapshot snap)
    {
        if (_ctx is null || _ctx.Generation != _gen) return;
        SnapshotChanged?.Invoke(snap);
        if (snap.PlaybackState == MediaPlaybackState.playing && !string.IsNullOrWhiteSpace(snap.Title))
        {
            _ctx.PublishActivity(new ActivityCandidate(
                "act.media",
                Id,
                $"♪ {snap.Title}",
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        }
        else
        {
            _ctx.ClearActivities();
        }
    }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        _gen++;
        provider.SnapshotChanged -= OnProviderSnapshot;
        provider.Dispose();
        _ctx?.UnregisterAll();
        return Task.CompletedTask;
    }
}

public sealed class VolumeModule(SharedAudioCoordinator coordinator) : INexoraModule
{
    public string Id => "volume";
    public SharedAudioCoordinator Coordinator => coordinator;
    public event Action<AudioSnapshot>? SnapshotChanged;

    private ModuleContext? _ctx;
    private int _gen;

    public async Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        context.Instrumentation.ActiveSubscriptions[Id] = 1;
        coordinator.SnapshotChanged += OnAudioSnapshot;
        var initial = await coordinator.AcquireAndReadAsync(context.SharedLeases, Id, ct).ConfigureAwait(false);
        OnAudioSnapshot(initial);
    }

    public void OnVisibilityChanged(bool visible) { }

    private void OnAudioSnapshot(AudioSnapshot snap)
    {
        if (_ctx is null || _ctx.Generation != _gen) return;
        SnapshotChanged?.Invoke(snap);
    }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        _gen++;
        coordinator.SnapshotChanged -= OnAudioSnapshot;
        coordinator.Release(_ctx!.SharedLeases, Id);
        _ctx.UnregisterAll();
        return Task.CompletedTask;
    }
}

public sealed class StatsModule(ISystemStatsProvider provider, Dispatcher dispatcher) : INexoraModule
{
    public string Id => "stats";
    public event Action<SystemStatsSnapshot>? SnapshotChanged;

    private ModuleContext? _ctx;
    private DispatcherTimer? _timer;
    private int _gen;
    private bool _visible;

    public async Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _gen = context.Generation;
        context.RegisterPage();
        await SampleOnceAsync(ct).ConfigureAwait(false);

        dispatcher.Invoke(() =>
        {
            if (_ctx?.Generation != _gen) return;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _timer.Tick += async (_, _) =>
            {
                if (_visible) await SampleOnceAsync(CancellationToken.None).ConfigureAwait(false);
            };
            context.Instrumentation.ActiveTimers[Id] = 1;
            _timer.Start();
        });
    }

    public void OnVisibilityChanged(bool visible)
    {
        _visible = visible;
        if (visible)
        {
            _ = SampleOnceAsync(CancellationToken.None);
        }
    }

    private async Task SampleOnceAsync(CancellationToken ct)
    {
        if (_ctx is null || _ctx.Generation != _gen) return;
        var snap = await provider.SampleAsync(ct).ConfigureAwait(false);
        if (_ctx.Generation == _gen) SnapshotChanged?.Invoke(snap);
    }

    public Task StopAsync(string reason, CancellationToken ct)
    {
        _gen++;
        _visible = false;
        dispatcher.Invoke(() =>
        {
            _timer?.Stop();
            _timer = null;
        });
        provider.Dispose();
        _ctx?.UnregisterAll();
        return Task.CompletedTask;
    }
}
