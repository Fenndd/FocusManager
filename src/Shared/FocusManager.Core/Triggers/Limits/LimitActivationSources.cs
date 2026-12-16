using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>
/// Reports a daily time budget through the T089 contract (TRG-006). It is <c>Active</c> while the budget is exhausted,
/// <c>Inactive</c> while it is running, and <c>Unavailable</c> when the status cannot be observed. The occurrence is the
/// device date, so an early end suppresses that day only (C5).
/// </summary>
public sealed class TimeBudgetActivationSource(TimeBudgetEngine engine, string limitId, string profileId) : IActivationSource
{
    public string SourceId { get; } = $"time-limit:{limitId}";

    public TriggerKind Kind => TriggerKind.TimeLimit;

    public string ProfileId { get; } = profileId;

    public ActivationReport Evaluate()
    {
        var status = engine.GetCachedStatus(limitId);
        return status switch
        {
            { State: TimeBudgetState.Exhausted } => new ActivationReport(SourceId, Kind, ProfileId, ActivationState.Active, ActivationReasonCode.Unspecified, status.DeviceDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
            { State: TimeBudgetState.Running } => new ActivationReport(SourceId, Kind, ProfileId, ActivationState.Inactive),
            _ => new ActivationReport(SourceId, Kind, ProfileId, ActivationState.Unavailable)
        };
    }
}

/// <summary>
/// Reports a daily launch limit through the T089 contract (TRG-006). It is <c>Active</c> while the limit is reached,
/// <c>Inactive</c> while launches remain, and <c>Unavailable</c> when the status cannot be observed.
/// </summary>
public sealed class LaunchLimitActivationSource(LaunchLimitEngine engine, string limitId, string profileId) : IActivationSource
{
    public string SourceId { get; } = $"launch-limit:{limitId}";

    public TriggerKind Kind => TriggerKind.LaunchLimit;

    public string ProfileId { get; } = profileId;

    public ActivationReport Evaluate()
    {
        var status = engine.GetCachedStatus(limitId);
        return status switch
        {
            { State: LaunchLimitState.Reached } => new ActivationReport(SourceId, Kind, ProfileId, ActivationState.Active, ActivationReasonCode.Unspecified, status.DeviceDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
            { State: LaunchLimitState.Open } => new ActivationReport(SourceId, Kind, ProfileId, ActivationState.Inactive),
            _ => new ActivationReport(SourceId, Kind, ProfileId, ActivationState.Unavailable)
        };
    }
}
