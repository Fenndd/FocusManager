namespace FocusManager.Core.Protection.Levels;

/// <summary>An action on a protected session or its profile that the level may gate (PROT-001, PROT-004, C2).</summary>
public enum ProtectionAction
{
    /// <summary>End the session before its scheduled end.</summary>
    EndSession,

    /// <summary>Pause the session timer.</summary>
    PauseSession,

    /// <summary>Shorten the session timer.</summary>
    ShortenSession,

    /// <summary>Extend the session timer (including the +5, +15 and +30 minute offers).</summary>
    ExtendSession,

    /// <summary>A controlled stop of the agent service while the session is active (PROT-001, A5).</summary>
    ControlledServiceStop,

    /// <summary>Any change to the profile of an active session: edit, strengthening, deletion, remote replacement (B1).</summary>
    EditActiveProfile
}

/// <summary>The check an allowed-with-check action needs before it proceeds.</summary>
public enum RequiredCheck
{
    None,

    /// <summary>The user explicitly confirms (C2 extensions of protected sessions).</summary>
    Confirmation,

    /// <summary>The friction challenge of the profile: pause and/or phrase (PROT-002).</summary>
    FrictionChallenge,

    /// <summary>The configured code, or the deliberate recovery route (PROT-003, B4.1).</summary>
    PasswordOrRecovery
}

public enum ProtectionDecisionKind
{
    /// <summary>The action proceeds without a check.</summary>
    Allowed,

    /// <summary>The action proceeds only after <see cref="ProtectionDecision.Check"/> succeeded.</summary>
    CheckRequired,

    /// <summary>The action is refused.</summary>
    Denied
}

public enum DenialReason
{
    None,

    /// <summary>A strict session cannot be ended, paused or shortened early (PROT-004, C2); emergency exit is separate (T097).</summary>
    StrictNoEarlyExit,

    /// <summary>A normal machine-wide service stop is rejected while a strict session is active (A5).</summary>
    StrictBlocksServiceStop,

    /// <summary>The profile of an active session is read-only at every level (B1).</summary>
    ActiveProfileReadOnly,

    /// <summary>A strict session needs a finite deadline (B5).</summary>
    StrictRequiresFiniteDeadline
}

/// <summary>The outcome of a protection decision.</summary>
public readonly record struct ProtectionDecision(ProtectionDecisionKind Kind, RequiredCheck Check, DenialReason Reason)
{
    public bool IsDenied => Kind == ProtectionDecisionKind.Denied;

    public static ProtectionDecision Allow { get; } = new(ProtectionDecisionKind.Allowed, RequiredCheck.None, DenialReason.None);

    public static ProtectionDecision Require(RequiredCheck check) =>
        check == RequiredCheck.None ? Allow : new(ProtectionDecisionKind.CheckRequired, check, DenialReason.None);

    public static ProtectionDecision Deny(DenialReason reason) =>
        new(ProtectionDecisionKind.Denied, RequiredCheck.None, reason);
}

/// <summary>
/// What each protection level requires for each action (T096). Pure functions of their arguments; no clock, no
/// stored state. The session timer rules (range, one-minute floor, seven-day cap) stay in the T088 timer engine.
/// </summary>
public static class ProtectionPolicy
{
    /// <summary>Decides <paramref name="action"/> for a session at <paramref name="level"/>.</summary>
    public static ProtectionDecision Decide(ProtectionLevel level, ProtectionAction action)
    {
        EnsureDefined(level);
        return action switch
        {
            ProtectionAction.EndSession or ProtectionAction.PauseSession or ProtectionAction.ShortenSession => EarlyExit(level),
            ProtectionAction.ExtendSession => level == ProtectionLevel.Normal
                ? ProtectionDecision.Allow
                : ProtectionDecision.Require(RequiredCheck.Confirmation),
            ProtectionAction.ControlledServiceStop => level == ProtectionLevel.Strict
                ? ProtectionDecision.Deny(DenialReason.StrictBlocksServiceStop)
                : EarlyExit(level),
            ProtectionAction.EditActiveProfile => ProtectionDecision.Deny(DenialReason.ActiveProfileReadOnly),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown protection action.")
        };
    }

    /// <summary>
    /// Decides a controlled stop of the agent service while sessions at <paramref name="activeSessionLevels"/> are
    /// active: denied if any is strict (A5); otherwise the early-exit check of every distinct level is needed, in
    /// ascending level order. No active session needs no check.
    /// </summary>
    public static IReadOnlyList<ProtectionDecision> DecideServiceStop(IReadOnlyCollection<ProtectionLevel> activeSessionLevels)
    {
        ArgumentNullException.ThrowIfNull(activeSessionLevels);
        foreach (var level in activeSessionLevels)
        {
            EnsureDefined(level);
        }

        if (activeSessionLevels.Contains(ProtectionLevel.Strict))
        {
            return [ProtectionDecision.Deny(DenialReason.StrictBlocksServiceStop)];
        }

        var decisions = activeSessionLevels
            .Distinct()
            .OrderBy(x => x)
            .Select(x => Decide(x, ProtectionAction.ControlledServiceStop))
            .Where(x => x.Kind != ProtectionDecisionKind.Allowed)
            .ToList();
        return decisions.Count == 0 ? [ProtectionDecision.Allow] : decisions;
    }

    /// <summary>Validates starting a session: a strict session needs a finite deadline (B5).</summary>
    public static ProtectionDecision DecideStart(ProtectionLevel level, bool hasFiniteDeadline)
    {
        EnsureDefined(level);
        return level == ProtectionLevel.Strict && !hasFiniteDeadline
            ? ProtectionDecision.Deny(DenialReason.StrictRequiresFiniteDeadline)
            : ProtectionDecision.Allow;
    }

    private static ProtectionDecision EarlyExit(ProtectionLevel level) => level switch
    {
        ProtectionLevel.Normal => ProtectionDecision.Allow,
        ProtectionLevel.Friction => ProtectionDecision.Require(RequiredCheck.FrictionChallenge),
        ProtectionLevel.Password => ProtectionDecision.Require(RequiredCheck.PasswordOrRecovery),
        _ => ProtectionDecision.Deny(DenialReason.StrictNoEarlyExit)
    };

    private static void EnsureDefined(ProtectionLevel level)
    {
        if (!Enum.IsDefined(level))
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown protection level.");
        }
    }
}
