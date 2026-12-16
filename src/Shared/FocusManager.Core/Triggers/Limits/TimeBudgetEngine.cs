using System.Collections.Concurrent;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>
/// The daily time-budget engine (TRG-003, C7, C9, C10). It drains foreground intervals from <see cref="IUsageEventPort"/>,
/// measures them with protected-clock monotonic durations, charges them to device dates and reports exhaustion.
/// See "Daily time budgets and launch limits (T090)" in <c>docs/spec/triggers.md</c>.
/// </summary>
/// <remarks>
/// Call <see cref="TickAsync"/> periodically and on start-up. Intervals that cannot be measured (different boot, or a
/// monotonic reading that decreases) count nothing. Overlapping intervals count once, also when they arrive in different
/// ticks, after a restart or after a reboot: the charged spans are stored with the counters. Every interval drained from the
/// port is kept for its limit until a tick has stored it, so a storage failure (an exception, or a stored row that cannot be
/// read, which reports <see cref="TimeBudgetState.Unavailable"/>) loses nothing and the next tick applies the intervals
/// exactly once. Stored counters are never reset. Counters, charged spans and the decision are read and written in one
/// atomic step of the store, so two handles on the same database cannot lose each other's usage.
/// </remarks>
public sealed class TimeBudgetEngine
{
    private readonly IProtectedClock _clock;
    private readonly ITimeZoneProvider _zones;
    private readonly IUsageEventPort _port;
    private readonly ILimitLedgerStore _store;
    private readonly HashSet<LimitTargetKind> _supported;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>
    /// Charged spans whose device date is older than this many days before today are dropped from the stored coverage.
    /// Usage that is delivered later than that is charged to its own (past) date and is not matched against them.
    /// </summary>
    private const int CoverageRetentionDays = 2;

    // Intervals drained from the port that no tick has stored yet, per limit. Guarded by _gate.
    private readonly Dictionary<string, List<UsageInterval>> _retained = new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, TimeBudgetStatus> _statuses = new(StringComparer.Ordinal);

    /// <param name="supportedKinds">The kinds the running platform can measure; the platform decides, not shared code.</param>
    public TimeBudgetEngine(
        IProtectedClock clock,
        ITimeZoneProvider zones,
        IUsageEventPort port,
        ILimitLedgerStore store,
        IEnumerable<LimitTargetKind> supportedKinds)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _zones = zones ?? throw new ArgumentNullException(nameof(zones));
        _port = port ?? throw new ArgumentNullException(nameof(port));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _supported = supportedKinds?.ToHashSet() ?? throw new ArgumentNullException(nameof(supportedKinds));
    }

    /// <summary>The status computed by the last tick, for the synchronous activation source; <see langword="null"/> before the first tick.</summary>
    public TimeBudgetStatus? GetCachedStatus(string limitId) =>
        _statuses.TryGetValue(limitId, out var status) ? status : null;

    /// <summary>Drains the port, charges the intervals of each limit and returns the status of each limit.</summary>
    public async Task<IReadOnlyList<TimeBudgetStatus>> TickAsync(IReadOnlyList<TimeBudgetLimit> limits, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limits);
        ValidateLimits(limits);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var drained = await _port.DrainAsync(cancellationToken);

            // Keep every drained interval for its limit before anything that can fail, so a failure loses nothing.
            var activeIds = limits.Select(l => l.LimitId).ToHashSet(StringComparer.Ordinal);
            foreach (var stale in _retained.Keys.Where(id => !activeIds.Contains(id)).ToList())
            {
                _retained.Remove(stale);
            }

            foreach (var limit in limits)
            {
                if (!_supported.Contains(limit.Kind))
                {
                    _retained.Remove(limit.LimitId);
                    continue;
                }

                var members = limit.TargetIds.ToHashSet(StringComparer.Ordinal);
                var arrived = drained.Where(i => members.Contains(i.TargetId)).ToList();
                if (arrived.Count == 0)
                {
                    continue;
                }

                if (!_retained.TryGetValue(limit.LimitId, out var kept))
                {
                    kept = [];
                    _retained[limit.LimitId] = kept;
                }

                kept.AddRange(arrived);
            }

            var now = _clock.Read();
            var calendar = new TimeZoneDeviceCalendar(_zones.Current);
            var today = calendar.GetLocalDate(now.WallClockUtc);
            var statuses = new List<TimeBudgetStatus>(limits.Count);

            foreach (var limit in limits)
            {
                cancellationToken.ThrowIfCancellationRequested();
                TimeBudgetStatus status;

                if (!_supported.Contains(limit.Kind))
                {
                    status = new TimeBudgetStatus(limit.LimitId, limit.ProfileId, TimeBudgetState.Unsupported, today, TimeSpan.Zero, limit.Allowance);
                }
                else
                {
                    IReadOnlyList<UsageInterval> pending = _retained.TryGetValue(limit.LimitId, out var kept) ? kept.ToList() : [];

                    // An exception leaves the intervals retained; the next tick applies them.
                    var (result, applied) = await ApplyAsync(limit, pending, calendar, today, cancellationToken);
                    status = result;
                    if (applied)
                    {
                        _retained.Remove(limit.LimitId);
                    }
                }

                _statuses[limit.LimitId] = status;
                statuses.Add(status);
            }

            return statuses;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Removes a limit's stored counters and cached status (the limit is deleted).</summary>
    public async Task RemoveLimitAsync(string limitId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(limitId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            _retained.Remove(limitId);
            _statuses.TryRemove(limitId, out _);
            await _store.DeleteLimitAsync(limitId, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<(TimeBudgetStatus Status, bool Applied)> ApplyAsync(
        TimeBudgetLimit limit,
        IReadOnlyList<UsageInterval> intervals,
        IDeviceCalendar calendar,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var unavailable = new TimeBudgetStatus(limit.LimitId, limit.ProfileId, TimeBudgetState.Unavailable, today, TimeSpan.Zero, limit.Allowance);

        // One atomic step: read the counters and the charged spans, decide, write, read the status. Nothing is written
        // unless every row it needs was readable.
        return await _store.ExecuteAsync(
            transaction =>
            {
                var charges = new Dictionary<DateOnly, TimeSpan>();
                IReadOnlyList<LimitCoverageSegment>? newCoverage = null;

                if (intervals.Count > 0)
                {
                    var coverageRead = transaction.ReadCoverage(limit.LimitId);
                    if (!IsReadable(coverageRead.Status))
                    {
                        return (unavailable, false);
                    }

                    var added = UsageCoverage.Add(intervals, coverageRead.Segments);
                    foreach (var part in added.NewParts)
                    {
                        foreach (var (date, span) in DailyPeriod.Split(calendar, part.Start.WallClockUtc, part.End.WallClockUtc, part.Measured))
                        {
                            charges[date] = charges.GetValueOrDefault(date) + span;
                        }
                    }

                    var kept = added.Coverage.Where(s => calendar.GetLocalDate(s.End.WallClockUtc) >= today.AddDays(-CoverageRetentionDays)).ToList();
                    if (added.NewParts.Count > 0 || kept.Count != added.Coverage.Count)
                    {
                        newCoverage = kept;
                    }
                }

                var values = new Dictionary<DateOnly, long>();
                foreach (var (date, span) in charges.Where(c => c.Value > TimeSpan.Zero))
                {
                    var read = transaction.ReadCounter(new LimitCounterKey(limit.LimitId, date, LimitCounter.UsageTicks));
                    if (!IsReadable(read.Status))
                    {
                        return (unavailable, false);
                    }

                    values[date] = read.Value + span.Ticks;
                }

                foreach (var (date, value) in values)
                {
                    transaction.WriteCounter(new LimitCounterKey(limit.LimitId, date, LimitCounter.UsageTicks), value);
                }

                if (newCoverage is not null)
                {
                    transaction.WriteCoverage(limit.LimitId, newCoverage);
                }

                // The intervals are stored by now, so they are not retained even when today's row cannot be read.
                long consumedTicks;
                if (values.TryGetValue(today, out var written))
                {
                    consumedTicks = written;
                }
                else
                {
                    var current = transaction.ReadCounter(new LimitCounterKey(limit.LimitId, today, LimitCounter.UsageTicks));
                    if (!IsReadable(current.Status))
                    {
                        return (unavailable, true);
                    }

                    consumedTicks = current.Value;
                }

                var consumed = TimeSpan.FromTicks(consumedTicks);
                var state = consumed >= limit.Allowance ? TimeBudgetState.Exhausted : TimeBudgetState.Running;
                return (new TimeBudgetStatus(limit.LimitId, limit.ProfileId, state, today, consumed, limit.Allowance), true);
            },
            cancellationToken);
    }

    private static bool IsReadable(LimitRowStatus status) => status is LimitRowStatus.Missing or LimitRowStatus.Valid;

    private static void ValidateLimits(IReadOnlyList<TimeBudgetLimit> limits)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var limit in limits)
        {
            ArgumentException.ThrowIfNullOrEmpty(limit.LimitId);
            ArgumentException.ThrowIfNullOrEmpty(limit.ProfileId);
            ArgumentNullException.ThrowIfNull(limit.TargetIds);
            if (limit.Allowance <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(limits), limit.Allowance, "A daily time allowance must be greater than zero.");
            }

            if (!ids.Add(limit.LimitId))
            {
                throw new ArgumentException($"Duplicate limit identifier '{limit.LimitId}'.", nameof(limits));
            }
        }
    }
}
