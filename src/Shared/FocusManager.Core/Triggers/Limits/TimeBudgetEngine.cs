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
/// monotonic reading that decreases) count nothing. A limit whose stored row cannot be read keeps its intervals for the
/// next tick and reports <see cref="TimeBudgetState.Unavailable"/>; its stored counters are never reset.
/// </remarks>
public sealed class TimeBudgetEngine
{
    private readonly IProtectedClock _clock;
    private readonly ITimeZoneProvider _zones;
    private readonly IUsageEventPort _port;
    private readonly ILimitLedgerStore _store;
    private readonly HashSet<LimitTargetKind> _supported;
    private readonly SemaphoreSlim _gate = new(1, 1);

    // Intervals of limits whose last tick could not store them. Guarded by _gate.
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
                    _retained.Remove(limit.LimitId);
                    status = new TimeBudgetStatus(limit.LimitId, limit.ProfileId, TimeBudgetState.Unsupported, today, TimeSpan.Zero, limit.Allowance);
                }
                else
                {
                    var members = limit.TargetIds.ToHashSet(StringComparer.Ordinal);
                    var pending = new List<UsageInterval>();
                    if (_retained.TryGetValue(limit.LimitId, out var retained))
                    {
                        pending.AddRange(retained);
                    }

                    pending.AddRange(drained.Where(i => members.Contains(i.TargetId)));
                    var (result, applied) = await ApplyAsync(limit, pending, calendar, today, cancellationToken);
                    status = result;
                    if (!applied)
                    {
                        _retained[limit.LimitId] = pending;
                    }
                    else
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

        var charges = new Dictionary<DateOnly, TimeSpan>();
        foreach (var (start, end) in MergeMeasurable(intervals))
        {
            var measured = end.Monotonic - start.Monotonic;
            foreach (var (date, span) in DailyPeriod.Split(calendar, start.WallClockUtc, end.WallClockUtc, measured))
            {
                charges[date] = charges.GetValueOrDefault(date) + span;
            }
        }

        var counters = new List<LimitCounterValue>();
        foreach (var (date, span) in charges.Where(c => c.Value > TimeSpan.Zero))
        {
            var key = new LimitCounterKey(limit.LimitId, date, LimitCounter.UsageTicks);
            var read = await _store.ReadCounterAsync(key, cancellationToken);
            if (!IsReadable(read.Status))
            {
                return (unavailable, false);
            }

            counters.Add(new LimitCounterValue(key, read.Value + span.Ticks));
        }

        if (counters.Count > 0 && !await _store.CommitAsync(new LimitLedgerCommit(counters, []), cancellationToken))
        {
            return (unavailable, false);
        }

        // The intervals are stored by now, so they are not retained even when today's row cannot be read.
        var current = await _store.ReadCounterAsync(new LimitCounterKey(limit.LimitId, today, LimitCounter.UsageTicks), cancellationToken);
        if (!IsReadable(current.Status))
        {
            return (unavailable, true);
        }

        var consumed = TimeSpan.FromTicks(current.Value);
        var state = consumed >= limit.Allowance ? TimeBudgetState.Exhausted : TimeBudgetState.Running;
        return (new TimeBudgetStatus(limit.LimitId, limit.ProfileId, state, today, consumed, limit.Allowance), true);
    }

    /// <summary>
    /// Unions the measurable intervals of each boot into (start, end) segments. Overlapping intervals count once.
    /// </summary>
    private static List<(ProtectedTimeReading Start, ProtectedTimeReading End)> MergeMeasurable(IEnumerable<UsageInterval> intervals)
    {
        var segments = new List<(ProtectedTimeReading Start, ProtectedTimeReading End)>();
        var groups = intervals
            .Where(i => i.Start.HasBootId && i.End.HasBootId
                && string.Equals(i.Start.BootId, i.End.BootId, StringComparison.Ordinal)
                && i.End.Monotonic >= i.Start.Monotonic)
            .GroupBy(i => i.Start.BootId!, StringComparer.Ordinal);

        foreach (var group in groups)
        {
            ProtectedTimeReading? start = null;
            ProtectedTimeReading? end = null;
            foreach (var interval in group.OrderBy(i => i.Start.Monotonic))
            {
                if (start is null || end is null || interval.Start.Monotonic > end.Monotonic)
                {
                    if (start is not null && end is not null)
                    {
                        segments.Add((start, end));
                    }

                    start = interval.Start;
                    end = interval.End;
                }
                else if (interval.End.Monotonic > end.Monotonic)
                {
                    end = interval.End;
                }
            }

            if (start is not null && end is not null)
            {
                segments.Add((start, end));
            }
        }

        return segments;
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
