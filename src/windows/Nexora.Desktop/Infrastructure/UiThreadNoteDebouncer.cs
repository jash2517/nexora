using System.Windows.Threading;
using Nexora.Core;

namespace Nexora.Desktop.Infrastructure;

public sealed class UiThreadNoteDebouncer(Dispatcher dispatcher) : INoteDebouncer, IDisposable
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
                if (!cts.IsCancellationRequested)
                {
                    await dispatcher.InvokeAsync(action);
                }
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
