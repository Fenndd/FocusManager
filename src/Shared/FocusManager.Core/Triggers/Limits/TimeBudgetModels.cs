using FocusManager.Core.Time;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>The target kinds a daily limit can apply to (TRG-003).</summary>
public enum LimitTargetKind
{
    App,
    Website,
    Group
}

/// <summary>
/// A daily time budget (TRG-003, C7). A group limit charges the union of its members' usage (pooled usage).
/// </summary>
/// <param name="LimitId">Stable configuration identifier; consumption is keyed to the targets, not this ID.</param>
/// <param name="ProfileId">The profile the limit belongs to.</param>
/// <param name="Kind">The target kind. Unsupported kinds are reported, not measured.</param>
/// <param name="TargetIds">The member target identifiers.</param>
/// <param name="Allowance">The daily allowance, greater than zero.</param>
/// <param name="TypedTargets">Canonical constituent app/website keys. Groups may mix both kinds.</param>
public sealed record TimeBudgetLimit(
    string LimitId,
    string ProfileId,
    LimitTargetKind Kind,
    IReadOnlyList<string> TargetIds,
    TimeSpan Allowance,
    IReadOnlyList<LimitTarget>? TypedTargets = null)
{
    public IReadOnlyList<LimitTarget> Members => TypedTargets
        ?? [.. TargetIds.Select(id => new LimitTarget(Kind == LimitTargetKind.Website ? Kind : LimitTargetKind.App, id))];
}

/// <summary>
/// One foreground interval reported by the usage-event port. The interval is measured by the monotonic readings of
/// its start and end, and only when both readings come from the same boot.
/// </summary>
public sealed record UsageInterval(
    LimitTarget Target, ProtectedTimeReading Start, ProtectedTimeReading End, TimeZoneInfo DeviceZone)
{
    // Convenience for synthetic UTC application observations. Adapters supply the capture zone and typed identity.
    public UsageInterval(string targetId, ProtectedTimeReading start, ProtectedTimeReading end)
        : this(LimitTarget.App(targetId), start, end, TimeZoneInfo.Utc)
    {
    }

    public string TargetId => Target.Id;
}

/// <summary>The usage-event port: each interval is returned once, from the platform adapter (T091, T093, T094).</summary>
public interface IUsageEventPort
{
    Task<IReadOnlyList<UsageInterval>> DrainAsync(CancellationToken cancellationToken = default);
}

/// <summary>The state of one time budget on its device date.</summary>
public enum TimeBudgetState
{
    /// <summary>Consumption is below the allowance.</summary>
    Running,

    /// <summary>Consumption reached the allowance; the target is blocked until the device date changes (C7).</summary>
    Exhausted,

    /// <summary>The platform cannot measure the target kind; nothing accumulates.</summary>
    Unsupported,

    /// <summary>A stored row needed for the decision cannot be read; neither exhausted nor clear.</summary>
    Unavailable
}

/// <summary>Status of one time budget on the current device date.</summary>
public sealed record TimeBudgetStatus(
    string LimitId,
    string ProfileId,
    TimeBudgetState State,
    DateOnly DeviceDate,
    TimeSpan Consumed,
    TimeSpan Allowance,
    IReadOnlyList<LimitTarget>? Targets = null)
{
    public TimeSpan Remaining => Allowance > Consumed ? Allowance - Consumed : TimeSpan.Zero;
}
