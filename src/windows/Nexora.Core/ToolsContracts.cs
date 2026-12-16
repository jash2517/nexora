namespace Nexora.Core;

public sealed record ColorSwatch(string Hex, byte R, byte G, byte B, DateTimeOffset PickedAt);

public sealed class SwatchHistory
{
    private readonly List<ColorSwatch> _items = [];
    public const int MaxCount = 12;

    public IReadOnlyList<ColorSwatch> Items => _items;

    public ColorSwatch AddSample(byte r, byte g, byte b, DateTimeOffset? at = null)
    {
        var hex = $"#{r:X2}{g:X2}{b:X2}";
        var swatch = new ColorSwatch(hex, r, g, b, at ?? DateTimeOffset.UtcNow);
        _items.RemoveAll(s => string.Equals(s.Hex, hex, StringComparison.OrdinalIgnoreCase));
        _items.Insert(0, swatch);
        if (_items.Count > MaxCount) _items.RemoveRange(MaxCount, _items.Count - MaxCount);
        return swatch;
    }
}

public enum PomodoroPhase { focus, shortBreak, longBreak }
public enum PomodoroRunState { ready, running, paused, completed }

public sealed record PomodoroSnapshot(
    PomodoroPhase Phase,
    PomodoroRunState RunState,
    TimeSpan Remaining,
    TimeSpan TotalDuration,
    string? LinkedTaskTitle);

public sealed class PomodoroEngine
{
    private PomodoroPhase _phase = PomodoroPhase.focus;
    private PomodoroRunState _runState = PomodoroRunState.ready;
    private TimeSpan _focusDuration = TimeSpan.FromMinutes(25);
    private TimeSpan _shortBreakDuration = TimeSpan.FromMinutes(5);
    private TimeSpan _longBreakDuration = TimeSpan.FromMinutes(15);
    private TimeSpan _remaining = TimeSpan.FromMinutes(25);
    private DateTimeOffset? _deadlineUtc;
    private bool _completionDelivered;

    public string? LinkedTaskId { get; set; }
    public string? LinkedTaskTitle { get; set; }

    public void ConfigureDurations(int focusMinutes, int shortBreakMinutes, int longBreakMinutes)
    {
        _focusDuration = TimeSpan.FromMinutes(Math.Clamp(focusMinutes, 1, 120));
        _shortBreakDuration = TimeSpan.FromMinutes(Math.Clamp(shortBreakMinutes, 1, 60));
        _longBreakDuration = TimeSpan.FromMinutes(Math.Clamp(longBreakMinutes, 1, 90));
        if (_runState == PomodoroRunState.ready) _remaining = DurationFor(_phase);
    }

    public void SelectPhase(PomodoroPhase phase)
    {
        _phase = phase;
        _runState = PomodoroRunState.ready;
        _deadlineUtc = null;
        _completionDelivered = false;
        _remaining = DurationFor(phase);
    }

    public void StartOrResume(DateTimeOffset nowUtc)
    {
        if (_runState == PomodoroRunState.running) return;
        if (_runState == PomodoroRunState.completed || _remaining <= TimeSpan.Zero)
        {
            _remaining = DurationFor(_phase);
            _completionDelivered = false;
        }
        _deadlineUtc = nowUtc + _remaining;
        _runState = PomodoroRunState.running;
    }

    public void Pause(DateTimeOffset nowUtc)
    {
        if (_runState != PomodoroRunState.running || !_deadlineUtc.HasValue) return;
        _remaining = _deadlineUtc.Value > nowUtc ? _deadlineUtc.Value - nowUtc : TimeSpan.Zero;
        _deadlineUtc = null;
        _runState = _remaining == TimeSpan.Zero ? PomodoroRunState.completed : PomodoroRunState.paused;
    }

    public void Reset()
    {
        _deadlineUtc = null;
        _runState = PomodoroRunState.ready;
        _completionDelivered = false;
        _remaining = DurationFor(_phase);
    }

    public bool Reconcile(DateTimeOffset nowUtc)
    {
        if (_runState != PomodoroRunState.running || !_deadlineUtc.HasValue) return false;
        if (nowUtc >= _deadlineUtc.Value)
        {
            _remaining = TimeSpan.Zero;
            _deadlineUtc = null;
            _runState = PomodoroRunState.completed;
            if (!_completionDelivered)
            {
                _completionDelivered = true;
                return true;
            }
            return false;
        }
        _remaining = _deadlineUtc.Value - nowUtc;
        return false;
    }

    public PomodoroSnapshot GetSnapshot(DateTimeOffset nowUtc)
    {
        if (_runState == PomodoroRunState.running && _deadlineUtc.HasValue)
        {
            var rem = _deadlineUtc.Value > nowUtc ? _deadlineUtc.Value - nowUtc : TimeSpan.Zero;
            return new PomodoroSnapshot(_phase, rem == TimeSpan.Zero ? PomodoroRunState.completed : _runState, rem, DurationFor(_phase), LinkedTaskTitle);
        }
        return new PomodoroSnapshot(_phase, _runState, _remaining, DurationFor(_phase), LinkedTaskTitle);
    }

    private TimeSpan DurationFor(PomodoroPhase phase) => phase switch
    {
        PomodoroPhase.shortBreak => _shortBreakDuration,
        PomodoroPhase.longBreak => _longBreakDuration,
        _ => _focusDuration
    };
}
