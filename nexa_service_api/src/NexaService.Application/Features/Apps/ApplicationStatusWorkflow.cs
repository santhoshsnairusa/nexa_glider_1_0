namespace NexaService.Application.Features.Apps;

public static class ApplicationStatusWorkflow
{
    public const string Draft = "DRAFT";
    public const string Active = "ACTIVE";
    public const string Published = "PUBLISHED";
    public const string Suspended = "SUSPENDED";
    public const string Disabled = "DISABLED";
    public const string Retired = "RETIRED";
    public const string Archived = "ARCHIVED";

    private static readonly HashSet<string> CreateStatuses = new(StringComparer.Ordinal)
    {
        Draft, Active
    };

    private static readonly HashSet<string> AllKnownStatuses = new(StringComparer.Ordinal)
    {
        Draft, Active, Published, Suspended, Disabled, Retired, Archived,
        "INACTIVE", "MAINTENANCE", "DEPRECATED"
    };

    private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new(StringComparer.Ordinal)
    {
        [Draft] = new(StringComparer.Ordinal) { Active },
        [Active] = new(StringComparer.Ordinal) { Published, Suspended },
        [Published] = new(StringComparer.Ordinal) { Active, Suspended, Disabled, Retired, Archived },
        [Suspended] = new(StringComparer.Ordinal) { Active, Disabled, Retired, Archived },
        [Disabled] = new(StringComparer.Ordinal) { Active, Retired, Archived },
        [Retired] = new(StringComparer.Ordinal) { Archived },
        [Archived] = new(StringComparer.Ordinal),
        ["INACTIVE"] = new(StringComparer.Ordinal) { Active, Suspended, Disabled, Retired, Archived },
        ["MAINTENANCE"] = new(StringComparer.Ordinal) { Active, Suspended, Disabled, Retired, Archived },
        ["DEPRECATED"] = new(StringComparer.Ordinal) { Active, Suspended, Disabled, Retired, Archived }
    };

    public static bool TryNormalizeCreateStatus(string? rawStatus, out string normalized)
    {
        if (string.IsNullOrWhiteSpace(rawStatus))
        {
            normalized = Draft;
            return true;
        }

        var candidate = rawStatus.Trim().ToUpperInvariant();
        if (CreateStatuses.Contains(candidate))
        {
            normalized = candidate;
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    public static bool IsKnownStatus(string? rawStatus)
    {
        if (string.IsNullOrWhiteSpace(rawStatus))
            return false;

        return AllKnownStatuses.Contains(rawStatus.Trim().ToUpperInvariant());
    }

    public static bool CanTransition(string? currentStatus, string? targetStatus)
    {
        if (string.IsNullOrWhiteSpace(targetStatus))
            return false;

        var normalizedTarget = targetStatus.Trim().ToUpperInvariant();
        if (!AllKnownStatuses.Contains(normalizedTarget))
            return false;

        var normalizedCurrent = string.IsNullOrWhiteSpace(currentStatus)
            ? Draft
            : currentStatus.Trim().ToUpperInvariant();

        if (string.Equals(normalizedCurrent, normalizedTarget, StringComparison.Ordinal))
            return true;

        return AllowedTransitions.TryGetValue(normalizedCurrent, out var allowed) &&
               allowed.Contains(normalizedTarget);
    }

    public static IReadOnlyCollection<string> GetAllowedTargets(string? currentStatus)
    {
        var normalizedCurrent = string.IsNullOrWhiteSpace(currentStatus)
            ? Draft
            : currentStatus.Trim().ToUpperInvariant();

        return AllowedTransitions.TryGetValue(normalizedCurrent, out var allowed)
            ? allowed.ToArray()
            : Array.Empty<string>();
    }

    public static bool CanPublish(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return false;

        var normalized = status.Trim().ToUpperInvariant();
        return normalized is Active or Published;
    }
}
