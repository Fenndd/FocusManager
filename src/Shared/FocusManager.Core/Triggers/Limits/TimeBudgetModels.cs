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
/// <param name="LimitId">Stable identifier; consumption is kept per identifier, so edits keep it (C10).</param>
/// <param name="ProfileId">The profile the limit belongs to.</param>
/// <param name="Kind">The target kind. Unsupported kinds are reported, not measured.</param>
/// <param name="TargetIds">The member target identifiers.</param>
/// <param name="Allowance">The daily allowance, greater than zero.</param>
public sealed record TimeBudgetLimit(
    string LimitId,
    string ProfileId,
    LimitTargetKind Kind,
    IReadOnlyList<string> TargetIds,
    TimeSpan Allowance);

/// <summary>
/// One foreground interval reported by the usage-event port. The interval is measured by the monotonic readings of
/// its start and end, and only when both readings come from the same boot.
/// </summary>
public sealed record UsageInterval(string TargetId, ProtectedTimeReading Start, ProtectedTimeReading End);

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
    TimeSpan Allowance)
{
    public TimeSpan Remaining => Allowance > Consumed ? Allowance - Consumed : TimeSpan.Zero;
}
