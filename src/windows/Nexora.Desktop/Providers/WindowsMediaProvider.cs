using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using Nexora.Core;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Nexora.Desktop.Providers;

public sealed class WindowsMediaProvider : IMediaProvider
{
    private readonly object _sessionLock = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _currentSession;
    private CancellationTokenSource? _artCts;
    private long _artGeneration;
    private long _pushGeneration;
    private bool _disposed;

    public event Action<MediaSessionSnapshot>? SnapshotChanged;

    public async Task<MediaSessionSnapshot> GetCurrentAsync(CancellationToken ct = default)
    {
        try
        {
            await EnsureManagerAsync().ConfigureAwait(false);
            return await ReadSessionAsync(_currentSession, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return new MediaSessionSnapshot(
                CapabilityStatus.unavailable, null, null, null, null,
                MediaPlaybackState.stopped, TimeSpan.Zero, TimeSpan.Zero,
                false, false, false, false, null, ex.GetType().Name);
        }
    }

    public async Task<IReadOnlyList<string>> ListSessionIdsAsync(CancellationToken ct = default)
    {
        await EnsureManagerAsync().ConfigureAwait(false);
        if (_manager is null) return [];
        return _manager.GetSessions().Select(s => s.SourceAppUserModelId).Distinct(StringComparer.Ordinal).ToList();
    }

    public async Task SelectSessionAsync(string sessionId, CancellationToken ct = default)
    {
        await EnsureManagerAsync().ConfigureAwait(false);
        if (_manager is null) return;
        var match = _manager.GetSessions().FirstOrDefault(s => s.SourceAppUserModelId == sessionId);
        if (match is not null)
        {
            BindSession(match);
            var snap = await ReadSessionAsync(match, ct).ConfigureAwait(false);
            SnapshotChanged?.Invoke(snap);
        }
    }

    public async Task PlayPauseAsync(CancellationToken ct = default)
    {
        if (_currentSession is not null)
        {
            await _currentSession.TryTogglePlayPauseAsync().AsTask(ct).ConfigureAwait(false);
        }
    }

    public async Task NextAsync(CancellationToken ct = default)
    {
        if (_currentSession is not null)
        {
            await _currentSession.TrySkipNextAsync().AsTask(ct).ConfigureAwait(false);
        }
    }

    public async Task PreviousAsync(CancellationToken ct = default)
    {
        if (_currentSession is not null)
        {
            await _currentSession.TrySkipPreviousAsync().AsTask(ct).ConfigureAwait(false);
        }
    }

    public async Task SeekAsync(TimeSpan position, CancellationToken ct = default)
    {
        if (_currentSession is not null)
        {
            await _currentSession.TryChangePlaybackPositionAsync(position.Ticks).AsTask(ct).ConfigureAwait(false);
        }
    }

    private async Task EnsureManagerAsync()
    {
        if (_disposed || _manager is not null) return;
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().ConfigureAwait(false);
        _manager.CurrentSessionChanged += OnCurrentSessionChanged;
        _manager.SessionsChanged += OnSessionsChanged;
        BindSession(_manager.GetCurrentSession());
    }

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        if (_disposed) return;
        BindSession(PickPreferredSession(sender, preferSystemCurrent: true));
        _ = PushCurrentAsync();
    }

    private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
    {
        if (_disposed) return;
        var next = PickPreferredSession(sender, preferSystemCurrent: false);
        BindSession(next);
        _ = PushCurrentAsync();
    }

    private GlobalSystemMediaTransportControlsSession? PickPreferredSession(
        GlobalSystemMediaTransportControlsSessionManager manager,
        bool preferSystemCurrent)
    {
        GlobalSystemMediaTransportControlsSession? current;
        lock (_sessionLock) { current = _currentSession; }

        var sessions = manager.GetSessions();
        var sysCurrent = manager.GetCurrentSession();

        if (preferSystemCurrent && sysCurrent is not null)
        {
            return sysCurrent;
        }

        if (current is not null)
        {
            var currentAlive = sessions.Any(s => ReferenceEquals(s, current) ||
                string.Equals(s.SourceAppUserModelId, current.SourceAppUserModelId, StringComparison.Ordinal));
            if (currentAlive)
            {
                var status = current.GetPlaybackInfo().PlaybackStatus;
                if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    return current;
                }
            }
        }

        var playingSession = sessions.FirstOrDefault(s =>
            s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
        return playingSession ?? sysCurrent ?? sessions.FirstOrDefault();
    }

    private void BindSession(GlobalSystemMediaTransportControlsSession? session)
    {
        lock (_sessionLock)
        {
            if (ReferenceEquals(_currentSession, session)) return;
            if (_currentSession is not null)
            {
                _currentSession.MediaPropertiesChanged -= OnSessionMediaPropertiesChanged;
                _currentSession.PlaybackInfoChanged -= OnSessionPlaybackInfoChanged;
                _currentSession.TimelinePropertiesChanged -= OnSessionTimelineChanged;
            }
            _currentSession = session;
            if (_currentSession is not null)
            {
                _currentSession.MediaPropertiesChanged += OnSessionMediaPropertiesChanged;
                _currentSession.PlaybackInfoChanged += OnSessionPlaybackInfoChanged;
                _currentSession.TimelinePropertiesChanged += OnSessionTimelineChanged;
            }
        }
    }

    private void OnSessionMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) =>
        _ = PushCurrentAsync();

    private void OnSessionPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        if (_disposed) return;
        if (_manager is not null)
        {
            BindSession(PickPreferredSession(_manager, preferSystemCurrent: false));
        }
        _ = PushCurrentAsync();
    }

    private void OnSessionTimelineChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args) =>
        _ = PushCurrentAsync();

    private async Task PushCurrentAsync()
    {
        if (_disposed) return;
        var pushGen = Interlocked.Increment(ref _pushGeneration);
        GlobalSystemMediaTransportControlsSession? session;
        lock (_sessionLock)
        {
            session = _currentSession;
        }
        var snap = await ReadSessionAsync(session, CancellationToken.None).ConfigureAwait(false);
        if (!_disposed && pushGen == Interlocked.Read(ref _pushGeneration))
        {
            SnapshotChanged?.Invoke(snap);
        }
    }

    private async Task<MediaSessionSnapshot> ReadSessionAsync(GlobalSystemMediaTransportControlsSession? session, CancellationToken ct)
    {
        if (session is null) return MediaSessionSnapshot.Empty();

        var props = await session.TryGetMediaPropertiesAsync().AsTask(ct).ConfigureAwait(false);
        var info = session.GetPlaybackInfo();
        var timeline = session.GetTimelineProperties();

        var state = info.PlaybackStatus switch
        {
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => MediaPlaybackState.playing,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => MediaPlaybackState.paused,
            _ => MediaPlaybackState.stopped
        };

        byte[]? art = null;
        if (props?.Thumbnail is not null)
        {
            art = await ReadBoundedThumbnailAsync(props.Thumbnail, ct).ConfigureAwait(false);
        }

        var controls = info.Controls;
        return new MediaSessionSnapshot(
            CapabilityStatus.available,
            session.SourceAppUserModelId,
            string.IsNullOrWhiteSpace(props?.Title) ? null : props.Title,
            string.IsNullOrWhiteSpace(props?.Artist) ? null : props.Artist,
            string.IsNullOrWhiteSpace(props?.AlbumTitle) ? null : props.AlbumTitle,
            state,
            timeline.Position,
            timeline.EndTime > timeline.StartTime ? timeline.EndTime - timeline.StartTime : TimeSpan.Zero,
            controls.IsPlayPauseToggleEnabled || controls.IsPlayEnabled || controls.IsPauseEnabled,
            controls.IsNextEnabled,
            controls.IsPreviousEnabled,
            controls.IsPlaybackPositionEnabled,
            art);
    }

    private async Task<byte[]?> ReadBoundedThumbnailAsync(IRandomAccessStreamReference thumbRef, CancellationToken outerCt)
    {
        var prev = Interlocked.Exchange(ref _artCts, CancellationTokenSource.CreateLinkedTokenSource(outerCt));
        prev?.Cancel();
        prev?.Dispose();
        var gen = Interlocked.Increment(ref _artGeneration);
        var ct = _artCts!.Token;

        try
        {
            using var stream = await thumbRef.OpenReadAsync().AsTask(ct).ConfigureAwait(false);
            const ulong maxBytes = 2 * 1024 * 1024;
            if (stream.Size == 0 || stream.Size > maxBytes) return null;

            using var netStream = stream.AsStreamForRead();
            using var ms = new MemoryStream((int)stream.Size);
            await netStream.CopyToAsync(ms, ct).ConfigureAwait(false);
            return gen == Interlocked.Read(ref _artGeneration) ? ms.ToArray() : null;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _artCts?.Cancel();
        _artCts?.Dispose();
        BindSession(null);
        if (_manager is not null)
        {
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
            _manager.SessionsChanged -= OnSessionsChanged;
            _manager = null;
        }
    }
}

public sealed class DemoMediaProvider : IMediaProvider
{
    private MediaSessionSnapshot _current = new(
        CapabilityStatus.available,
        "demo.player",
        "Ambient Horizon (Demo)",
        "Nexora Studio Fixtures",
        "Phase 2 Suite",
        MediaPlaybackState.playing,
        TimeSpan.FromSeconds(84),
        TimeSpan.FromSeconds(222),
        true, true, true, true);

    public event Action<MediaSessionSnapshot>? SnapshotChanged;

    public Task<MediaSessionSnapshot> GetCurrentAsync(CancellationToken ct = default) => Task.FromResult(_current);
    public Task<IReadOnlyList<string>> ListSessionIdsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>(["demo.player"]);
    public Task SelectSessionAsync(string sessionId, CancellationToken ct = default) => Task.CompletedTask;

    public Task PlayPauseAsync(CancellationToken ct = default)
    {
        _current = _current with
        {
            PlaybackState = _current.PlaybackState == MediaPlaybackState.playing
                ? MediaPlaybackState.paused
                : MediaPlaybackState.playing
        };
        SnapshotChanged?.Invoke(_current);
        return Task.CompletedTask;
    }

    public Task NextAsync(CancellationToken ct = default)
    {
        _current = _current with { Title = "Second Demo Track", Position = TimeSpan.Zero };
        SnapshotChanged?.Invoke(_current);
        return Task.CompletedTask;
    }

    public Task PreviousAsync(CancellationToken ct = default)
    {
        _current = _current with { Title = "Ambient Horizon (Demo)", Position = TimeSpan.Zero };
        SnapshotChanged?.Invoke(_current);
        return Task.CompletedTask;
    }

    public Task SeekAsync(TimeSpan position, CancellationToken ct = default)
    {
        _current = _current with { Position = position };
        SnapshotChanged?.Invoke(_current);
        return Task.CompletedTask;
    }

    public void Dispose() { }
}
