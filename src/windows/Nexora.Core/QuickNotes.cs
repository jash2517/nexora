using System.Globalization;
using System.Text;

namespace Nexora.Core;

public enum NoteSaveStatus { loading, clean, dirty, saving, failed }

public sealed record NoteSnapshot(
    string Text,
    int EditRevision,
    int PersistedRevision,
    int LoadGeneration,
    NoteSaveStatus SaveStatus,
    DateTimeOffset? ModifiedAt,
    string? ErrorMessage,
    bool WasTruncated);

public static class NoteTextLimiter
{
    public const int MaxScalars = 100_000;
    public const int MaxRawBytes = 400 * 1024 + 3;

    public static (string Text, bool Truncated) Enforce(string input)
    {
        if (CountScalars(input) <= MaxScalars) return (input, false);

        var sb = new StringBuilder();
        var enumerator = StringInfo.GetTextElementEnumerator(input);
        var scalarTotal = 0;
        while (enumerator.MoveNext())
        {
            var element = enumerator.GetTextElement();
            var elementScalars = CountScalars(element);
            if (scalarTotal + elementScalars > MaxScalars) break;
            sb.Append(element);
            scalarTotal += elementScalars;
        }
        return (sb.ToString(), true);
    }

    public static int CountScalars(string text)
    {
        var count = 0;
        foreach (var _ in text.EnumerateRunes()) count++;
        return count;
    }
}

public interface INoteStorage
{
    Task<string> LoadAsync(CancellationToken ct = default);
    Task SaveAtomicallyAsync(string text, CancellationToken ct = default);
}

public sealed class FileNoteStorage(string filePath) : INoteStorage
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public async Task<string> LoadAsync(CancellationToken ct = default)
    {
        if (!File.Exists(filePath)) return string.Empty;

        var info = new FileInfo(filePath);
        if (info.Length > NoteTextLimiter.MaxRawBytes * 2L)
        {
            throw new InvalidDataException("Note file exceeds safety size cap.");
        }

        var raw = await File.ReadAllBytesAsync(filePath, ct).ConfigureAwait(false);
        if (raw.Length > NoteTextLimiter.MaxRawBytes)
        {
            raw = raw[..NoteTextLimiter.MaxRawBytes];
        }

        // Handle optional UTF-8 BOM
        if (raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF)
        {
            raw = raw[3..];
        }

        var decoded = StrictUtf8.GetString(raw);
        return NoteTextLimiter.Enforce(decoded).Text;
    }

    public Task SaveAtomicallyAsync(string text, CancellationToken ct = default)
    {
        var bytes = new UTF8Encoding(false).GetBytes(text);
        return AtomicFileStore.WriteBytesAtomicallyAsync(filePath, bytes, ct);
    }
}

public interface INoteDebouncer
{
    void Schedule(int delayMs, Action action);
    void Cancel();
}

public sealed class TimerNoteDebouncer : INoteDebouncer, IDisposable
{
    private CancellationTokenSource? _cts;

    public void Schedule(int delayMs, Action action)
    {
        Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMs, cts.Token).ConfigureAwait(false);
                if (!cts.IsCancellationRequested) action();
            }
            catch (OperationCanceledException) { }
        });
    }

    public void Cancel()
    {
        var prev = Interlocked.Exchange(ref _cts, null);
        if (prev is not null)
        {
            prev.Cancel();
            prev.Dispose();
        }
    }

    public void Dispose() => Cancel();
}

public sealed class NoteController
{
    private readonly INoteStorage _storage;
    private readonly INoteDebouncer _debouncer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly object _stateLock = new();

    private int _ownerGeneration;
    private string _text = string.Empty;
    private int _editRevision;
    private int _persistedRevision;
    private NoteSaveStatus _saveStatus = NoteSaveStatus.clean;
    private DateTimeOffset? _modifiedAt;
    private string? _errorMessage;
    private bool _wasTruncated;
    private string? _clearBackup;

    public event Action<NoteSnapshot>? Changed;

    public NoteController(INoteStorage storage, INoteDebouncer? debouncer = null)
    {
        _storage = storage;
        _debouncer = debouncer ?? new TimerNoteDebouncer();
    }

    public NoteSnapshot Snapshot
    {
        get
        {
            lock (_stateLock)
            {
                return new NoteSnapshot(
                    _text, _editRevision, _persistedRevision, _ownerGeneration,
                    _saveStatus, _modifiedAt, _errorMessage, _wasTruncated);
            }
        }
    }

    public bool CanUndoClear
    {
        get { lock (_stateLock) return _clearBackup is not null; }
    }

    public async Task StartAsync(int generation, CancellationToken ct = default)
    {
        int revAtStart;
        lock (_stateLock)
        {
            _ownerGeneration = generation;
            revAtStart = _editRevision;
            _saveStatus = NoteSaveStatus.loading;
        }
        Notify();

        try
        {
            var loaded = await _storage.LoadAsync(ct).ConfigureAwait(false);
            var scheduleAfter = false;
            lock (_stateLock)
            {
                if (_ownerGeneration != generation) return;
                if (_editRevision == revAtStart)
                {
                    _text = loaded;
                    _persistedRevision = _editRevision;
                    _saveStatus = NoteSaveStatus.clean;
                    _errorMessage = null;
                }
                else
                {
                    // R03: user edit before load completion wins
                    _saveStatus = NoteSaveStatus.dirty;
                    scheduleAfter = true;
                }
            }
            if (scheduleAfter) ScheduleSave();
        }
        catch
        {
            lock (_stateLock)
            {
                if (_ownerGeneration != generation) return;
                _saveStatus = NoteSaveStatus.failed;
                _errorMessage = "Could not read saved note. Original file preserved.";
            }
        }
        Notify();
    }

    public void OnUserEdit(string newText)
    {
        var (limited, truncated) = NoteTextLimiter.Enforce(newText);
        lock (_stateLock)
        {
            _text = limited;
            _wasTruncated = truncated;
            _editRevision++;
            _clearBackup = null;
            _modifiedAt = DateTimeOffset.UtcNow;
            _saveStatus = NoteSaveStatus.dirty;
            _errorMessage = truncated ? "Note reached 100,000 character scalar limit." : null;
        }
        Notify();
        ScheduleSave();
    }

    public void ClearWithUndo()
    {
        lock (_stateLock)
        {
            if (string.IsNullOrEmpty(_text)) return;
            _clearBackup = _text;
            _text = string.Empty;
            _editRevision++;
            _modifiedAt = DateTimeOffset.UtcNow;
            _saveStatus = NoteSaveStatus.dirty;
            _errorMessage = null;
        }
        Notify();
        ScheduleSave();
    }

    public void UndoClear()
    {
        string? backup;
        lock (_stateLock)
        {
            backup = _clearBackup;
            _clearBackup = null;
        }
        if (backup is not null) OnUserEdit(backup);
    }

    private void ScheduleSave()
    {
        _debouncer.Schedule(500, () => _ = FlushAsync());
    }

    public async Task<bool> FlushAsync(CancellationToken ct = default)
    {
        _debouncer.Cancel();
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            int targetRev;
            string payload;
            int gen;
            lock (_stateLock)
            {
                if (_editRevision == _persistedRevision && _saveStatus == NoteSaveStatus.clean)
                {
                    return true;
                }
                targetRev = _editRevision;
                payload = _text;
                gen = _ownerGeneration;
                _saveStatus = NoteSaveStatus.saving;
            }
            Notify();

            try
            {
                await _storage.SaveAtomicallyAsync(payload, ct).ConfigureAwait(false);
                var needsAnother = false;
                lock (_stateLock)
                {
                    if (_ownerGeneration != gen) return true;
                    if (targetRev > _persistedRevision) _persistedRevision = targetRev;
                    if (_editRevision == _persistedRevision)
                    {
                        _saveStatus = NoteSaveStatus.clean;
                        _errorMessage = null;
                    }
                    else
                    {
                        // R04: newer revision arrived during slow write
                        _saveStatus = NoteSaveStatus.dirty;
                        needsAnother = true;
                    }
                }
                Notify();
                if (needsAnother) ScheduleSave();
                return true;
            }
            catch
            {
                lock (_stateLock)
                {
                    if (_ownerGeneration != gen) return false;
                    _saveStatus = NoteSaveStatus.failed;
                    _errorMessage = "Save failed. Draft kept safely in memory — click Retry.";
                }
                Notify();
                return false;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<bool> DeactivateAsync(CancellationToken ct = default)
    {
        _debouncer.Cancel();
        var ok = await FlushAsync(ct).ConfigureAwait(false);
        lock (_stateLock) { _ownerGeneration++; }
        return ok;
    }

    private void Notify() => Changed?.Invoke(Snapshot);
}
