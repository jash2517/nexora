using System.Text.Json.Serialization;

namespace Nexora.Core;

public sealed record SizeSpec(
    [property: JsonPropertyName("width")] double Width,
    [property: JsonPropertyName("height")] double Height);

public sealed record FeatureDescriptor(
    string FeatureCode,
    string Id,
    string TitleKey,
    string DefaultTitle,
    string IconKey,
    bool Configurable,
    bool DefaultEnabled,
    bool DeveloperOnly,
    SizeSpec MinSize,
    SizeSpec PreferredSize,
    SizeSpec MaxSize);

public static class FeatureCatalog
{
    public static readonly IReadOnlyList<string> DefaultOrder =
        ["media", "volume", "stats", "note", "assistant"];

    public static readonly IReadOnlySet<string> ExcludedIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "headphones", "controls", "notifications", "calendar", "profiles", "agents",
        "calculator", "lyrics", "github-graph", "taildrop", "capture-status",
        "scheduled-tasks", "weather", "universal-search", "terminal", "downloads",
        "ocr", "sense", "auto-profiles", "os-notifications", "file-conversion",
        "focus-analytics", "world-clock", "launcher", "workflows", "marketplace",
        "grid-dashboard"
    };

    public static readonly IReadOnlyList<FeatureDescriptor> Capabilities =
    [
        new("F01", "media", "feature.media.title", "Media", "music.note", true, true, false, new(340, 180), new(420, 240), new(560, 340)),
        new("F03", "volume", "feature.volume.title", "Volume", "speaker.wave.2", true, true, false, new(340, 180), new(400, 220), new(520, 320)),
        new("F04", "stats", "feature.stats.title", "System Stats", "cpu", true, true, false, new(360, 200), new(440, 260), new(580, 380)),
        new("F06", "colorpicker", "feature.colorpicker.title", "Color Picker", "eyedropper", true, false, false, new(340, 190), new(400, 240), new(520, 340)),
        new("F08", "filetray", "feature.filetray.title", "File Tray", "tray.and.arrow.up", true, false, false, new(360, 220), new(460, 300), new(580, 440)),
        new("F09", "clipboard", "feature.clipboard.title", "Clipboard", "doc.on.clipboard", true, false, false, new(360, 220), new(460, 320), new(580, 460)),
        new("F10", "note", "feature.note.title", "Quick Notes", "note.text", true, true, false, new(360, 220), new(460, 320), new(560, 520)),
        new("F11", "timer", "feature.timer.title", "Pomodoro", "timer", true, false, false, new(340, 200), new(400, 250), new(520, 360)),
        new("F13", "tasks", "feature.tasks.title", "Tasks", "checkmark.circle", true, false, false, new(360, 220), new(460, 320), new(580, 460)),
        new("F14", "habits", "feature.habits.title", "Habits & Water", "drop", true, false, false, new(360, 220), new(440, 300), new(560, 440)),
        new("F16", "assistant", "feature.assistant.title", "Nexora AI", "sparkles", true, true, false, new(380, 240), new(480, 360), new(560, 520)),
        new("F17", "ai", "feature.ai.title", "AI Usage", "chart.bar", true, false, true, new(360, 210), new(440, 280), new(560, 420)),
        new("F19", "devdashboard", "feature.devdashboard.title", "Developer", "hammer", true, false, true, new(380, 220), new(480, 320), new(600, 460)),
        new("F20", "shell.settings", "feature.settings.title", "Settings", "gearshape", false, true, false, new(700, 500), new(980, 700), new(1600, 1200))
    ];

    public static readonly IReadOnlyDictionary<string, FeatureDescriptor> ById =
        Capabilities.ToDictionary(c => c.Id, StringComparer.Ordinal);

    public static IEnumerable<FeatureDescriptor> ConfigurableCapabilities =>
        Capabilities.Where(c => c.Configurable);

    public static bool IsApprovedConfigurableId(string id) =>
        ById.TryGetValue(id, out var desc) && desc.Configurable && !ExcludedIds.Contains(id);
}
