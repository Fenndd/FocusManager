namespace FocusManager.Core.Profiles.Sessions;

/// <summary>
/// What started a local session; the values are the <c>ActiveLocalSession.triggerKind</c> names of the T021
/// schema. T130 starts only <see cref="Manual"/> and <see cref="AutoStart"/> sessions; the other kinds
/// belong to the trigger tasks (T088 to T091).
/// </summary>
public enum SessionTriggerKind
{
    Manual,
    Schedule,
    TimeLimit,
    LaunchLimit,
    NetworkOrLocation,
    AutoStart
}

public static class SessionTriggerKinds
{
    /// <summary>The schema name of <paramref name="kind"/>, for example <c>autoStart</c>.</summary>
    public static string ToKey(this SessionTriggerKind kind) => kind switch
    {
        SessionTriggerKind.Manual => "manual",
        SessionTriggerKind.Schedule => "schedule",
        SessionTriggerKind.TimeLimit => "timeLimit",
        SessionTriggerKind.LaunchLimit => "launchLimit",
        SessionTriggerKind.NetworkOrLocation => "networkOrLocation",
        SessionTriggerKind.AutoStart => "autoStart",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown session trigger kind.")
    };

    /// <summary>Parses a schema name; returns false for any other text.</summary>
    public static bool TryParse(string? key, out SessionTriggerKind kind)
    {
        switch (key)
        {
            case "manual": kind = SessionTriggerKind.Manual; return true;
            case "schedule": kind = SessionTriggerKind.Schedule; return true;
            case "timeLimit": kind = SessionTriggerKind.TimeLimit; return true;
            case "launchLimit": kind = SessionTriggerKind.LaunchLimit; return true;
            case "networkOrLocation": kind = SessionTriggerKind.NetworkOrLocation; return true;
            case "autoStart": kind = SessionTriggerKind.AutoStart; return true;
            default:
                kind = default;
                return false;
        }
    }
}

/// <summary>
/// One active blocking session on this device (<c>ActiveLocalSession</c>, PRF-005). It is device-local
/// state and is never synchronized (L2).
/// </summary>
public sealed record ActiveLocalSession
{
    public required string SessionId { get; init; }

    public required string ProfileId { get; init; }

    public required SessionTriggerKind TriggerKind { get; init; }

    public required DateTimeOffset StartedAtUtc { get; init; }

    /// <summary>The planned end for a timed session; null for an open-ended one. Enforced by the timer (T088), not here.</summary>
    public DateTimeOffset? PlannedEndAtUtc { get; init; }
}

/// <summary>How a stored session row read back.</summary>
public enum ActiveSessionRecordStatus
{
    Valid,

    /// <summary>The row was written by a newer build; it is reported and left unchanged.</summary>
    UnsupportedVersion,

    /// <summary>The row has unreadable or inconsistent values; it is reported and left unchanged.</summary>
    Corrupt
}

/// <summary>A stored session row. <see cref="Session"/> is set only when <see cref="Status"/> is <see cref="ActiveSessionRecordStatus.Valid"/>.</summary>
public sealed record ActiveSessionRecord(string SessionId, ActiveSessionRecordStatus Status, ActiveLocalSession? Session);

/// <summary>
/// The sessions that were stored when read. Unreadable rows are listed by ID and never hidden; they are
/// not ended or deleted by reading.
/// </summary>
public sealed record ActiveSessionSnapshot(
    IReadOnlyList<ActiveLocalSession> Sessions,
    IReadOnlyList<string> UnreadableSessionIds)
{
    public static ActiveSessionSnapshot Empty { get; } = new([], []);

    /// <summary>Distinct profile IDs of the sessions, in the order of their first session.</summary>
    public IReadOnlyList<string> ActiveProfileIds =>
        [.. Sessions.Select(x => x.ProfileId).Distinct(StringComparer.Ordinal)];
}

/// <summary>The T021 schema limits for a session ID, profile ID or similar identifier: 1 to 128 characters.</summary>
public static class StateIdRules
{
    public const int MaxLength = 128;

    public static bool IsValid(string? id) => !string.IsNullOrEmpty(id) && id.Length <= MaxLength;
}
