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

        switch (observation)
        {
            case WifiObservation.Unavailable unavailable:
                return Unavailable(state, ReasonFor(unavailable.Cause));

            case WifiObservation.Connected { Ssid: null or "" }:
                return Unavailable(state, ActivationReasonCode.NetworkNameUnreadable);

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

    private static WifiEvaluation Unavailable(WifiMatchState state, ActivationReasonCode reason)
    {
        // Unobserved time is neither a match nor a departure; the grace period starts again at the next
        // observation that shows the network is no longer matched.
        var next = state with { LossStartedAt = null };
        return new WifiEvaluation(
            next,
            ActivationState.Unavailable,
            reason,
            state.InConnection ? Occurrence(state.Epoch) : null,
            null);
    }

    private static WifiEvaluation NotMatching(WifiMatchState state, TimeSpan grace, TimeSpan at)
    {
        if (!state.InConnection)
        {
            return new WifiEvaluation(state with { LossStartedAt = null }, ActivationState.Inactive, ActivationReasonCode.NetworkNotMatching, null, null);
        }

        var lossStartedAt = state.LossStartedAt ?? at;
        var elapsed = at > lossStartedAt ? at - lossStartedAt : TimeSpan.Zero;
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
            state with { InConnection = false, LossStartedAt = null },
            ActivationState.Inactive,
            ActivationReasonCode.NetworkNotMatching,
            null,
            null);
    }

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
