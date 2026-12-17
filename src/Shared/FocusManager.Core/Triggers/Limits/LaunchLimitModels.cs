using FocusManager.Core.Time;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>What the platform reports about one launch of an application (C8).</summary>
public enum LaunchEventKind
{
    /// <summary>A deliberate main-window open or Android foreground entry; the only kind that counts.</summary>
    DeliberateOpen,

    /// <summary>A helper process; ignored (C8).</summary>
    HelperProcess,

    /// <summary>A technical restart such as a crash recovery or an update restart; ignored (C8).</summary>
    TechnicalRestart
}

/// <summary>
/// A launch intent with its capture-time device date. Every distinct deliberate attempt has a new ID;
/// a retry of the same captured attempt must retain its ID and date. TargetAlreadyBlocked carries a
/// known target-only decision (for example an exhausted group budget), not a whole-profile block.
/// </summary>
public sealed record LaunchEvent(
    string TargetId, LaunchEventKind Kind, ProtectedTimeReading At, Guid EventId, DateOnly DeviceDate, bool TargetAlreadyBlocked = false)
{
    // Convenience for synthetic UTC application events. Adapters provide their captured date explicitly.
    public LaunchEvent(string targetId, LaunchEventKind kind, ProtectedTimeReading at)
        : this(targetId, kind, at, Guid.NewGuid(), DateOnly.FromDateTime(at.WallClockUtc.UtcDateTime))
    {
    }

    public LimitTarget Target => LimitTarget.App(TargetId);
}

/// <summary>The launch-event port: each event is returned once, from the platform adapter (T091, T093, T094).</summary>
public interface ILaunchEventPort
{
    Task<IReadOnlyList<LaunchEvent>> DrainAsync(CancellationToken cancellationToken = default);
}

/// <summary>A daily launch limit for one application (TRG-004).</summary>
/// <param name="LimitId">Stable configuration identifier; counts are keyed by application and date.</param>
/// <param name="ProfileId">The profile the limit belongs to.</param>
/// <param name="TargetId">The application identifier.</param>
/// <param name="MaxLaunchesPerDay">N: launch N is allowed and launch N+1 is denied (C8). Must be at least 1.</param>
public sealed record LaunchLimit(string LimitId, string ProfileId, string TargetId, int MaxLaunchesPerDay);

/// <summary>The outcome of one launch event for one limit.</summary>
public enum LaunchOutcome
{
    /// <summary>The event is not a deliberate open, so it has no effect.</summary>
    Ignored,

    /// <summary>Launch N or earlier of the device date; counted.</summary>
    Counted,

    /// <summary>Launch N+1 or later; recorded as a denied attempt, not as a launch.</summary>
    Denied,

    /// <summary>A stored row needed for the decision cannot be read; the event is retained for the next tick.</summary>
    Unavailable
}

/// <summary>An outcome for one event and one limit.</summary>
public sealed record LaunchEventResult(LaunchEvent Event, string? LimitId, LaunchOutcome Outcome, bool IsRedelivery = false);

/// <summary>The state of one launch limit on its device date.</summary>
public enum LaunchLimitState
{
    /// <summary>Fewer than N launches; further launches are allowed.</summary>
    Open,

    /// <summary>N launches counted; further launch attempts are blocked until the device date changes.</summary>
    Reached,

    /// <summary>A stored row cannot be read; neither reached nor open.</summary>
    Unavailable
}

/// <summary>Status of one launch limit on the current device date.</summary>
public sealed record LaunchLimitStatus(
    string LimitId,
    string ProfileId,
    LaunchLimitState State,
    DateOnly DeviceDate,
    int Launches,
    int DeniedAttempts,
    int MaxLaunchesPerDay,
    LimitTarget? Target = null);

/// <summary>The result of one tick of the launch-limit engine.</summary>
public sealed record LaunchTickResult(
    IReadOnlyList<LaunchEventResult> Results,
    IReadOnlyList<LaunchLimitStatus> Statuses);
