using System.Text.Json.Serialization;

namespace Nexora.Core;

public sealed record RectValue(
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y,
    [property: JsonPropertyName("width")] double Width,
    [property: JsonPropertyName("height")] double Height);

public sealed record NavigationResolution(
    IReadOnlyList<string> VisiblePageIds,
    string? SelectedPageId);

public static class NavigationReducer
{
    public static bool IsEffectivelyEnabled(string id, IReadOnlyCollection<string> enabledModuleIds, bool developerMode)
    {
        if (!FeatureCatalog.ById.TryGetValue(id, out var desc) || !desc.Configurable) return false;
        if (FeatureCatalog.ExcludedIds.Contains(id)) return false;
        if (!enabledModuleIds.Contains(id)) return false;
        if (desc.DeveloperOnly && !developerMode) return false;
        return true;
    }

    public static NavigationResolution Resolve(
        IReadOnlyCollection<string> enabledModuleIds,
        bool developerMode,
        IReadOnlyList<string> orderedPageIds,
        IReadOnlyCollection<string> hiddenPageIds,
        string? previousSelectedId)
    {
        var hidden = new HashSet<string>(hiddenPageIds, StringComparer.Ordinal);
        var effectiveOrdered = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var id in orderedPageIds)
        {
            if (IsEffectivelyEnabled(id, enabledModuleIds, developerMode) && seen.Add(id))
            {
                effectiveOrdered.Add(id);
            }
        }

        foreach (var desc in FeatureCatalog.ConfigurableCapabilities)
        {
            if (IsEffectivelyEnabled(desc.Id, enabledModuleIds, developerMode) && seen.Add(desc.Id))
            {
                effectiveOrdered.Add(desc.Id);
            }
        }

        var visible = effectiveOrdered.Where(id => !hidden.Contains(id)).ToList();
        if (visible.Count == 0)
        {
            return new NavigationResolution(visible, null);
        }

        if (previousSelectedId is not null && visible.Contains(previousSelectedId))
        {
            return new NavigationResolution(visible, previousSelectedId);
        }

        var referenceOrder = orderedPageIds
            .Where(id => IsEffectivelyEnabled(id, enabledModuleIds, developerMode))
            .ToList();
        var searchList = referenceOrder.Count > 0 ? referenceOrder : effectiveOrdered;

        if (previousSelectedId is not null)
        {
            var prevIdx = searchList.IndexOf(previousSelectedId);
            if (prevIdx >= 0)
            {
                for (var i = prevIdx + 1; i < searchList.Count; i++)
                {
                    if (visible.Contains(searchList[i]))
                    {
                        return new NavigationResolution(visible, searchList[i]);
                    }
                }
                for (var i = prevIdx - 1; i >= 0; i--)
                {
                    if (visible.Contains(searchList[i]))
                    {
                        return new NavigationResolution(visible, searchList[i]);
                    }
                }
            }
        }

        return new NavigationResolution(visible, visible[0]);
    }
}

public sealed record GeometryTarget(
    double X,
    double Y,
    double Width,
    double Height,
    double ContentTopInset,
    double CornerRadiusTop,
    double CornerRadiusBottom,
    bool Clamped);

public static class GeometryReducer
{
    public static GeometryTarget Resolve(
        string platform,
        PlacementMode placementMode,
        RectValue displayBounds,
        RectValue workArea,
        double safeTopInset,
        double cameraNotchWidth,
        SizeSpec requestedSize,
        double horizontalOffset,
        double topGap)
    {
        const double safeMargin = 12.0;

        var wMax = Math.Min(720.0, Math.Max(200.0, workArea.Width - 2.0 * safeMargin));
        var hMax = Math.Min(600.0, Math.Max(120.0, Math.Floor(workArea.Height * 0.65)));
        var w = Math.Clamp(requestedSize.Width, 104.0, wMax);
        var h = Math.Clamp(requestedSize.Height, 24.0, hMax);
        var topY = placementMode == PlacementMode.attached ? workArea.Y : workArea.Y + Math.Max(0, topGap);
        var cx = workArea.X + workArea.Width / 2.0 + horizontalOffset;
        var minWX = workArea.X + safeMargin;
        var maxWX = Math.Max(minWX, workArea.X + workArea.Width - safeMargin - w);
        var wx = Math.Clamp(cx - w / 2.0, minWX, maxWX);
        var isClamped = Math.Abs(w - requestedSize.Width) > 0.01 || Math.Abs(h - requestedSize.Height) > 0.01 || Math.Abs(wx - (cx - w / 2.0)) > 0.01;
        var radius = Math.Min(22.0, Math.Min(w, h) / 2.0);
        return new GeometryTarget(wx, topY, w, h, 0, placementMode == PlacementMode.attached ? 0 : radius, radius, isClamped);
    }
}

public enum GestureDecision { next, previous, stay }

public sealed record GestureEvaluation(GestureDecision Decision, int TargetIndex, double DampedOverscroll);

public static class GestureArbiter
{
    public static GestureEvaluation Evaluate(
        int currentIndex,
        int pageCount,
        double viewportWidth,
        double dx,
        double dy,
        double velocityX,
        bool targetInteractiveControl)
    {
        if (pageCount <= 0) return new GestureEvaluation(GestureDecision.stay, 0, 0);
        var safeIndex = Math.Clamp(currentIndex, 0, pageCount - 1);
        if (targetInteractiveControl) return new GestureEvaluation(GestureDecision.stay, safeIndex, 0);

        var absDx = Math.Abs(dx);
        var absDy = Math.Abs(dy);
        if (absDx < 10.0 || absDx < 1.5 * absDy)
        {
            return new GestureEvaluation(GestureDecision.stay, safeIndex, 0);
        }

        var threshold = Math.Max(1.0, viewportWidth) * 0.25;
        var wantsNext = dx < 0 && (absDx >= threshold || velocityX <= -650.0);
        var wantsPrev = dx > 0 && (absDx >= threshold || velocityX >= 650.0);

        if (wantsNext)
        {
            return safeIndex + 1 < pageCount
                ? new GestureEvaluation(GestureDecision.next, safeIndex + 1, 0)
                : new GestureEvaluation(GestureDecision.stay, safeIndex, -Math.Min(24.0, absDx * 0.15));
        }

        if (wantsPrev)
        {
            return safeIndex - 1 >= 0
                ? new GestureEvaluation(GestureDecision.previous, safeIndex - 1, 0)
                : new GestureEvaluation(GestureDecision.stay, safeIndex, Math.Min(24.0, absDx * 0.15));
        }

        return new GestureEvaluation(GestureDecision.stay, safeIndex, 0);
    }
}

public sealed record ActivityCandidate(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("ownerId")] string OwnerId,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("startedAtUnixMs")] long StartedAtUnixMs,
    [property: JsonPropertyName("expiresAtUnixMs")] long? ExpiresAtUnixMs = null);

public static class ActivityArbiter
{
    public static IReadOnlyList<ActivityCandidate> Resolve(
        IEnumerable<ActivityCandidate> activities,
        IReadOnlyList<string> priorityOrder,
        ActivityDisplayMode mode,
        int maxSegments,
        long nowUnixMs)
    {
        var rankMap = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < priorityOrder.Count; i++)
        {
            rankMap.TryAdd(priorityOrder[i], i);
        }

        var sorted = activities
            .Where(a => !a.ExpiresAtUnixMs.HasValue || a.ExpiresAtUnixMs.Value > nowUnixMs)
            .OrderBy(a => rankMap.TryGetValue(a.OwnerId, out var r) ? r : int.MaxValue)
            .ThenByDescending(a => a.StartedAtUnixMs)
            .ThenBy(a => a.Id, StringComparer.Ordinal);

        var cap = mode == ActivityDisplayMode.single ? 1 : Math.Clamp(maxSegments, 1, 3);
        return sorted.Take(cap).ToList();
    }
}
