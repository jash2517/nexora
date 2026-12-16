using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Nexora.Core;

public sealed record DeveloperProject(string Id, string RootPath, string DisplayName, List<int> LocalPorts);

public sealed record DeveloperConfig
{
    public int SchemaVersion { get; init; } = 1;
    public List<DeveloperProject> Projects { get; init; } = [];
    public bool HookInstalled { get; init; }
}

public sealed class DeveloperConfigStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    private readonly string _filePath;
    public DeveloperConfig Config { get; private set; } = new();

    public DeveloperConfigStore(string filePath)
    {
        _filePath = filePath;
        Load();
    }

    public void Load()
    {
        if (!File.Exists(_filePath)) return;
        try
        {
            Config = JsonSerializer.Deserialize<DeveloperConfig>(File.ReadAllText(_filePath, Encoding.UTF8), JsonOpts) ?? new();
        }
        catch { AtomicFileStore.QuarantineCorruptFile(_filePath); }
    }

    public bool TryAddProject(string folderPath, IEnumerable<int>? ports = null)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return false;
        var canonical = Path.GetFullPath(folderPath);
        if (Config.Projects.Any(p => string.Equals(p.RootPath, canonical, StringComparison.OrdinalIgnoreCase))) return false;
        var validPorts = (ports ?? []).Where(p => p is >= 1 and <= 65535).Distinct().Take(12).ToList();
        var name = Path.GetFileName(canonical.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var next = Config.Projects.ToList();
        next.Add(new DeveloperProject(Guid.NewGuid().ToString("N")[..8], canonical, string.IsNullOrEmpty(name) ? canonical : name, validPorts));
        Save(Config with { Projects = next });
        return true;
    }

    public void RemoveProject(string id)
    {
        var next = Config.Projects.Where(p => p.Id != id).ToList();
        Save(Config with { Projects = next });
    }

    public void SetHookInstalled(bool installed) => Save(Config with { HookInstalled = installed });

    private void Save(DeveloperConfig cfg)
    {
        Config = cfg;
        AtomicFileStore.WriteBytesAtomically(_filePath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(cfg, JsonOpts)));
    }
}

public sealed record GitRepoStatus(
    CapabilityStatus Status,
    string BranchName,
    bool IsDetached,
    int DirtyCount,
    string? LastCommitSummary,
    DateTimeOffset ObservedAtUtc,
    string? ReasonCode = null);

public static class GitInspector
{
    public static async Task<GitRepoStatus> ReadStatusAsync(string rootPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
        {
            return new GitRepoStatus(CapabilityStatus.unavailable, "", false, 0, null, DateTimeOffset.UtcNow, "missingDirectory");
        }

        var canonical = Path.GetFullPath(rootPath);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(4));

        try
        {
            var (exit, output) = await RunGitAsync(canonical, ["status", "--porcelain=v2", "--branch"], timeoutCts.Token).ConfigureAwait(false);
            if (exit != 0)
            {
                return new GitRepoStatus(CapabilityStatus.unavailable, "", false, 0, null, DateTimeOffset.UtcNow, "notAGitRepo");
            }

            var branch = "HEAD";
            var detached = false;
            var dirty = 0;
            foreach (var rawLine in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.TrimEnd('\r');
                if (line.StartsWith("# branch.head ", StringComparison.Ordinal))
                {
                    branch = line["# branch.head ".Length..].Trim();
                    if (branch == "(detached)") detached = true;
                }
                else if (!line.StartsWith('#'))
                {
                    dirty++;
                }
            }

            var (logExit, logOut) = await RunGitAsync(canonical, ["log", "-1", "--pretty=format:%h %s"], timeoutCts.Token).ConfigureAwait(false);
            var commit = logExit == 0 && !string.IsNullOrWhiteSpace(logOut) ? logOut.Trim() : null;
            if (commit is { Length: > 80 }) commit = commit[..80] + "…";

            return new GitRepoStatus(CapabilityStatus.available, branch, detached, dirty, commit, DateTimeOffset.UtcNow);
        }
        catch (OperationCanceledException)
        {
            return new GitRepoStatus(CapabilityStatus.error, "", false, 0, null, DateTimeOffset.UtcNow, "gitTimeout");
        }
        catch (Exception)
        {
            return new GitRepoStatus(CapabilityStatus.unavailable, "", false, 0, null, DateTimeOffset.UtcNow, "gitNotFound");
        }
    }

    private static async Task<(int ExitCode, string StdOut)> RunGitAsync(string workingDir, IReadOnlyList<string> args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("core.fsmonitor=false");
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start git");
        var stdout = await proc.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return (proc.ExitCode, stdout);
    }
}

public static class LoopbackPortProbe
{
    public static async Task<bool> IsPortListeningAsync(int port, CancellationToken ct = default)
    {
        if (port is < 1 or > 65535) return false;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromMilliseconds(1200));
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port, cts.Token).ConfigureAwait(false);
            return client.Connected;
        }
        catch { return false; }
    }
}

public sealed record AiUsageProviderStatus(string ProviderName, CapabilityStatus Status, string Summary, DateTimeOffset CheckedAtUtc);
