using System.Collections.Concurrent;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>
/// Records device-local foreground time per target/day whether or not a limit exists (TRG-003, C7, C9, Q1).
/// A group reads the union of its current members' dated monotonic geometry; no rule owns or resets the history.
/// </summary>
public sealed class TimeBudgetEngine
{
    private readonly IProtectedClock _clock;
    private readonly ITimeZoneProvider _zones;
    private readonly IUsageEventPort _port;
    private readonly ILimitLedgerStore _store;
    private readonly HashSet<LimitTargetKind> _supported;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<Observation> _pending = [];
    private readonly ConcurrentDictionary<string, TimeBudgetStatus> _statuses = new(StringComparer.Ordinal);

    private sealed record Observation(LimitTarget Target, TargetUsageSpan Span);

    public TimeBudgetEngine(
        IProtectedClock clock, ITimeZoneProvider zones, IUsageEventPort port, ILimitLedgerStore store,
        IEnumerable<LimitTargetKind> supportedKinds)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _zones = zones ?? throw new ArgumentNullException(nameof(zones));
        _port = port ?? throw new ArgumentNullException(nameof(port));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _supported = supportedKinds?.ToHashSet() ?? throw new ArgumentNullException(nameof(supportedKinds));
    }

    public TimeBudgetStatus? GetCachedStatus(string limitId) =>
        _statuses.TryGetValue(limitId, out var status) ? status : null;

    public async Task<IReadOnlyList<TimeBudgetStatus>> TickAsync(IReadOnlyList<TimeBudgetLimit> limits, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limits);
        Validate(limits);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var interval in await _port.DrainAsync(cancellationToken))
            {
                _pending.AddRange(UsageCoverage.Attribute(interval).Select(span => new Observation(interval.Target, span)));
            }

            var now = _clock.Read();
            var hasDay = now.Sources.HasFlag(ProtectedTimeSources.WallClock);
            var today = hasDay ? new TimeZoneDeviceCalendar(_zones.Current).GetLocalDate(now.WallClockUtc) : default;
            var (remaining, statuses) = await _store.ExecuteAsync(step =>
            {
                var kept = new List<Observation>();
                foreach (var item in _pending)
                {
                    var span = item.Span;
                    var existing = step.ReadTouches(item.Target, span.BootId, span.StartTicks, span.EndTicks);
                    if (!Readable(existing.Status))
                    {
                        kept.Add(item);
                        continue;
                    }

                    var merged = UsageCoverage.Add(span, existing.Spans);
                    if (!ReferenceEquals(merged, existing.Spans))
                    {
                        step.UpdateTargetUsage(item.Target, existing.Spans, merged);
                    }
                }

                return (kept, limits.Select(limit => InScope(step, limit, today, hasDay, kept)).ToList());
            }, cancellationToken);

            // Once the transaction commits, only genuinely unreadable observations may be retried.
            _pending.Clear();
            _pending.AddRange(remaining);
            var ids = limits.Select(limit => limit.LimitId).ToHashSet(StringComparer.Ordinal);
            foreach (var stale in _statuses.Keys.Where(id => !ids.Contains(id)))
            {
                _statuses.TryRemove(stale, out _);
            }

            foreach (var status in statuses)
            {
                _statuses[status.LimitId] = status;
            }

            return statuses;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Forgets the cached policy result, not any target history or archived legacy rows (Q1).</summary>
    public async Task RemoveLimitAsync(string limitId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(limitId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _statuses.TryRemove(limitId, out _);
        }
        finally
        {
            _gate.Release();
        }
    }

    private TimeBudgetStatus InScope(
        ILimitLedgerTransaction step, TimeBudgetLimit limit, DateOnly today, bool hasDay, List<Observation> pending)
    {
        var members = limit.Members.Distinct().ToArray();
        TimeBudgetStatus Status(TimeBudgetState state, long ticks = 0) =>
            new(limit.LimitId, limit.ProfileId, state, today, TimeSpan.FromTicks(ticks), limit.Allowance, members);

        if (!_supported.Contains(limit.Kind) || members.Any(member => !_supported.Contains(member.Kind)))
        {
            return Status(TimeBudgetState.Unsupported);
        }

        if (!hasDay)
        {
            return Status(TimeBudgetState.Unavailable);
        }

        var all = new List<TargetUsageSpan>();
        foreach (var member in members)
        {
            var read = step.ReadTargetUsage(member, today);
            if (!Readable(read.Status))
            {
                return Status(TimeBudgetState.Unavailable);
            }

            all.AddRange(read.Spans);
        }

        var consumed = UsageCoverage.Total(all);
        if (consumed >= limit.Allowance.Ticks)
        {
            return Status(TimeBudgetState.Exhausted, consumed);
        }

        // A replay can touch unreadable geometry on a different date. Its pending time cannot
        // lower an already-proven total from readable rows, but must never grant a fresh allowance.
        if (pending.Any(item => item.Span.DeviceDate == today && members.Contains(item.Target)))
        {
            return Status(TimeBudgetState.Unavailable);
        }

        // v7 spans were owned by mutable rules and contain no individual-target attribution. A nonzero
        // legacy pool is kept intact; do not pretend its current members have either that much usage or none.
        var old = step.ReadCounter(new LimitCounterKey(limit.LimitId, today, LimitCounter.UsageTicks));
        return !Readable(old.Status) || old.Value != 0
            ? Status(TimeBudgetState.Unavailable, consumed)
            : Status(TimeBudgetState.Running, consumed);
    }

    private static bool Readable(LimitRowStatus status) => status is LimitRowStatus.Missing or LimitRowStatus.Valid;

    private static void Validate(IReadOnlyList<TimeBudgetLimit> limits)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var limit in limits)
        {
            ArgumentException.ThrowIfNullOrEmpty(limit.LimitId);
            ArgumentException.ThrowIfNullOrEmpty(limit.ProfileId);
            ArgumentNullException.ThrowIfNull(limit.TargetIds);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limit.Allowance, TimeSpan.Zero);
            if (!Enum.IsDefined(limit.Kind) || !ids.Add(limit.LimitId)
                || limit.Members.Count == 0 || limit.Members.Any(t => !t.IsValid)
                || (limit.Kind != LimitTargetKind.Group
                    && (limit.Members.Distinct().Count() != 1 || limit.Members[0].Kind != limit.Kind)))
            {
                throw new ArgumentException("Invalid time-budget identity or target set.", nameof(limits));
            }
        }
    }
}
