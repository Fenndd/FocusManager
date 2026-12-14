namespace FocusManager.Core.Triggers.Timers;

/// <summary>Durable local storage of timer state (T088). Implementations never synchronize it.</summary>
public interface ISessionTimerStore
{
    Task<IReadOnlyList<SessionTimerRecord>> LoadAllAsync(CancellationToken cancellationToken = default);

    Task<SessionTimerRecord?> LoadAsync(string timerId, CancellationToken cancellationToken = default);

    /// <summary>Inserts or replaces the state of a timer.</summary>
    Task SaveAsync(SessionTimerState state, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string timerId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Receives timer expiry. The engine does not end sessions itself. A report repeats only after a crash
/// between reporting and saving, so implementations must be idempotent per timer.
/// </summary>
public interface ISessionTimerExpiryListener
{
    Task OnTimerExpiredAsync(string timerId, CancellationToken cancellationToken = default);
}
