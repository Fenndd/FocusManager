namespace FocusManager.Core.Triggers.Abstractions;

/// <summary>One activation reason held by a session.</summary>
public sealed record SessionReason(string SourceId, TriggerKind Kind, string? OccurrenceId, TimeSpan? ProtectedRemaining);

/// <summary>A request to start the session of a profile.</summary>
/// <param name="ProfileId">The profile.</param>
/// <param name="SessionId">Chosen by the combiner and kept while the session lasts.</param>
/// <param name="TriggerKind">The kind of the reason that started the session (ActiveLocalSession.triggerKind).</param>
/// <param name="Reasons">All active reasons at the start, in a fixed order.</param>
/// <param name="ProtectedRemaining">
/// The longest protected remaining duration among the reasons, or <see langword="null"/> when at least one
/// reason has no end it controls. This is the duration the platform counts with the protected clock (PROT-010).
/// </param>
public sealed record SessionStartRequest(
    string ProfileId,
    string SessionId,
    TriggerKind TriggerKind,
    IReadOnlyList<SessionReason> Reasons,
    TimeSpan? ProtectedRemaining);

public enum SessionEndReason
{
    /// <summary>No activation reason remains (TRG-006).</summary>
    AllReasonsCleared,

    /// <summary>The user ended the session after the applicable early-exit check (C5).</summary>
    EndedByUser
}

public sealed record SessionEndRequest(string ProfileId, string SessionId, SessionEndReason Reason);

/// <summary>
/// The port through which the combiner starts and ends sessions. The platform runtime implements it over its
/// session controller (T091, T093). Calls for one combiner never overlap, and implementations must not call
/// back into the combiner before returning.
/// </summary>
public interface ISessionActivator
{
    Task StartAsync(SessionStartRequest request, CancellationToken cancellationToken = default);

    Task EndAsync(SessionEndRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// The device time zone (C3). It returns the zone that applies at the time of the call, so a change of the
/// device zone is picked up by the next evaluation. Platform adapters update it (T091, T093).
/// </summary>
public interface ITimeZoneProvider
{
    TimeZoneInfo Current { get; }
}

/// <summary>A provider that reads the BCL local zone on every call.</summary>
public sealed class LocalTimeZoneProvider : ITimeZoneProvider
{
    public TimeZoneInfo Current => TimeZoneInfo.Local;
}
