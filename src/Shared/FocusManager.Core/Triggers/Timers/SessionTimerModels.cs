namespace FocusManager.Core.Triggers.Timers;

/// <summary>The protection level of the session a timer belongs to (PROT-001); it sets the C2 rules.</summary>
public enum SessionTimerProtection
{
    Normal,
    Friction,
    Password,
    Strict
}

public enum SessionTimerPhase
{
    Running,
    Paused,
    Expired
}

/// <summary>
/// Durable, device-local state of one timed session timer. It is never synchronized (PROT-010).
/// </summary>
/// <remarks>
/// <see cref="Consumed"/> is the protected elapsed time up to the checkpoint. Remaining time is
/// <see cref="Duration"/> minus consumed time; it never depends on a planned end timestamp.
/// </remarks>
public sealed record SessionTimerState
{
    public required string TimerId { get; init; }

    public required SessionTimerProtection Protection { get; init; }

    public required SessionTimerPhase Phase { get; init; }

    /// <summary>Total length including extensions and shortenings.</summary>
    public required TimeSpan Duration { get; init; }

    public required TimeSpan Consumed { get; init; }

    public required string? CheckpointBootId { get; init; }

    /// <summary>Whether <see cref="CheckpointMonotonic"/> came from a real monotonic source.</summary>
    public required bool CheckpointHasMonotonic { get; init; }

    public required TimeSpan CheckpointMonotonic { get; init; }

    public required DateTimeOffset CheckpointWallClockUtc { get; init; }

    public required bool CheckpointWallClockTrusted { get; init; }

    /// <summary>Some elapsed time could not be verified and was not counted (C1).</summary>
    public required bool ElapsedUnverified { get; init; }

    public required bool ExpiryReported { get; init; }
}

/// <summary>How a stored timer row was read.</summary>
public enum SessionTimerRecordStatus
{
    Valid,

    /// <summary>The row exists but cannot be read; it is kept unchanged.</summary>
    Corrupt,

    /// <summary>The row was written by a newer format; it is kept unchanged.</summary>
    UnsupportedVersion
}

public sealed record SessionTimerRecord(string TimerId, SessionTimerRecordStatus Status, SessionTimerState? State);

/// <summary>What a caller sees for one timer.</summary>
public enum SessionTimerStatusKind
{
    Running,
    Paused,
    Expired,

    /// <summary>A stored row is corrupt or newer; the session must be treated as still protected.</summary>
    Unavailable,
    NotFound
}

public sealed record SessionTimerStatus(
    string TimerId,
    SessionTimerStatusKind Kind,
    TimeSpan? Remaining,
    bool ElapsedUnverified,
    bool ExpiryReported);

public enum SessionTimerCommandResult
{
    Started,
    Extended,
    Paused,
    Resumed,
    Shortened,
    Removed,
    InvalidDuration,
    ConfirmationRequired,
    EarlyExitCheckRequired,
    NotAllowedAtStrict,
    AlreadyExists,
    NotFound,
    NotRunning,
    NotPaused,
    Expired,
    Unavailable
}
