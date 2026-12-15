using FocusManager.Core.Time;

namespace FocusManager.Core.Triggers.Timers;

/// <summary>
/// Timed manual session timers (TRG-001, C1, C2) whose expiry cannot be shortened by changing the
/// wall clock (PROT-010). See "Timed session behavior" in <c>docs/spec/triggers.md</c>.
/// </summary>
/// <remarks>
/// Elapsed time is counted only from monotonic readings that are shown to be continuous: the same boot
/// identifier, or a checkpoint this instance wrote itself. Across a reboot, or without such proof, the
/// downtime counts only between two trusted wall-clock readings; otherwise it is not counted and the
/// timer reports unverified elapsed time. The engine reports expiry through
/// <see cref="ISessionTimerExpiryListener"/> and never ends sessions. Call <see cref="TickAsync"/> on
/// start-up (recovery) and periodically; each call saves a checkpoint for every running timer.
/// </remarks>
public sealed class SessionTimerEngine
{
    public static readonly TimeSpan MinimumDuration = TimeSpan.FromMinutes(1);

    /// <summary>The longest whole timer, extensions included (C2 clarification, 2026-12-14).</summary>
    public static readonly TimeSpan MaximumDuration = TimeSpan.FromDays(7);

    /// <summary>The extensions the UI offers (C2). The engine accepts any valid extension.</summary>
    public static readonly IReadOnlyList<TimeSpan> SuggestedExtensions =
        [TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30)];

    private readonly IProtectedClock _clock;
    private readonly ISessionTimerStore _store;
    private readonly ISessionTimerExpiryListener _listener;
    private readonly SemaphoreSlim _gate = new(1, 1);

    // Monotonic checkpoints this instance saved; a match proves continuity even without a boot identifier.
    // Guarded by _gate.
    private readonly Dictionary<string, TimeSpan> _ownCheckpoints = new(StringComparer.Ordinal);

    // Timers whose expiry report is in progress; keeps overlapping ticks from reporting them twice.
    // Guarded by its own lock, because reports run outside _gate.
    private readonly HashSet<string> _reporting = new(StringComparer.Ordinal);

    public SessionTimerEngine(IProtectedClock clock, ISessionTimerStore store, ISessionTimerExpiryListener listener)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _listener = listener ?? throw new ArgumentNullException(nameof(listener));
    }

    public async Task<SessionTimerCommandResult> StartAsync(
        string timerId,
        TimeSpan duration,
        SessionTimerProtection protection,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(timerId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (await _store.LoadAsync(timerId, cancellationToken) is not null)
            {
                return SessionTimerCommandResult.AlreadyExists;
            }

            if (duration < MinimumDuration || duration > MaximumDuration)
            {
                return SessionTimerCommandResult.InvalidDuration;
            }

            var now = _clock.Read();
            var state = new SessionTimerState
            {
                TimerId = timerId,
                Protection = protection,
                Phase = SessionTimerPhase.Running,
                Duration = duration,
                Consumed = TimeSpan.Zero,
                CheckpointBootId = null,
                CheckpointHasMonotonic = false,
                CheckpointMonotonic = TimeSpan.Zero,
                CheckpointWallClockUtc = default,
                CheckpointWallClockTrusted = false,
                ElapsedUnverified = false,
                ExpiryReported = false
            };

            await SaveAsync(WithCheckpoint(state, now), cancellationToken);
            return SessionTimerCommandResult.Started;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The current status, computed without saving.</summary>
    public async Task<SessionTimerStatus> GetStatusAsync(string timerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(timerId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var record = await _store.LoadAsync(timerId, cancellationToken);
            if (record is null)
            {
                return new SessionTimerStatus(timerId, SessionTimerStatusKind.NotFound, null, false, false);
            }

            if (record.Status != SessionTimerRecordStatus.Valid || record.State is null)
            {
                return new SessionTimerStatus(timerId, SessionTimerStatusKind.Unavailable, null, false, false);
            }

            return ToStatus(Reconcile(record.State, _clock.Read()));
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Brings every readable timer up to date, saves checkpoints and reports each expiry once. Rows
    /// that cannot be read are left unchanged.
    /// </summary>
    /// <remarks>
    /// The listener runs without the engine's lock, so it may call back into the engine (for example to
    /// end the session and remove or query the timer). Another tick that overlaps a report in progress
    /// skips that timer. If the listener throws or is cancelled, the timer stays unreported and the next
    /// tick reports it again.
    /// </remarks>
    public async Task TickAsync(CancellationToken cancellationToken = default)
    {
        var pending = new List<string>();

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = _clock.Read();
            foreach (var record in await _store.LoadAllAsync(cancellationToken))
            {
                if (record.Status != SessionTimerRecordStatus.Valid || record.State is null)
                {
                    continue;
                }

                var state = Reconcile(record.State, now);
                await SaveAsync(state, cancellationToken);

                if (state.Phase == SessionTimerPhase.Expired && !state.ExpiryReported && TryBeginReport(state.TimerId))
                {
                    pending.Add(state.TimerId);
                }
            }
        }
        catch
        {
            EndReports(pending);
            throw;
        }
        finally
        {
            _gate.Release();
        }

        // Expiry is saved above and marked reported below: a crash in between repeats the report, never loses it.
        for (var i = 0; i < pending.Count; i++)
        {
            var timerId = pending[i];
            try
            {
                await _listener.OnTimerExpiredAsync(timerId, cancellationToken);
                await MarkReportedAsync(timerId, cancellationToken);
            }
            catch
            {
                EndReports(pending.Skip(i));
                throw;
            }

            EndReports([timerId]);
        }
    }

    /// <summary>
    /// Marks the expiry as reported, but only if the row still holds that same expired, unreported timer.
    /// A timer the listener removed (or replaced) is not written back.
    /// </summary>
    private async Task MarkReportedAsync(string timerId, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var record = await _store.LoadAsync(timerId, cancellationToken);
            if (record is { Status: SessionTimerRecordStatus.Valid, State: { Phase: SessionTimerPhase.Expired, ExpiryReported: false } stored })
            {
                await SaveAsync(stored with { ExpiryReported = true }, cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool TryBeginReport(string timerId)
    {
        lock (_reporting)
        {
            return _reporting.Add(timerId);
        }
    }

    private void EndReports(IEnumerable<string> timerIds)
    {
        lock (_reporting)
        {
            foreach (var timerId in timerIds)
            {
                _reporting.Remove(timerId);
            }
        }
    }

    /// <param name="confirmed">The user explicitly confirmed; required above normal protection (C2).</param>
    public Task<SessionTimerCommandResult> ExtendAsync(
        string timerId,
        TimeSpan by,
        bool confirmed,
        CancellationToken cancellationToken = default)
    {
        return ChangeAsync(timerId, cancellationToken, state =>
        {
            if (state.Phase == SessionTimerPhase.Expired)
            {
                return (SessionTimerCommandResult.Expired, null);
            }

            // The whole duration, including extensions, stays within 7 days; elapsed time frees nothing (C2).
            // Comparing against the room left avoids TimeSpan overflow for very large values.
            if (by <= TimeSpan.Zero || by > MaximumDuration - state.Duration)
            {
                return (SessionTimerCommandResult.InvalidDuration, null);
            }

            if (state.Protection != SessionTimerProtection.Normal && !confirmed)
            {
                return (SessionTimerCommandResult.ConfirmationRequired, null);
            }

            return (SessionTimerCommandResult.Extended, state with { Duration = state.Duration + by });
        });
    }

    /// <param name="earlyExitCheckPassed">The level's early-exit check passed; not needed at normal.</param>
    public Task<SessionTimerCommandResult> ShortenAsync(
        string timerId,
        TimeSpan by,
        bool earlyExitCheckPassed,
        CancellationToken cancellationToken = default)
    {
        return ChangeAsync(timerId, cancellationToken, state =>
        {
            if (state.Phase == SessionTimerPhase.Expired)
            {
                return (SessionTimerCommandResult.Expired, null);
            }

            if (DenyWithoutEarlyExit(state, earlyExitCheckPassed) is { } denied)
            {
                return (denied, null);
            }

            if (by <= TimeSpan.Zero || by > Remaining(state) - MinimumDuration)
            {
                return (SessionTimerCommandResult.InvalidDuration, null);
            }

            return (SessionTimerCommandResult.Shortened, state with { Duration = state.Duration - by });
        });
    }

    public Task<SessionTimerCommandResult> PauseAsync(
        string timerId,
        bool earlyExitCheckPassed,
        CancellationToken cancellationToken = default)
    {
        return ChangeAsync(timerId, cancellationToken, state =>
        {
            if (state.Phase == SessionTimerPhase.Expired)
            {
                return (SessionTimerCommandResult.Expired, null);
            }

            if (DenyWithoutEarlyExit(state, earlyExitCheckPassed) is { } denied)
            {
                return (denied, null);
            }

            if (state.Phase != SessionTimerPhase.Running)
            {
                return (SessionTimerCommandResult.NotRunning, null);
            }

            return (SessionTimerCommandResult.Paused, state with { Phase = SessionTimerPhase.Paused });
        });
    }

    public Task<SessionTimerCommandResult> ResumeAsync(string timerId, CancellationToken cancellationToken = default)
    {
        return ChangeAsync(timerId, cancellationToken, state =>
        {
            if (state.Phase == SessionTimerPhase.Expired)
            {
                return (SessionTimerCommandResult.Expired, null);
            }

            if (state.Phase != SessionTimerPhase.Paused)
            {
                return (SessionTimerCommandResult.NotPaused, null);
            }

            return (SessionTimerCommandResult.Resumed, state with { Phase = SessionTimerPhase.Running });
        });
    }

    /// <summary>Deletes the timer after its session ended, including an unreadable row.</summary>
    public async Task<SessionTimerCommandResult> RemoveAsync(string timerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(timerId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            _ownCheckpoints.Remove(timerId);
            return await _store.DeleteAsync(timerId, cancellationToken)
                ? SessionTimerCommandResult.Removed
                : SessionTimerCommandResult.NotFound;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<SessionTimerCommandResult> ChangeAsync(
        string timerId,
        CancellationToken cancellationToken,
        Func<SessionTimerState, (SessionTimerCommandResult Result, SessionTimerState? Changed)> change)
    {
        ArgumentException.ThrowIfNullOrEmpty(timerId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var record = await _store.LoadAsync(timerId, cancellationToken);
            if (record is null)
            {
                return SessionTimerCommandResult.NotFound;
            }

            if (record.Status != SessionTimerRecordStatus.Valid || record.State is null)
            {
                return SessionTimerCommandResult.Unavailable;
            }

            // Elapsed time up to now is counted under the old settings first. A timer that has just
            // expired is saved as expired, and the next tick reports it.
            var current = Reconcile(record.State, _clock.Read());
            var (result, changed) = change(current);
            await SaveAsync(changed ?? current, cancellationToken);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static SessionTimerCommandResult? DenyWithoutEarlyExit(SessionTimerState state, bool earlyExitCheckPassed)
    {
        return state.Protection switch
        {
            SessionTimerProtection.Strict => SessionTimerCommandResult.NotAllowedAtStrict,
            SessionTimerProtection.Normal => null,
            _ => earlyExitCheckPassed ? null : SessionTimerCommandResult.EarlyExitCheckRequired
        };
    }

    private async Task SaveAsync(SessionTimerState state, CancellationToken cancellationToken)
    {
        await _store.SaveAsync(state, cancellationToken);
        if (state.CheckpointHasMonotonic)
        {
            _ownCheckpoints[state.TimerId] = state.CheckpointMonotonic;
        }
        else
        {
            _ownCheckpoints.Remove(state.TimerId);
        }
    }

    /// <summary>Counts verified elapsed time since the checkpoint and moves the checkpoint to now.</summary>
    private SessionTimerState Reconcile(SessionTimerState state, ProtectedTimeReading now)
    {
        if (state.Phase != SessionTimerPhase.Running)
        {
            // Paused and expired timers consume nothing; the checkpoint only moves forward.
            return WithCheckpoint(state, now);
        }

        var hasMonotonic = now.Sources.HasFlag(ProtectedTimeSources.Monotonic);
        var continuous = hasMonotonic && state.CheckpointHasMonotonic && (
            (now.HasBootId && state.CheckpointBootId == now.BootId)
            || (_ownCheckpoints.TryGetValue(state.TimerId, out var own) && own == state.CheckpointMonotonic));

        TimeSpan credit;
        var unverified = state.ElapsedUnverified;
        if (continuous && now.Monotonic >= state.CheckpointMonotonic)
        {
            credit = SaturatingDifference(now.Monotonic, state.CheckpointMonotonic);
        }
        else if (!continuous && state.CheckpointWallClockTrusted && now.HasTrustedWallClock)
        {
            var difference = now.WallClockUtc - state.CheckpointWallClockUtc;
            credit = difference > TimeSpan.Zero ? difference : TimeSpan.Zero;
        }
        else
        {
            // Unverifiable elapsed time, or a monotonic value that went backward: keep the remaining duration.
            credit = TimeSpan.Zero;
            unverified = true;
        }

        // Compare against the time left before adding, so an extreme credit expires the timer
        // instead of overflowing TimeSpan.
        var expired = credit >= Remaining(state);
        return WithCheckpoint(
            state with
            {
                Consumed = expired ? state.Duration : state.Consumed + credit,
                Phase = expired ? SessionTimerPhase.Expired : SessionTimerPhase.Running,
                ElapsedUnverified = unverified
            },
            now);
    }

    /// <summary><paramref name="later"/> minus <paramref name="earlier"/>, capped at <see cref="TimeSpan.MaxValue"/>.</summary>
    private static TimeSpan SaturatingDifference(TimeSpan later, TimeSpan earlier)
    {
        return earlier < TimeSpan.Zero && later.Ticks > long.MaxValue + earlier.Ticks
            ? TimeSpan.MaxValue
            : later - earlier;
    }

    private static SessionTimerState WithCheckpoint(SessionTimerState state, ProtectedTimeReading now)
    {
        var hasMonotonic = now.Sources.HasFlag(ProtectedTimeSources.Monotonic);
        return state with
        {
            CheckpointBootId = now.HasBootId ? now.BootId : null,
            CheckpointHasMonotonic = hasMonotonic,
            CheckpointMonotonic = hasMonotonic ? now.Monotonic : TimeSpan.Zero,
            CheckpointWallClockUtc = now.WallClockUtc,
            CheckpointWallClockTrusted = now.HasTrustedWallClock
        };
    }

    private static TimeSpan Remaining(SessionTimerState state) => state.Duration - state.Consumed;

    private static SessionTimerStatus ToStatus(SessionTimerState state)
    {
        var kind = state.Phase switch
        {
            SessionTimerPhase.Running => SessionTimerStatusKind.Running,
            SessionTimerPhase.Paused => SessionTimerStatusKind.Paused,
            _ => SessionTimerStatusKind.Expired
        };

        return new SessionTimerStatus(state.TimerId, kind, Remaining(state), state.ElapsedUnverified, state.ExpiryReported);
    }
}
