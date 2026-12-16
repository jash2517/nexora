namespace Nexora.Core;

public enum MediaPlaybackState { stopped, playing, paused }

public sealed record MediaSessionSnapshot(
    CapabilityStatus Status,
    string? SourceAppId,
    string? Title,
    string? Artist,
    string? Album,
    MediaPlaybackState PlaybackState,
    TimeSpan Position,
    TimeSpan Duration,
    bool CanPlayPause,
    bool CanNext,
    bool CanPrevious,
    bool CanSeek,
    byte[]? ArtworkBytes = null,
    string? ReasonCode = null)
{
    public static MediaSessionSnapshot Empty(string? reason = null) => new(
        CapabilityStatus.available, null, null, null, null,
        MediaPlaybackState.stopped, TimeSpan.Zero, TimeSpan.Zero,
        false, false, false, false, null, reason);
}

public interface IMediaProvider : IDisposable
{
    event Action<MediaSessionSnapshot>? SnapshotChanged;
    Task<MediaSessionSnapshot> GetCurrentAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> ListSessionIdsAsync(CancellationToken ct = default);
    Task SelectSessionAsync(string sessionId, CancellationToken ct = default);
    Task PlayPauseAsync(CancellationToken ct = default);
    Task NextAsync(CancellationToken ct = default);
    Task PreviousAsync(CancellationToken ct = default);
    Task SeekAsync(TimeSpan position, CancellationToken ct = default);
}

public sealed record AudioDeviceInfo(string Id, string Name, bool IsDefault, bool IsFixedVolume);

public sealed record AudioSnapshot(
    CapabilityStatus Status,
    int VolumePercent,
    bool IsMuted,
    bool IsFixedVolume,
    string? ActiveDeviceId,
    string? ActiveDeviceName,
    IReadOnlyList<AudioDeviceInfo> Devices,
    string? ReasonCode = null)
{
    public static AudioSnapshot Unavailable(string reason) => new(
        CapabilityStatus.unavailable, 0, false, true, null, null, [], reason);
}

public interface IAudioProvider : IDisposable
{
    event Action<AudioSnapshot>? SnapshotChanged;
    Task<AudioSnapshot> ReadAsync(CancellationToken ct = default);
    Task SetVolumePercentAsync(int percent, CancellationToken ct = default);
    Task SetMutedAsync(bool muted, CancellationToken ct = default);
    Task SelectOutputDeviceAsync(string deviceId, CancellationToken ct = default);
}

/// <summary>
/// Lease-coordinated shared audio service used by both F03 (Volume) and F05 (Quick Controls).
/// Ensures a single native audio subscription is active only while at least one enabled consumer holds a lease.
/// </summary>
public sealed class SharedAudioCoordinator
{
    private readonly Func<IAudioProvider> _providerFactory;
    private readonly object _gate = new();
    private IAudioProvider? _activeProvider;
    private AudioSnapshot _latest = AudioSnapshot.Unavailable("notStarted");

    public event Action<AudioSnapshot>? SnapshotChanged;

    public SharedAudioCoordinator(Func<IAudioProvider> providerFactory)
    {
        _providerFactory = providerFactory;
    }

    public bool IsActive { get { lock (_gate) return _activeProvider is not null; } }
    public AudioSnapshot Latest { get { lock (_gate) return _latest; } }

    public async Task<AudioSnapshot> AcquireAndReadAsync(SharedLeaseManager leases, string ownerId, CancellationToken ct = default)
    {
        IAudioProvider provider;
        lock (_gate)
        {
            if (_activeProvider is null)
            {
                _activeProvider = _providerFactory();
                _activeProvider.SnapshotChanged += OnProviderSnapshot;
            }
            provider = _activeProvider;
            leases.Acquire("audio", ownerId, ReleaseProvider);
        }
        var snap = await provider.ReadAsync(ct).ConfigureAwait(false);
        OnProviderSnapshot(snap);
        return snap;
    }

    public void Release(SharedLeaseManager leases, string ownerId) =>
        leases.Release("audio", ownerId);

    public Task SetVolumeAsync(int percent, CancellationToken ct = default)
    {
        IAudioProvider? p;
        lock (_gate) p = _activeProvider;
        return p is null ? Task.CompletedTask : p.SetVolumePercentAsync(Math.Clamp(percent, 0, 100), ct);
    }

    public Task SetMutedAsync(bool muted, CancellationToken ct = default)
    {
        IAudioProvider? p;
        lock (_gate) p = _activeProvider;
        return p is null ? Task.CompletedTask : p.SetMutedAsync(muted, ct);
    }

    public Task SelectDeviceAsync(string deviceId, CancellationToken ct = default)
    {
        IAudioProvider? p;
        lock (_gate) p = _activeProvider;
        return p is null ? Task.CompletedTask : p.SelectOutputDeviceAsync(deviceId, ct);
    }

    private void OnProviderSnapshot(AudioSnapshot snap)
    {
        lock (_gate) _latest = snap;
        SnapshotChanged?.Invoke(snap);
    }

    private void ReleaseProvider()
    {
        IAudioProvider? toDispose;
        lock (_gate)
        {
            toDispose = _activeProvider;
            _activeProvider = null;
            _latest = AudioSnapshot.Unavailable("stopped");
        }
        if (toDispose is not null)
        {
            toDispose.SnapshotChanged -= OnProviderSnapshot;
            toDispose.Dispose();
        }
    }
}

public sealed record SystemStatsSnapshot(
    CapabilityStatus Status,
    double? CpuPercent,
    double? MemoryUsedGb,
    double? MemoryTotalGb,
    int? BatteryPercent,
    bool? IsCharging,
    bool BatteryPresent,
    double? NetDownKbps,
    double? NetUpKbps,
    double? TemperatureCelsius,
    DateTimeOffset ObservedAt,
    string? ReasonCode = null);

public interface ISystemStatsProvider : IDisposable
{
    Task<SystemStatsSnapshot> SampleAsync(CancellationToken ct = default);
}
