using System.Collections.Concurrent;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>
/// The daily launch-limit engine (TRG-004, C8, C9, C10). It drains launch events from <see cref="ILaunchEventPort"/>,
/// coalesces rapid repeats, counts launches N, denies N+1 and later, and reports the reached state.
/// See "Daily time budgets and launch limits (T090)" in <c>docs/spec/triggers.md</c>.
/// </summary>
/// <remarks>
/// A launch event is processed for one limit at a time, in the order it was reported. Reading the counters and the anchor,
/// deciding Counted, Denied or Coalesced, and writing happen in one atomic step of the store, so two handles on the same
/// database cannot both pass the last allowed launch. Every event drained from the port is kept for its limit until a tick
/// has stored it. If a stored row needed for a tick cannot be read, nothing of that limit's tick is stored and its events
/// are reported as <see cref="LaunchOutcome.Unavailable"/>; if storage throws, nothing is stored either. In both cases the
/// events are kept and the next tick applies them exactly once.
/// </remarks>
public sealed class LaunchLimitEngine
{
    /// <summary>Repeats of the same target within this window after the first open of their group are coalesced (C8).</summary>
    public static readonly TimeSpan CoalescingWindow = TimeSpan.FromSeconds(10);

    private readonly IProtectedClock _clock;
    private readonly ITimeZoneProvider _zones;
    private readonly ILaunchEventPort _port;
    private readonly ILimitLedgerStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);

    // Events drained from the port that no tick has stored yet, per limit. Guarded by _gate.
    private readonly Dictionary<string, List<LaunchEvent>> _retained = new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, LaunchLimitStatus> _statuses = new(StringComparer.Ordinal);

    public LaunchLimitEngine(IProtectedClock clock, ITimeZoneProvider zones, ILaunchEventPort port, ILimitLedgerStore store)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _zones = zones ?? throw new ArgumentNullException(nameof(zones));
        _port = port ?? throw new ArgumentNullException(nameof(port));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>The status computed by the last tick, for the synchronous activation source; <see langword="null"/> before the first tick.</summary>
    public LaunchLimitStatus? GetCachedStatus(string limitId) =>
        _statuses.TryGetValue(limitId, out var status) ? status : null;

    /// <summary>Drains the port and processes the events of each limit.</summary>
    public async Task<LaunchTickResult> TickAsync(IReadOnlyList<LaunchLimit> limits, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limits);
        ValidateLimits(limits);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var drained = await _port.DrainAsync(cancellationToken);

            // Keep every drained event for its limit before anything that can fail, so a failure loses nothing.
            var activeIds = limits.Select(l => l.LimitId).ToHashSet(StringComparer.Ordinal);
            foreach (var stale in _retained.Keys.Where(id => !activeIds.Contains(id)).ToList())
            {
                _retained.Remove(stale);
            }

            foreach (var limit in limits)
            {
                var arrived = drained.Where(e => string.Equals(e.TargetId, limit.TargetId, StringComparison.Ordinal)).ToList();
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
            var results = new List<LaunchEventResult>();
            var statuses = new List<LaunchLimitStatus>(limits.Count);

            foreach (var limit in limits)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IReadOnlyList<LaunchEvent> pending = _retained.TryGetValue(limit.LimitId, out var kept) ? kept.ToList() : [];

                // An exception leaves the events retained; the next tick applies them.
                var (limitResults, status, applied) = await ApplyAsync(limit, pending, calendar, today, cancellationToken);
                results.AddRange(limitResults);
                if (applied)
                {
                    _retained.Remove(limit.LimitId);
                }

                _statuses[limit.LimitId] = status;
                statuses.Add(status);
            }

            return new LaunchTickResult(results, statuses);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Removes a limit's stored counts and anchors and its cached status (the limit is deleted).</summary>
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

    private async Task<(List<LaunchEventResult> Results, LaunchLimitStatus Status, bool Applied)> ApplyAsync(
        LaunchLimit limit,
        IReadOnlyList<LaunchEvent> events,
        IDeviceCalendar calendar,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var unavailableStatus = new LaunchLimitStatus(limit.LimitId, limit.ProfileId, LaunchLimitState.Unavailable, today, 0, 0, limit.MaxLaunchesPerDay);
        var unavailableResults = events.Select(e => new LaunchEventResult(e, limit.LimitId, LaunchOutcome.Unavailable)).ToList();

        // One atomic step: read the anchor and the counters, decide each event, write, read the status. Nothing is
        // written unless every row it needs was readable.
        return await _store.ExecuteAsync(
            transaction =>
            {
                var anchorRead = transaction.ReadAnchor(limit.LimitId, limit.TargetId);
                if (!IsReadable(anchorRead.Status))
                {
                    return (unavailableResults, unavailableStatus, false);
                }

                var anchor = anchorRead.Anchor;
                var anchorChanged = false;
                var working = new Dictionary<LimitCounterKey, long>();
                var results = new List<LaunchEventResult>(events.Count);

                foreach (var launch in events)
                {
                    if (launch.Kind != LaunchEventKind.DeliberateOpen)
                    {
                        results.Add(new LaunchEventResult(launch, limit.LimitId, LaunchOutcome.Ignored));
                        continue;
                    }

                    if (IsCoalesced(anchor, launch))
                    {
                        results.Add(new LaunchEventResult(launch, limit.LimitId, LaunchOutcome.Coalesced));
                        continue;
                    }

                    var date = calendar.GetLocalDate(launch.At.WallClockUtc);
                    var launchesKey = new LimitCounterKey(limit.LimitId, date, LimitCounter.Launches);
                    var deniedKey = new LimitCounterKey(limit.LimitId, date, LimitCounter.DeniedAttempts);
                    var launches = Load(transaction, launchesKey, working);
                    if (launches is null)
                    {
                        return (unavailableResults, unavailableStatus, false);
                    }

                    LaunchOutcome outcome;
                    if (launches.Value < limit.MaxLaunchesPerDay)
                    {
                        working[launchesKey] = launches.Value + 1;
                        outcome = LaunchOutcome.Counted;
                    }
                    else
                    {
                        var denied = Load(transaction, deniedKey, working);
                        if (denied is null)
                        {
                            return (unavailableResults, unavailableStatus, false);
                        }

                        working[deniedKey] = denied.Value + 1;
                        outcome = LaunchOutcome.Denied;
                    }

                    anchor = new LimitAnchor(limit.LimitId, limit.TargetId, launch.At.BootId, launch.At.Monotonic);
                    anchorChanged = true;
                    results.Add(new LaunchEventResult(launch, limit.LimitId, outcome));
                }

                foreach (var (key, value) in working)
                {
                    transaction.WriteCounter(key, value);
                }

                if (anchorChanged && anchor is not null)
                {
                    transaction.WriteAnchor(anchor);
                }

                // The events are stored by now, so they are not retained even when today's counts cannot be read.
                var todayLaunches = Load(transaction, new LimitCounterKey(limit.LimitId, today, LimitCounter.Launches), working);
                var todayDenied = Load(transaction, new LimitCounterKey(limit.LimitId, today, LimitCounter.DeniedAttempts), working);
                if (todayLaunches is null || todayDenied is null)
                {
                    return (results, unavailableStatus, true);
                }

                var state = todayLaunches.Value >= limit.MaxLaunchesPerDay ? LaunchLimitState.Reached : LaunchLimitState.Open;
                var status = new LaunchLimitStatus(
                    limit.LimitId,
                    limit.ProfileId,
                    state,
                    today,
                    (int)Math.Min(todayLaunches.Value, int.MaxValue),
                    (int)Math.Min(todayDenied.Value, int.MaxValue),
                    limit.MaxLaunchesPerDay);
                return (results, status, true);
            },
            cancellationToken);
    }

    /// <summary>Reads a counter, preferring a value already changed in this step. Null when the row cannot be read.</summary>
    private static long? Load(ILimitLedgerTransaction transaction, LimitCounterKey key, Dictionary<LimitCounterKey, long> working)
    {
        if (working.TryGetValue(key, out var value))
        {
            return value;
        }

        var read = transaction.ReadCounter(key);
        return IsReadable(read.Status) ? read.Value : null;
    }

    /// <summary>
    /// A repeat is coalesced when it is on the same boot and less than <see cref="CoalescingWindow"/> after the anchor.
    /// The anchor is the first open of a group and does not slide, so a new group starts at 10 seconds or later.
    /// </summary>
    private static bool IsCoalesced(LimitAnchor? anchor, LaunchEvent launch)
    {
        if (anchor is null || anchor.BootId is null || !launch.At.HasBootId || !string.Equals(anchor.BootId, launch.At.BootId, StringComparison.Ordinal))
        {
            return false;
        }

        var difference = launch.At.Monotonic - anchor.Monotonic;
        return difference >= TimeSpan.Zero && difference < CoalescingWindow;
    }

    private static bool IsReadable(LimitRowStatus status) => status is LimitRowStatus.Missing or LimitRowStatus.Valid;

    private static void ValidateLimits(IReadOnlyList<LaunchLimit> limits)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var limit in limits)
        {
            ArgumentException.ThrowIfNullOrEmpty(limit.LimitId);
            ArgumentException.ThrowIfNullOrEmpty(limit.ProfileId);
            ArgumentException.ThrowIfNullOrEmpty(limit.TargetId);
            if (limit.MaxLaunchesPerDay < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(limits), limit.MaxLaunchesPerDay, "A daily launch limit must be at least 1.");
            }

            if (!ids.Add(limit.LimitId))
            {
                throw new ArgumentException($"Duplicate limit identifier '{limit.LimitId}'.", nameof(limits));
            }
        }
    }
}
