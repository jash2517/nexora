using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nexora.Core;

public sealed class NexoraPaths
{
    public string DataRoot { get; }
    public string InstanceId { get; }

    public NexoraPaths(string dataRoot, string instanceId = "default")
    {
        DataRoot = dataRoot;
        InstanceId = instanceId;
    }

    public static NexoraPaths Resolve(string[]? args = null)
    {
        args ??= Environment.GetCommandLineArgs();
        string? customDir = null;
        var instanceId = "default";

        for (var i = 1; i < args.Length; i++)
        {
            if (args[i] == "--data-dir" && i + 1 < args.Length)
            {
                customDir = args[++i];
            }
            else if (args[i] == "--instance-id" && i + 1 < args.Length)
            {
                instanceId = args[++i];
            }
        }

        var root = !string.IsNullOrWhiteSpace(customDir)
            ? Path.GetFullPath(customDir)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nexora");

        return new NexoraPaths(root, instanceId);
    }

    public string GeneralSettingsPath => Path.Combine(DataRoot, "general.json");
    public string ProfilesPath => Path.Combine(DataRoot, "profiles.json");
    public string DisplaysPath => Path.Combine(DataRoot, "displays.json");
    public string NoteTextPath => Path.Combine(DataRoot, "note.txt");
    public string NoteMetaPath => Path.Combine(DataRoot, "note.meta.json");
    public string LogsDirectoryPath => Path.Combine(DataRoot, "logs");
}

public static class AtomicFileStore
{
    public static async Task WriteBytesAtomicallyAsync(string targetPath, byte[] bytes, CancellationToken ct = default)
    {
        var dir = Path.GetDirectoryName(targetPath)!;
        Directory.CreateDirectory(dir);

        var tempPath = Path.Combine(dir, $".{Path.GetFileName(targetPath)}.tmp.{Guid.NewGuid():N}");
        var backupPath = targetPath + ".bak";

        try
        {
            await using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            {
                await fs.WriteAsync(bytes, ct).ConfigureAwait(false);
                await fs.FlushAsync(ct).ConfigureAwait(false);
            }

            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignore cleanup failure */ }
            throw;
        }
    }

    public static void WriteBytesAtomically(string targetPath, byte[] bytes)
    {
        var dir = Path.GetDirectoryName(targetPath)!;
        Directory.CreateDirectory(dir);

        var tempPath = Path.Combine(dir, $".{Path.GetFileName(targetPath)}.tmp.{Guid.NewGuid():N}");
        var backupPath = targetPath + ".bak";

        try
        {
            using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }

            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignore cleanup failure */ }
            throw;
        }
    }

    public static void QuarantineCorruptFile(string targetPath)
    {
        if (!File.Exists(targetPath)) return;
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var corruptPath = $"{targetPath}.corrupt.{stamp}";
        try { File.Move(targetPath, corruptPath, overwrite: true); } catch { /* best effort */ }
    }
}

public sealed record PortableSettingsExport
{
    public int SchemaVersion { get; init; } = 1;
    public MaterialPreset? Material { get; init; }
    public ThemeMode? Theme { get; init; }
    public CustomAppearance? CustomAppearance { get; init; }
    public OpeningMode? OpeningMode { get; init; }
    public FullscreenPolicy? FullscreenMode { get; init; }
    public ActivityDisplayMode? ActivityDisplayMode { get; init; }
    public int? ActivityMaxSegments { get; init; }
    public List<string>? ActivityPriorities { get; init; }
    public WorkspaceProfile? ActiveProfile { get; init; }
}

public sealed class SettingsImportException(string reasonCode) : Exception(reasonCode)
{
    public string ReasonCode { get; } = reasonCode;
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Stack<(GeneralSettings General, ProfilesDocument Profiles)> _undo = new();
    private readonly Stack<(GeneralSettings General, ProfilesDocument Profiles)> _redo = new();
    private const int MaxUndo = 30;

    public NexoraPaths Paths { get; }
    public GeneralSettings General { get; private set; }
    public ProfilesDocument Profiles { get; private set; }
    public string? LastPersistenceError { get; private set; }

    public SettingsStore(NexoraPaths paths)
    {
        Paths = paths;
        General = GeneralSettings.MakeDefault("windows");
        Profiles = new ProfilesDocument();
        Load();
    }

    public WorkspaceProfile ActiveProfile =>
        Profiles.Profiles.FirstOrDefault(p => p.Id == General.ActiveProfileId) ?? Profiles.Profiles[0];

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Load()
    {
        if (File.Exists(Paths.GeneralSettingsPath))
        {
            try
            {
                var json = File.ReadAllText(Paths.GeneralSettingsPath, Encoding.UTF8);
                var loaded = JsonSerializer.Deserialize<GeneralSettings>(json, JsonOptions);
                General = (loaded ?? GeneralSettings.MakeDefault("windows")).Sanitized();
            }
            catch
            {
                AtomicFileStore.QuarantineCorruptFile(Paths.GeneralSettingsPath);
                General = GeneralSettings.MakeDefault("windows");
                LastPersistenceError = "Corrupt settings quarantined; restored safe defaults.";
            }
        }

        if (File.Exists(Paths.ProfilesPath))
        {
            try
            {
                var json = File.ReadAllText(Paths.ProfilesPath, Encoding.UTF8);
                var loaded = JsonSerializer.Deserialize<ProfilesDocument>(json, JsonOptions);
                if (loaded is not null && loaded.Profiles.Count > 0)
                {
                    Profiles = loaded;
                }
                else
                {
                    throw new InvalidDataException("Empty profiles document");
                }
            }
            catch
            {
                AtomicFileStore.QuarantineCorruptFile(Paths.ProfilesPath);
                Profiles = new ProfilesDocument();
            }
        }

        EnsureActiveProfileValid();
    }

    public bool TryApplyChange(Func<(GeneralSettings General, ProfilesDocument Profiles), (GeneralSettings General, ProfilesDocument Profiles)> mutator, bool recordUndo = true)
    {
        var previous = (General.DeepClone(), Profiles.DeepClone());
        var updated = mutator((General.DeepClone(), Profiles.DeepClone()));
        var nextGeneral = updated.General.Sanitized();
        var nextProfiles = updated.Profiles;

        if (nextProfiles.Profiles.Count == 0)
        {
            nextProfiles = new ProfilesDocument();
        }
        if (nextProfiles.Profiles.All(p => p.Id != nextGeneral.ActiveProfileId))
        {
            nextGeneral = nextGeneral with { ActiveProfileId = nextProfiles.Profiles[0].Id };
        }

        try
        {
            PersistExact(nextGeneral, nextProfiles);
            LastPersistenceError = null;
            if (recordUndo)
            {
                _undo.Push(previous);
                _redo.Clear();
                if (_undo.Count > MaxUndo)
                {
                    var keep = _undo.Take(MaxUndo).Reverse().ToArray();
                    _undo.Clear();
                    foreach (var item in keep) _undo.Push(item);
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            LastPersistenceError = $"Could not save settings: {ex.Message}";
            return false;
        }
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        var prev = _undo.Pop();
        var current = (General.DeepClone(), Profiles.DeepClone());
        try
        {
            PersistExact(prev.General, prev.Profiles);
            _redo.Push(current);
            return true;
        }
        catch
        {
            _undo.Push(prev);
            return false;
        }
    }

    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        var next = _redo.Pop();
        var current = (General.DeepClone(), Profiles.DeepClone());
        try
        {
            PersistExact(next.General, next.Profiles);
            _undo.Push(current);
            return true;
        }
        catch
        {
            _redo.Push(next);
            return false;
        }
    }

    public bool ResetToDefaultsPreservingUserContent() =>
        TryApplyChange(_ =>
        {
            var fresh = GeneralSettings.MakeDefault("windows") with { OnboardingCompleted = true };
            return (fresh, new ProfilesDocument());
        });

    public string ExportPortableJson()
    {
        var export = new PortableSettingsExport
        {
            SchemaVersion = 1,
            Material = General.Material,
            Theme = General.Theme,
            CustomAppearance = General.CustomAppearance,
            OpeningMode = General.OpeningMode,
            FullscreenMode = General.FullscreenMode,
            ActivityDisplayMode = General.ActivityDisplayMode,
            ActivityMaxSegments = General.ActivityMaxSegments,
            ActivityPriorities = [.. General.ActivityPriorities],
            ActiveProfile = ActiveProfile.DeepClone()
        };
        return JsonSerializer.Serialize(export, JsonOptions);
    }

    public void ImportPortableJson(string json)
    {
        var bytes = Encoding.UTF8.GetByteCount(json);
        if (bytes > 256 * 1024) throw new SettingsImportException("payloadTooLarge");

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 12 });
        }
        catch (JsonException)
        {
            throw new SettingsImportException("malformedOrTooDeep");
        }

        PortableSettingsExport? imported;
        using (doc)
        {
            try
            {
                imported = doc.RootElement.Deserialize<PortableSettingsExport>(JsonOptions);
            }
            catch
            {
                throw new SettingsImportException("malformedJSON");
            }
        }

        if (imported is null || imported.SchemaVersion != 1)
        {
            throw new SettingsImportException("invalidSchemaVersion");
        }

        if (imported.ActiveProfile is not null)
        {
            if (string.IsNullOrWhiteSpace(imported.ActiveProfile.Name) || imported.ActiveProfile.Name.Length > 64)
            {
                throw new SettingsImportException("invalidProfileName");
            }
        }

        // Security invariant (S07): portable import never activates developerMode or disabled modules.
        TryApplyChange(state =>
        {
            var g = state.General;
            var p = state.Profiles;

            if (imported.Material.HasValue) g = g with { Material = imported.Material.Value };
            if (imported.Theme.HasValue) g = g with { Theme = imported.Theme.Value };
            if (imported.CustomAppearance is not null) g = g with { CustomAppearance = imported.CustomAppearance.Clamped() };
            if (imported.OpeningMode.HasValue) g = g with { OpeningMode = imported.OpeningMode.Value };
            if (imported.FullscreenMode.HasValue) g = g with { FullscreenMode = imported.FullscreenMode.Value };
            if (imported.ActivityDisplayMode.HasValue) g = g with { ActivityDisplayMode = imported.ActivityDisplayMode.Value };
            if (imported.ActivityMaxSegments.HasValue) g = g with { ActivityMaxSegments = Math.Clamp(imported.ActivityMaxSegments.Value, 1, 3) };
            if (imported.ActivityPriorities is not null)
            {
                g = g with { ActivityPriorities = imported.ActivityPriorities.Where(FeatureCatalog.IsApprovedConfigurableId).ToList() };
            }

            if (imported.ActiveProfile is not null)
            {
                var cleanProfile = imported.ActiveProfile with
                {
                    OrderedPageIds = imported.ActiveProfile.OrderedPageIds.Where(FeatureCatalog.IsApprovedConfigurableId).ToList(),
                    HiddenPageIds = imported.ActiveProfile.HiddenPageIds.Where(FeatureCatalog.IsApprovedConfigurableId).ToList()
                };
                var idx = p.Profiles.FindIndex(x => x.Id == cleanProfile.Id);
                if (idx >= 0)
                {
                    p.Profiles[idx] = cleanProfile;
                    g = g with { ActiveProfileId = cleanProfile.Id };
                }
                else if (p.Profiles.Count < 30)
                {
                    p.Profiles.Add(cleanProfile);
                    g = g with { ActiveProfileId = cleanProfile.Id };
                }
            }

            return (g, p);
        });
    }

    private void PersistExact(GeneralSettings g, ProfilesDocument p)
    {
        var cleanG = g.Sanitized();
        var genBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(cleanG, JsonOptions));
        var profBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(p, JsonOptions));
        AtomicFileStore.WriteBytesAtomically(Paths.GeneralSettingsPath, genBytes);
        AtomicFileStore.WriteBytesAtomically(Paths.ProfilesPath, profBytes);
        General = cleanG;
        Profiles = p;
    }

    private void EnsureActiveProfileValid()
    {
        if (Profiles.Profiles.Count == 0)
        {
            Profiles = new ProfilesDocument();
        }
        if (Profiles.Profiles.All(p => p.Id != General.ActiveProfileId))
        {
            General = General with { ActiveProfileId = Profiles.Profiles[0].Id };
        }
    }
}

public sealed record UpdateManifest(
    int SchemaVersion,
    string Version,
    string Os,
    string Arch,
    string Variant,
    string DownloadUrl,
    string Sha256,
    long SizeBytes,
    string? Signature);

public static class UpdateManifestValidator
{
    public static (bool Ok, string Reason) Validate(
        UpdateManifest? manifest,
        string currentVersion,
        string expectedOs,
        string expectedArch,
        string expectedVariant,
        bool requireSignature)
    {
        if (manifest is null || manifest.SchemaVersion != 1)
            return (false, "invalidSchema");
        if (!string.Equals(manifest.Os, expectedOs, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(manifest.Arch, expectedArch, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(manifest.Variant, expectedVariant, StringComparison.OrdinalIgnoreCase))
            return (false, "platformMismatch");
        if (!Version.TryParse(manifest.Version.Split('-')[0], out var nextVer) ||
            !Version.TryParse(currentVersion.Split('-')[0], out var curVer) ||
            nextVer < curVer)
            return (false, "downgradeOrInvalidVersion");
        if (!Uri.TryCreate(manifest.DownloadUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
            return (false, "insecureDownloadUrl");
        if (string.IsNullOrWhiteSpace(manifest.Sha256) ||
            manifest.Sha256.Length != 64 ||
            manifest.Sha256.Any(c => !Uri.IsHexDigit(c)))
            return (false, "invalidSha256");
        if (manifest.SizeBytes <= 0 || manifest.SizeBytes > 500L * 1024 * 1024)
            return (false, "invalidSize");
        if (requireSignature && string.IsNullOrWhiteSpace(manifest.Signature))
            return (false, "missingSignature");
        return (true, "ok");
    }

    public static bool IsSafeArchiveEntryPath(string entryPath)
    {
        if (string.IsNullOrWhiteSpace(entryPath)) return false;
        if (entryPath.StartsWith('/') || entryPath.StartsWith('\\') || entryPath.Contains(':')) return false;
        return !entryPath.Split(['/', '\\']).Any(seg => seg is ".." or ".");
    }
}
