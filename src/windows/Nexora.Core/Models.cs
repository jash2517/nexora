using System.Text.Json.Serialization;

namespace Nexora.Core;

[JsonConverter(typeof(JsonStringEnumConverter<MaterialPreset>))]
public enum MaterialPreset { solid, glass, hybrid, custom }

[JsonConverter(typeof(JsonStringEnumConverter<ThemeMode>))]
public enum ThemeMode { dark, light, system, custom }

[JsonConverter(typeof(JsonStringEnumConverter<OpeningMode>))]
public enum OpeningMode { both, hover, click }

[JsonConverter(typeof(JsonStringEnumConverter<PlacementMode>))]
public enum PlacementMode { floating, attached }

[JsonConverter(typeof(JsonStringEnumConverter<FullscreenPolicy>))]
public enum FullscreenPolicy { hide, compact, visible }

[JsonConverter(typeof(JsonStringEnumConverter<ReducedMotionOverride>))]
public enum ReducedMotionOverride { system, on, off }

[JsonConverter(typeof(JsonStringEnumConverter<ActivityDisplayMode>))]
public enum ActivityDisplayMode { single, multiple }

[JsonConverter(typeof(JsonStringEnumConverter<ShadowIntensity>))]
public enum ShadowIntensity { off, subtle, medium }

[JsonConverter(typeof(JsonStringEnumConverter<UpdateChoice>))]
public enum UpdateChoice { manual, notify, off }

[JsonConverter(typeof(JsonStringEnumConverter<ModuleRunState>))]
public enum ModuleRunState { off, starting, on, stopping, error }

[JsonConverter(typeof(JsonStringEnumConverter<CapabilityStatus>))]
public enum CapabilityStatus { available, unavailable, permissionRequired, error }

[JsonConverter(typeof(JsonStringEnumConverter<ShellPresentationState>))]
public enum ShellPresentationState
{
    resting, compactActivity, expanded, pageTransition, detail, editingInput,
    fullscreenHidden, fullscreenCompact, fullscreenVisible, emptyExpanded
}

public sealed record CustomAppearance
{
    public string BackgroundHex { get; init; } = "#09090B";
    public string SurfaceHex { get; init; } = "#1B1B20";
    public string TextPrimaryHex { get; init; } = "#F5F5F7";
    public string TextSecondaryHex { get; init; } = "#A6A6AE";
    public string AccentHex { get; init; } = "#A9BFE8";
    public string BorderHex { get; init; } = "#303036";
    public int Opacity { get; init; } = 100;
    public int CornerRadius { get; init; } = 22;
    public int SizeScale { get; init; } = 100;
    public int FontScale { get; init; } = 100;
    public int BorderWidth { get; init; } = 1;
    public ShadowIntensity Shadow { get; init; } = ShadowIntensity.subtle;
    public double AnimationSpeed { get; init; } = 1.0;

    public CustomAppearance Clamped() => this with
    {
        Opacity = Math.Clamp(Opacity, 60, 100),
        CornerRadius = Math.Clamp(CornerRadius, 8, 32),
        SizeScale = Math.Clamp(SizeScale, 85, 125),
        FontScale = Math.Clamp(FontScale, 90, 130),
        BorderWidth = Math.Clamp(BorderWidth, 0, 2),
        AnimationSpeed = Math.Clamp(AnimationSpeed, 0.75, 1.5)
    };
}

public sealed record ThemePresetDefinition(
    string Id,
    string Name,
    string Tagline,
    ThemeMode Mode,
    string BackgroundHex,
    string SurfaceHex,
    string TextPrimaryHex,
    string TextSecondaryHex,
    string AccentHex,
    string BorderHex);

public static class ThemePresetCatalog
{
    public static IReadOnlyList<ThemePresetDefinition> Presets { get; } =
    [
        new("obsidian", "Obsidian Blue", "Classic dark & cool sky accent", ThemeMode.dark,
            "#08080A", "#141418", "#F5F5F7", "#9E9EA9", "#8AB4FF", "#262630"),
        new("emerald", "Emerald Mint", "Deep pine & crisp neon mint", ThemeMode.custom,
            "#080D0B", "#111B17", "#F0FDF7", "#97B8A8", "#34D399", "#243B31"),
        new("amber", "Sunset Amber", "Warm espresso & golden amber", ThemeMode.custom,
            "#100B09", "#1B1411", "#FAF6F2", "#C2ABA0", "#F59E0B", "#3B2B22"),
        new("rose", "Crimson Rose", "Graphite noir & cherry coral", ThemeMode.custom,
            "#0D090B", "#1A1317", "#FDF2F5", "#BF9EA9", "#FB7185", "#3E2630"),
        new("frost", "Frost Light", "Clean daylight alabaster surface", ThemeMode.light,
            "#F5F5F7", "#FFFFFF", "#17171A", "#5A5A63", "#285B9B", "#D8D8DF"),
        new("system", "Follow System", "Sync automatically with OS theme", ThemeMode.system,
            "#08080A", "#141418", "#F5F5F7", "#9E9EA9", "#8AB4FF", "#262630")
    ];

    public static bool IsActive(ThemePresetDefinition preset, GeneralSettings settings) =>
        preset.Mode == settings.Theme &&
        (preset.Mode != ThemeMode.custom ||
         (string.Equals(settings.CustomAppearance.BackgroundHex, preset.BackgroundHex, StringComparison.OrdinalIgnoreCase) &&
          string.Equals(settings.CustomAppearance.AccentHex, preset.AccentHex, StringComparison.OrdinalIgnoreCase)));

    public static GeneralSettings Apply(ThemePresetDefinition preset, GeneralSettings current)
    {
        if (preset.Mode != ThemeMode.custom)
        {
            return current with { Theme = preset.Mode };
        }
        return current with
        {
            Theme = ThemeMode.custom,
            CustomAppearance = current.CustomAppearance with
            {
                BackgroundHex = preset.BackgroundHex,
                SurfaceHex = preset.SurfaceHex,
                TextPrimaryHex = preset.TextPrimaryHex,
                TextSecondaryHex = preset.TextSecondaryHex,
                AccentHex = preset.AccentHex,
                BorderHex = preset.BorderHex
            }
        };
    }
}

public sealed record QuietHoursConfig
{
    public bool Enabled { get; init; }
    public int StartMinuteOfDay { get; init; } = 1320;
    public int EndMinuteOfDay { get; init; } = 420;
}

public sealed record PageSizePreference(string Preset, double Width, double Height);

public sealed record WorkspaceProfile
{
    public const string DefaultProfileId = "00000000-0000-4000-8000-000000000001";

    public string Id { get; init; } = DefaultProfileId;
    public string Name { get; init; } = "Default";
    public List<string> OrderedPageIds { get; init; } = [.. FeatureCatalog.DefaultOrder];
    public List<string> HiddenPageIds { get; init; } = [];
    public Dictionary<string, PageSizePreference> PageSizes { get; init; } = new(StringComparer.Ordinal);
    public string? SelectedPageId { get; init; } = "media";
    public MaterialPreset? MaterialOverride { get; init; }
    public ThemeMode? ThemeOverride { get; init; }
    public List<string>? ActivityPriorityOverride { get; init; }

    public WorkspaceProfile DeepClone() => this with
    {
        OrderedPageIds = [.. OrderedPageIds],
        HiddenPageIds = [.. HiddenPageIds],
        PageSizes = new Dictionary<string, PageSizePreference>(PageSizes, StringComparer.Ordinal),
        ActivityPriorityOverride = ActivityPriorityOverride is null ? null : [.. ActivityPriorityOverride]
    };
}

public sealed record ProfilesDocument
{
    public int SchemaVersion { get; init; } = 1;
    public List<WorkspaceProfile> Profiles { get; init; } = [new WorkspaceProfile()];

    public ProfilesDocument DeepClone() => this with
    {
        Profiles = Profiles.Select(p => p.DeepClone()).ToList()
    };
}

public sealed record GeneralSettings
{
    public int SchemaVersion { get; init; } = 1;
    public List<string> EnabledModuleIds { get; init; } = [.. FeatureCatalog.DefaultOrder];
    public bool DeveloperMode { get; init; }
    public string ActiveProfileId { get; init; } = WorkspaceProfile.DefaultProfileId;
    public MaterialPreset Material { get; init; } = MaterialPreset.solid;
    public ThemeMode Theme { get; init; } = ThemeMode.dark;
    public CustomAppearance CustomAppearance { get; init; } = new();
    public OpeningMode OpeningMode { get; init; } = OpeningMode.both;
    public int HoverDwellMs { get; init; } = 120;
    public int CloseDelayMs { get; init; } = 250;
    public bool Pinned { get; init; }
    public PlacementMode PlacementMode { get; init; } = PlacementMode.floating;
    public double HorizontalOffset { get; init; }
    public double TopGap { get; init; } = 8;
    public FullscreenPolicy FullscreenMode { get; init; } = FullscreenPolicy.compact;
    public bool HideWhenBrowserActive { get; init; }
    public ReducedMotionOverride ReducedMotionOverride { get; init; } = ReducedMotionOverride.system;
    public ActivityDisplayMode ActivityDisplayMode { get; init; } = ActivityDisplayMode.single;
    public int ActivityMaxSegments { get; init; } = 2;
    public List<string> ActivityPriorities { get; init; } = ["media", "timer", "tasks", "habits"];
    public QuietHoursConfig QuietHours { get; init; } = new();
    public bool ShowTrayOrMenuBarIcon { get; init; } = true;
    public bool LaunchAtLogin { get; init; }
    public bool OnboardingCompleted { get; init; }
    public UpdateChoice UpdateChoice { get; init; } = UpdateChoice.manual;

    public static GeneralSettings MakeDefault(string platform = "windows") => new()
    {
        PlacementMode = PlacementMode.floating,
        TopGap = 8
    };

    public GeneralSettings Sanitized()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var cleanEnabled = new List<string>();
        foreach (var id in EnabledModuleIds)
        {
            if (FeatureCatalog.IsApprovedConfigurableId(id) && seen.Add(id))
            {
                cleanEnabled.Add(id);
            }
        }

        return this with
        {
            SchemaVersion = 1,
            EnabledModuleIds = cleanEnabled,
            CustomAppearance = CustomAppearance.Clamped(),
            HoverDwellMs = Math.Clamp(HoverDwellMs, 0, 500),
            CloseDelayMs = Math.Clamp(CloseDelayMs, 100, 1200),
            ActivityMaxSegments = Math.Clamp(ActivityMaxSegments, 1, 3),
            TopGap = Math.Clamp(TopGap, 0, 40),
            ActivityPriorities = [.. ActivityPriorities]
        };
    }

    public GeneralSettings DeepClone() => this with
    {
        EnabledModuleIds = [.. EnabledModuleIds],
        ActivityPriorities = [.. ActivityPriorities]
    };
}

public sealed record CapabilitySnapshot<T>(
    CapabilityStatus State,
    T? Value = default,
    string? ReasonCode = null,
    DateTimeOffset? ObservedAt = null);
