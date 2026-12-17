using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Network;

/// <summary>
/// Pure matching of a Wi-Fi trigger (TRG-005, C11): exact network name, optional access-point binding, roaming
/// inside the network, a grace period for lost matches, and unavailable instead of a guess when the
/// connection cannot be observed. The caller supplies time from the protected clock.
/// </summary>
public static class WifiMatcher
{
    public static readonly TimeSpan DefaultGrace = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Applies <paramref name="observation"/> at protected time <paramref name="at"/>. Passing the same
    /// observation again with a later time advances the grace period and changes nothing else.
    /// </summary>
    public static WifiEvaluation Evaluate(WifiTriggerConfig config, WifiMatchState state, WifiObservation observation, TimeSpan at)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(observation);

        var grace = config.Grace ?? DefaultGrace;
        if (state.LossStartedAt is { } lossStartedAt && Elapsed(lossStartedAt, at) >= grace)
        {
            // An observed loss already set a finite bound. Unreadable observations do not
            // stop that clock, and a match observed after expiry will have a new occurrence.
            state = ExpireGrace(state);
        }

        switch (observation)
        {
            case WifiObservation.Unavailable unavailable:
                return Unavailable(state, ReasonFor(unavailable.Cause), grace, at);

            case WifiObservation.Connected { Ssid: null or "" }:
                return Unavailable(state, ActivationReasonCode.NetworkNameUnreadable, grace, at);

            case WifiObservation.Connected connected when config.AccessPointIds is { Count: > 0 }
                && string.Equals(config.Ssid, connected.Ssid, StringComparison.Ordinal)
                && NormalizeAccessPoint(connected.AccessPointId) is null:
                return Unavailable(state, ActivationReasonCode.NetworkObservationLost, grace, at);

            case WifiObservation.Connected connected when Matches(config, connected):
                {
                    var epoch = state.InConnection ? state.Epoch : state.Epoch + 1;
                    var next = new WifiMatchState(true, null, epoch);
                    return new WifiEvaluation(next, ActivationState.Active, ActivationReasonCode.NetworkMatched, Occurrence(epoch), null);
                }

            default:
                return NotMatching(state, grace, at);
        }
    }

    public static string Occurrence(int epoch) => $"wifi-connection-{epoch}";

    private static WifiEvaluation Unavailable(
        WifiMatchState state, ActivationReasonCode reason, TimeSpan grace, TimeSpan at)
    {
        // Lack of observation is not new evidence of departure. Only grace already started
        // by a confirmed non-match has a finite remaining time or can report its expiry.
        return new WifiEvaluation(
            state,
            ActivationState.Unavailable,
            state.GraceExpired ? ActivationReasonCode.NetworkGraceExpired : reason,
            state.InConnection ? Occurrence(state.Epoch) : null,
            state.LossStartedAt is { } started ? grace - Elapsed(started, at) : null);
    }

    private static WifiEvaluation NotMatching(WifiMatchState state, TimeSpan grace, TimeSpan at)
    {
        if (!state.InConnection)
        {
            return new WifiEvaluation(state with { LossStartedAt = null }, ActivationState.Inactive, ActivationReasonCode.NetworkNotMatching, null, null);
        }

        var lossStartedAt = state.LossStartedAt ?? at;
        var elapsed = Elapsed(lossStartedAt, at);
        if (elapsed < grace)
        {
            return new WifiEvaluation(
                state with { LossStartedAt = lossStartedAt },
                ActivationState.Active,
                ActivationReasonCode.NetworkGraceHold,
                Occurrence(state.Epoch),
                grace - elapsed);
        }

        // Confirmed departure: the connection is over, so connecting again is a new occurrence.
        return new WifiEvaluation(
            ExpireGrace(state),
            ActivationState.Inactive,
            ActivationReasonCode.NetworkNotMatching,
            null,
            null);
    }

    private static WifiMatchState ExpireGrace(WifiMatchState state) =>
        state with { InConnection = false, LossStartedAt = null, GraceExpired = true };

    private static TimeSpan Elapsed(TimeSpan since, TimeSpan at) => at > since ? at - since : TimeSpan.Zero;

    private static bool Matches(WifiTriggerConfig config, WifiObservation.Connected connected)
    {
        if (string.IsNullOrEmpty(config.Ssid) || !string.Equals(config.Ssid, connected.Ssid, StringComparison.Ordinal))
        {
            return false;
        }

        if (config.AccessPointIds is not { Count: > 0 } bound)
        {
            return true;
        }

        var observed = NormalizeAccessPoint(connected.AccessPointId);
        return observed is not null && bound.Any(x => NormalizeAccessPoint(x) == observed);
    }

    /// <summary>Hardware addresses compare without case and without the <c>:</c> or <c>-</c> separators.</summary>
    internal static string? NormalizeAccessPoint(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var normalized = id.Replace(":", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal).Trim();
        return normalized.Length == 0 ? null : normalized.ToUpperInvariant();
    }

    private static ActivationReasonCode ReasonFor(WifiUnavailableCause cause) => cause switch
    {
        WifiUnavailableCause.PermissionMissing => ActivationReasonCode.NetworkPermissionMissing,
        WifiUnavailableCause.NotSupported => ActivationReasonCode.NetworkNotSupported,
        _ => ActivationReasonCode.NetworkObservationLost
    };
}
