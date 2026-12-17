namespace FocusManager.Core.Triggers.Network;

/// <summary>A Wi-Fi trigger (TRG-005, C11).</summary>
/// <param name="Ssid">The network name; compared exactly (ordinal).</param>
/// <param name="AccessPointIds">
/// Optional access-point binding: when not empty, the connected access point must be one of these hardware
/// addresses. Otherwise any access point of the network matches and roaming does not interrupt the match.
/// </param>
/// <param name="Grace">How long a lost match is still held; <see cref="WifiMatcher.DefaultGrace"/> when <see langword="null"/>.</param>
public sealed record WifiTriggerConfig(
    string? Ssid,
    IReadOnlyCollection<string>? AccessPointIds = null,
    TimeSpan? Grace = null);

/// <summary>Confirmed absence of a matching Wi-Fi transport.</summary>
public enum NonWifiTransport
{
    Disconnected,
    EthernetOnly,
    MobileOnly,
    VpnOnly
}

public enum WifiUnavailableCause
{
    /// <summary>The permission or setting needed to read the network is missing.</summary>
    PermissionMissing,

    /// <summary>The observation stopped or failed.</summary>
    ObservationLost,

    /// <summary>The platform cannot provide the information.</summary>
    NotSupported
}

/// <summary>What a platform adapter saw of the device's network connection (T091, T094).</summary>
public abstract record WifiObservation
{
    private WifiObservation()
    {
    }

    /// <summary>The device is connected to a Wi-Fi network.</summary>
    /// <param name="Ssid">The network name; <see langword="null"/> or empty when it cannot be read (for example a hidden network or a missing permission).</param>
    /// <param name="AccessPointId">The connected access point's hardware address, if known.</param>
    public sealed record Connected(string? Ssid, string? AccessPointId = null) : WifiObservation;

    /// <summary>The device is not connected to Wi-Fi: no connection, or only a wired, mobile or VPN connection.</summary>
    public sealed record NotConnected(NonWifiTransport Transport = NonWifiTransport.Disconnected) : WifiObservation;

    /// <summary>The connection could not be observed.</summary>
    public sealed record Unavailable(WifiUnavailableCause Cause) : WifiObservation;
}

/// <summary>The matcher's memory between observations.</summary>
/// <param name="InConnection">A connection to the selected network has been confirmed and not yet left.</param>
/// <param name="LossStartedAt">When the match was lost and the grace period began, if it is running.</param>
/// <param name="Epoch">Counts confirmed connections; identifies the occurrence (C5).</param>
public sealed record WifiMatchState(bool InConnection, TimeSpan? LossStartedAt, int Epoch)
{
    // Keep an expired grace explicit even when the caller misses the first terminal report.
    internal bool GraceExpired { get; init; }

    public static WifiMatchState Initial { get; } = new(false, null, 0);
}

/// <summary>The outcome of one evaluation.</summary>
public sealed record WifiEvaluation(
    WifiMatchState State,
    Abstractions.ActivationState Activation,
    Abstractions.ActivationReasonCode Reason,
    string? OccurrenceId,
    TimeSpan? GraceRemaining);
