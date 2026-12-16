using Nexora.Core;

namespace Nexora.Desktop.Modules;

public sealed class QuickNotesModule(NoteController controller) : INexoraModule
{
    public string Id => "note";

    public async Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        context.RegisterPage();
        await controller.StartAsync(context.Generation, ct).ConfigureAwait(false);
    }

    public void OnVisibilityChanged(bool visible)
    {
        if (!visible)
        {
            _ = controller.FlushAsync();
        }
    }

    public async Task StopAsync(string reason, CancellationToken ct)
    {
        await controller.DeactivateAsync(ct).ConfigureAwait(false);
    }
}

public sealed class Phase1ShellModule(string id) : INexoraModule
{
    public string Id { get; } = id;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        context.RegisterPage();
        return Task.CompletedTask;
    }

    public void OnVisibilityChanged(bool visible) { }

    public Task StopAsync(string reason, CancellationToken ct) => Task.CompletedTask;
}
