using FocusManager.Core.Protection.Challenges;

namespace FocusManager.Core.Protection.Emergency;

public enum EmergencyExitState
{
    Idle,
    Waiting,
    Granted,
    Cancelled,
    Denied
}

public enum EmergencyExitDenialReason
{
    None,
    NotStrictSession,
    Disabled,
    InvalidConfiguration,
    AllowanceExhausted,
    CalendarUnavailable
}

/// <summary>
/// Authorization to end only the requesting strict session (SM-004, B6).
/// Contains no information about other active sessions; hosts remove only <see cref="SessionId"/>'s restrictions,
/// including any enabled optional restrictions such as <see cref="ReleaseAccountSwitchRestriction"/> (PROT-012, L1).
/// </summary>
public sealed record EmergencyExitGrant(
    string SessionId,
    bool ReleaseOtherSessionRestrictions,
    bool ReleaseAccountSwitchRestriction,
    DateOnly GrantedOnDeviceDate);

public sealed record EmergencyExitStatus(
    string SessionId,
    EmergencyExitState State,
    EmergencyExitDenialReason DenialReason,
    VisibleWaitProgress Wait,
    EmergencyExitAllowanceStatus? Allowance,
    EmergencyExitGrant? Grant,
    bool StateLost,
    bool TimeUnverified);
