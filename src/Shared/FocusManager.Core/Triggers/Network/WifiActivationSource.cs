using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Network;

/// <summary>
/// The Wi-Fi source of one trigger (TRG-005). Platform adapters call <see cref="Observe"/> when the connection
/// changes; <see cref="Evaluate"/> advances the grace period from the protected clock. Until the first
/// observation the source reports unavailable.
/// </summary>
public sealed class WifiActivationSource : IActivationSource
{
    private readonly WifiTriggerConfig _config;
    private readonly IProtectedClock _clock;
    private readonly object _lock = new();
    private WifiMatchState _state = WifiMatchState.Initial;
    private WifiObservation _last = new WifiObservation.Unavailable(WifiUnavailableCause.ObservationLost);

    public WifiActivationSource(string sourceId, string profileId, WifiTriggerConfig config, IProtectedClock clock)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceId);
        ArgumentException.ThrowIfNullOrEmpty(profileId);
        SourceId = sourceId;
        ProfileId = profileId;
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public string SourceId { get; }

    public TriggerKind Kind => TriggerKind.NetworkOrLocation;

    public string ProfileId { get; }

    public ActivationReport Observe(WifiObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        lock (_lock)
        {
            _last = observation;
            return EvaluateLocked();
        }
    }

    public ActivationReport Evaluate()
    {
        lock (_lock)
        {
            return EvaluateLocked();
        }
    }

    private ActivationReport EvaluateLocked()
    {
        var result = WifiMatcher.Evaluate(_config, _state, _last, _clock.Read().Monotonic);
        _state = result.State;
        return new ActivationReport(
            SourceId, Kind, ProfileId, result.Activation, result.Reason, result.OccurrenceId, result.GraceRemaining);
    }
}
