using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Nexora.Core;

public enum TaskPriority { low, medium, high }
public enum TaskRecurrence { none, daily, weekly, weekdays }

public sealed record TaskItem(
    string Id,
    string Title,
    string? Description,
    TaskPriority Priority,
    bool Completed,
    DateTimeOffset? DueAtUtc,
    DateTimeOffset? ReminderAtUtc,
    TaskRecurrence Recurrence,
    DateTimeOffset UpdatedAtUtc);

public sealed record TasksDocument(int SchemaVersion, List<TaskItem> Tasks);

public sealed class TaskStore
{
    public const int MaxTasks = 5000;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    private readonly string _filePath;
    private readonly List<TaskItem> _tasks = [];
    private readonly HashSet<string> _deliveredOccurrences = new(StringComparer.Ordinal);

    public TaskStore(string filePath)
    {
        _filePath = filePath;
        Load();
    }

    public IReadOnlyList<TaskItem> Tasks => _tasks;

    public void Load()
    {
        if (!File.Exists(_filePath)) return;
        try
        {
            var doc = JsonSerializer.Deserialize<TasksDocument>(File.ReadAllText(_filePath, Encoding.UTF8), JsonOpts);
            if (doc?.Tasks is not null)
            {
                _tasks.Clear();
                _tasks.AddRange(doc.Tasks.Take(MaxTasks));
            }
        }
        catch { AtomicFileStore.QuarantineCorruptFile(_filePath); }
    }

    public bool TryAdd(string title, TaskPriority priority = TaskPriority.medium, DateTimeOffset? dueUtc = null, DateTimeOffset? reminderUtc = null, TaskRecurrence recurrence = TaskRecurrence.none)
    {
        if (string.IsNullOrWhiteSpace(title) || _tasks.Count >= MaxTasks) return false;
        _tasks.Insert(0, new TaskItem(
            Guid.NewGuid().ToString("N")[..10],
            title.Trim(),
            null,
            priority,
            false,
            dueUtc,
            reminderUtc,
            recurrence,
            DateTimeOffset.UtcNow));
        Save();
        return true;
    }

    public void ToggleComplete(string id, DateTimeOffset? nowUtc = null)
    {
        var idx = _tasks.FindIndex(t => t.Id == id);
        if (idx < 0) return;
        var cur = _tasks[idx];
        var nextDone = !cur.Completed;
        var ts = nowUtc ?? DateTimeOffset.UtcNow;

        if (nextDone && cur.Recurrence != TaskRecurrence.none && cur.DueAtUtc.HasValue)
        {
            var nextDue = AdvanceRecurrence(cur.DueAtUtc.Value, cur.Recurrence);
            var nextRem = cur.ReminderAtUtc.HasValue ? AdvanceRecurrence(cur.ReminderAtUtc.Value, cur.Recurrence) : (DateTimeOffset?)null;
            _tasks[idx] = cur with { Completed = false, DueAtUtc = nextDue, ReminderAtUtc = nextRem, UpdatedAtUtc = ts };
        }
        else
        {
            _tasks[idx] = cur with { Completed = nextDone, UpdatedAtUtc = ts };
        }
        Save();
    }

    public void SnoozeReminder(string id, TimeSpan delay, DateTimeOffset? nowUtc = null)
    {
        var idx = _tasks.FindIndex(t => t.Id == id);
        if (idx < 0) return;
        var ts = (nowUtc ?? DateTimeOffset.UtcNow).Add(delay);
        _tasks[idx] = _tasks[idx] with { ReminderAtUtc = ts, UpdatedAtUtc = DateTimeOffset.UtcNow };
        Save();
    }

    public void Delete(string id)
    {
        if (_tasks.RemoveAll(t => t.Id == id) > 0) Save();
    }

    public IReadOnlyList<TaskItem> CollectDueReminders(DateTimeOffset nowUtc)
    {
        var due = new List<TaskItem>();
        foreach (var t in _tasks)
        {
            if (t.Completed || !t.ReminderAtUtc.HasValue || t.ReminderAtUtc.Value > nowUtc) continue;
            var occKey = $"{t.Id}:{t.ReminderAtUtc.Value.ToUnixTimeSeconds()}";
            if (_deliveredOccurrences.Add(occKey)) due.Add(t);
        }
        return due;
    }

    private static DateTimeOffset AdvanceRecurrence(DateTimeOffset dt, TaskRecurrence rec) => rec switch
    {
        TaskRecurrence.daily => dt.AddDays(1),
        TaskRecurrence.weekly => dt.AddDays(7),
        TaskRecurrence.weekdays => dt.DayOfWeek switch
        {
            DayOfWeek.Friday => dt.AddDays(3),
            DayOfWeek.Saturday => dt.AddDays(2),
            _ => dt.AddDays(1)
        },
        _ => dt
    };

    private void Save()
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new TasksDocument(1, _tasks), JsonOpts));
        AtomicFileStore.WriteBytesAtomically(_filePath, bytes);
    }
}

public enum HydrationUnit { ml, liters, flOz }

public sealed record HabitDefinition(string Id, string Name, int DailyTarget, string UnitLabel);
public sealed record HabitLogEntry(string Id, string HabitId, int Amount, string LocalDate, DateTimeOffset LoggedAtUtc);
public sealed record HabitsDocument(int SchemaVersion, int WaterTargetMl, HydrationUnit Unit, List<HabitDefinition> Habits, List<HabitLogEntry> Logs);

public sealed class HabitStore
{
    public const string WaterHabitId = "water";
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    private readonly string _filePath;
    private HabitsDocument _doc = new(1, 2000, HydrationUnit.ml, [], []);

    public HabitStore(string filePath)
    {
        _filePath = filePath;
        Load();
    }

    public int WaterTargetMl => _doc.WaterTargetMl;
    public HydrationUnit Unit => _doc.Unit;
    public IReadOnlyList<HabitDefinition> Habits => _doc.Habits;
    public IReadOnlyList<HabitLogEntry> Logs => _doc.Logs;

    public void Load()
    {
        if (!File.Exists(_filePath)) return;
        try
        {
            var loaded = JsonSerializer.Deserialize<HabitsDocument>(File.ReadAllText(_filePath, Encoding.UTF8), JsonOpts);
            if (loaded is not null) _doc = loaded;
        }
        catch { AtomicFileStore.QuarantineCorruptFile(_filePath); }
    }

    public void SetWaterGoal(int targetMl, HydrationUnit unit)
    {
        _doc = _doc with { WaterTargetMl = Math.Clamp(targetMl, 250, 10000), Unit = unit };
        Save();
    }

    public bool TryLogAmount(string habitId, int amount, DateOnly localDate)
    {
        if (amount <= 0 || amount > 5000) return false;
        var key = localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _doc.Logs.Insert(0, new HabitLogEntry(Guid.NewGuid().ToString("N")[..10], habitId, amount, key, DateTimeOffset.UtcNow));
        // Bound history to 365 days
        var cutoff = localDate.AddDays(-365).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _doc.Logs.RemoveAll(l => string.CompareOrdinal(l.LocalDate, cutoff) < 0);
        Save();
        return true;
    }

    public bool UndoLastLog(string habitId, DateOnly localDate)
    {
        var key = localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var idx = _doc.Logs.FindIndex(l => l.HabitId == habitId && l.LocalDate == key);
        if (idx < 0) return false;
        _doc.Logs.RemoveAt(idx);
        Save();
        return true;
    }

    public int GetTotalForDate(string habitId, DateOnly localDate)
    {
        var key = localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return _doc.Logs.Where(l => l.HabitId == habitId && l.LocalDate == key).Sum(l => l.Amount);
    }

    public void AddCustomHabit(string name, int target = 1)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        _doc.Habits.Add(new HabitDefinition(Guid.NewGuid().ToString("N")[..8], name.Trim(), Math.Clamp(target, 1, 50), "done"));
        Save();
    }

    private void Save()
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(_doc, JsonOpts));
        AtomicFileStore.WriteBytesAtomically(_filePath, bytes);
    }
}

