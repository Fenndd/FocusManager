using System.Globalization;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>A scoped target-only report; it never asks the profile session combiner to start anything.</summary>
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
            { State: TimeBudgetState.Exhausted, Targets: { Count: > 0 } targets } when status.ProfileId == ProfileId =>
                new(SourceId, Kind, ProfileId, ActivationState.Active, ActivationReasonCode.TimeLimitExhausted,
                    status.DeviceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Effect: ActivationEffect.TargetBlock,
                    BlockedTargets: targets),
            { State: TimeBudgetState.Running } when status.ProfileId == ProfileId =>
                new(SourceId, Kind, ProfileId, ActivationState.Inactive, Effect: ActivationEffect.TargetBlock),
            _ => new(SourceId, Kind, ProfileId, ActivationState.Unavailable, Effect: ActivationEffect.TargetBlock)
        };
    }
}

/// <summary>A scoped application-only report while the target's launch limit is reached.</summary>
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
            { State: LaunchLimitState.Reached, Target: { } target } when status.ProfileId == ProfileId =>
                new(SourceId, Kind, ProfileId, ActivationState.Active, ActivationReasonCode.LaunchLimitReached,
                    status.DeviceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Effect: ActivationEffect.TargetBlock,
                    BlockedTargets: [target]),
            { State: LaunchLimitState.Open } when status.ProfileId == ProfileId =>
                new(SourceId, Kind, ProfileId, ActivationState.Inactive, Effect: ActivationEffect.TargetBlock),
            _ => new(SourceId, Kind, ProfileId, ActivationState.Unavailable, Effect: ActivationEffect.TargetBlock)
        };
    }
}
