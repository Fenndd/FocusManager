using FocusManager.Core.Triggers.Limits;

namespace FocusManager.Core.Triggers.Abstractions;

/// <summary>What an activation source currently says about its profile (TRG-006).</summary>
public enum ActivationState
{
    /// <summary>The source's condition holds; the effect identifies what it can activate.</summary>
    Active,

    /// <summary>The source's condition does not hold.</summary>
    Inactive,

    /// <summary>
    /// The condition cannot be observed (missing permission, lost observation). This is neither
    /// active nor inactive; it is never reported as a departure (C11).
    /// </summary>
    Unavailable
}

/// <summary>Why a source reports its state. The names are the identifiers used by the shared vectors.</summary>
public enum ActivationReasonCode
{
    Unspecified,
    ManualSession,
    ScheduleWindowOpen,
    ScheduleClosed,
    ScheduleAlreadyRan,
    NetworkMatched,
    NetworkNotMatching,
    NetworkGraceHold,
    NetworkPermissionMissing,
    NetworkObservationLost,
    NetworkNameUnreadable,
    NetworkNotSupported,
    TimeLimitExhausted,
    LaunchLimitReached,

    /// <summary>A previously confirmed network loss has used up its grace, even though the current observation is unavailable.</summary>
    NetworkGraceExpired
}

public enum ActivationEffect
{
    ProfileSession,
    TargetBlock
}

/// <summary>
/// One report from an activation source about one profile.
/// </summary>
/// <param name="SourceId">Identifies the source within its profile; stable across reports.</param>
/// <param name="Kind">The trigger kind the source implements.</param>
/// <param name="ProfileId">The profile the source belongs to.</param>
/// <param name="State">Active, inactive or unavailable.</param>
/// <param name="Reason">Why the source is in this state.</param>
/// <param name="OccurrenceId">
/// Identifies the occurrence that is active (a schedule window, a Wi-Fi connection) so that an
/// authorized early end can suppress exactly that occurrence (C5). <see langword="null"/> when the
/// source has no occurrences; then only an inactive report lifts a suppression.
/// </param>
/// <param name="ProtectedRemaining">
/// How long the reason can stay active, in protected (user-unadjustable) time (PROT-010);
/// <see langword="null"/> when the reason has no end that the source controls.
/// </param>
public sealed record ActivationReport(
    string SourceId,
    TriggerKind Kind,
    string ProfileId,
    ActivationState State,
    ActivationReasonCode Reason = ActivationReasonCode.Unspecified,
    string? OccurrenceId = null,
    TimeSpan? ProtectedRemaining = null,
    ActivationEffect Effect = ActivationEffect.ProfileSession,
    IReadOnlyList<LimitTarget>? BlockedTargets = null);

/// <summary>
/// An activation source (TRG-006): the schedule, Wi-Fi and, later, limit and geofence adapters implement
/// this contract so that the combiner treats every reason the same way.
/// </summary>
public interface IActivationSource
{
    string SourceId { get; }

    TriggerKind Kind { get; }

    string ProfileId { get; }

    /// <summary>Reads the current state. Sources that depend on time use the protected clock.</summary>
    ActivationReport Evaluate();
}
