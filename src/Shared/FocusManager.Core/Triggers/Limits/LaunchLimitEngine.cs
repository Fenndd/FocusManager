using System.Collections.Concurrent;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>One decision per deliberate application launch, counted per device date and target independently of limits.</summary>
public sealed class LaunchLimitEngine
{
    private readonly IProtectedClock _clock;
    private readonly ITimeZoneProvider _zones;
    private readonly ILaunchEventPort _port;
    private readonly ILimitLedgerStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<LaunchEvent> _pending = [];
    private readonly ConcurrentDictionary<string, LaunchLimitStatus> _statuses = new(StringComparer.Ordinal);

    public LaunchLimitEngine(IProtectedClock clock, ITimeZoneProvider zones, ILaunchEventPort port, ILimitLedgerStore store)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _zones = zones ?? throw new ArgumentNullException(nameof(zones));
        _port = port ?? throw new ArgumentNullException(nameof(port));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public LaunchLimitStatus? GetCachedStatus(string limitId) =>
        _statuses.TryGetValue(limitId, out var status) ? status : null;

    public async Task<LaunchTickResult> TickAsync(IReadOnlyList<LaunchLimit> limits, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limits);
        Validate(limits);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _pending.AddRange(await _port.DrainAsync(cancellationToken));
            var now = _clock.Read();
            var hasDay = now.Sources.HasFlag(ProtectedTimeSources.WallClock);
            var today = hasDay ? new TimeZoneDeviceCalendar(_zones.Current).GetLocalDate(now.WallClockUtc) : default;
            var policies = limits.ToLookup(limit => limit.TargetId, StringComparer.Ordinal);
            var (remaining, result) = await _store.ExecuteAsync(step =>
            {
                var kept = new List<LaunchEvent>();
                var results = new List<LaunchEventResult>();
                var stalled = new HashSet<(LimitTarget Target, DateOnly Date)>();
                foreach (var launch in _pending)
                {
                    var applicable = policies[launch.TargetId].OrderBy(limit => limit.MaxLaunchesPerDay)
                        .ThenBy(limit => limit.LimitId, StringComparer.Ordinal).ToList();
                    var controlling = applicable.FirstOrDefault();
                    if (launch.Kind != LaunchEventKind.DeliberateOpen)
                    {
                        results.Add(new LaunchEventResult(launch, controlling?.LimitId, LaunchOutcome.Ignored));
                        continue;
                    }

                    if (!launch.Target.IsValid || launch.EventId == Guid.Empty || launch.DeviceDate == default
                        || !launch.At.Sources.HasFlag(ProtectedTimeSources.WallClock))
                    {
                        results.Add(new LaunchEventResult(launch, controlling?.LimitId, LaunchOutcome.Unavailable));
                        continue;
                    }

                    // An id is minted once per deliberate event, never derived from its time. New events
                    // with identical timestamps are distinct, but a retried durable receipt is not a new attempt.
                    var receipt = step.ReadLaunchReceipt(launch.EventId);
                    if (receipt.Receipt is { } recorded)
                    {
                        var matches = recorded.Target == launch.Target && recorded.DeviceDate == launch.DeviceDate;
                        results.Add(new LaunchEventResult(launch, controlling?.LimitId,
                            matches ? recorded.Outcome : LaunchOutcome.Unavailable, IsRedelivery: matches));
                        continue;
                    }

                    var key = (launch.Target, launch.DeviceDate);
                    var current = step.ReadTargetLaunches(key.Target, key.DeviceDate);
                    // Exact accepted opens are a sufficient lower bound for denial, even if the old
                    // archive cannot establish how many additional launches happened.
                    var exactReached = controlling is not null && Readable(current.Status)
                        && current.Counts.Launches >= controlling.MaxLaunchesPerDay;
                    var deniedWithoutLegacy = launch.TargetAlreadyBlocked || exactReached;
                    var legacy = controlling is null || deniedWithoutLegacy ? LegacyLaunchRead.Missing
                        : Legacy(step, key.Target, key.DeviceDate, applicable);
                    var knownDenied = deniedWithoutLegacy || (controlling is not null
                        && Readable(current.Status) && Readable(legacy.Status)
                        && Add(current.Counts.Launches, legacy.Counts.Launches) >= controlling.MaxLaunchesPerDay);
                    // Preserve FIFO for admissions. A proven denial cannot consume an allowance
                    // or alter any unresolved earlier attempt's eligibility, so it need not wait for it.
                    if (!Readable(receipt.Status) || !Readable(current.Status) || !Readable(legacy.Status)
                        || (!knownDenied && stalled.Contains(key)))
                    {
                        kept.Add(launch);
                        stalled.Add(key);
                        results.Add(new LaunchEventResult(launch, controlling?.LimitId, LaunchOutcome.Unavailable));
                        continue;
                    }

                    var outcome = knownDenied ? LaunchOutcome.Denied : LaunchOutcome.Counted;
                    var counts = current.Counts;
                    step.WriteTargetLaunches(key.Target, key.DeviceDate, outcome == LaunchOutcome.Denied
                        ? counts with { DeniedAttempts = Add(counts.DeniedAttempts, 1) }
                        : counts with { Launches = Add(counts.Launches, 1) });
                    step.WriteLaunchReceipt(new LaunchReceipt(launch.EventId, key.Target, key.DeviceDate, outcome));
                    results.Add(new LaunchEventResult(launch, controlling?.LimitId, outcome));
                }

                var statuses = limits.Select(limit =>
                {
                    var target = LimitTarget.App(limit.TargetId);
                    var current = step.ReadTargetLaunches(target, today);
                    var exactKnown = hasDay && Readable(current.Status);
                    var exactReached = exactKnown && current.Counts.Launches >= limit.MaxLaunchesPerDay;
                    var legacy = exactKnown ? Legacy(step, target, today, policies[limit.TargetId]) : LegacyLaunchRead.Missing;
                    var legacyKnown = Readable(legacy.Status);
                    var launches = Add(current.Counts.Launches, legacyKnown ? legacy.Counts.Launches : 0);
                    var denies = Add(current.Counts.DeniedAttempts, legacyKnown ? legacy.Counts.DeniedAttempts : 0);
                    var reached = exactReached || (legacyKnown && launches >= limit.MaxLaunchesPerDay);
                    var state = !exactKnown
                        ? LaunchLimitState.Unavailable
                        : reached ? LaunchLimitState.Reached
                        : !legacyKnown || stalled.Contains((target, today)) ? LaunchLimitState.Unavailable
                        : LaunchLimitState.Open;
                    return new LaunchLimitStatus(limit.LimitId, limit.ProfileId, state, today,
                        (int)Math.Min(int.MaxValue, launches), (int)Math.Min(int.MaxValue, denies), limit.MaxLaunchesPerDay, target);
                }).ToList();

                return (kept, new LaunchTickResult(results, statuses));
            }, cancellationToken);

            _pending.Clear();
            _pending.AddRange(remaining);
            var ids = limits.Select(limit => limit.LimitId).ToHashSet(StringComparer.Ordinal);
            foreach (var stale in _statuses.Keys.Where(id => !ids.Contains(id)))
            {
                _statuses.TryRemove(stale, out _);
            }

            foreach (var status in result.Statuses)
            {
                _statuses[status.LimitId] = status;
            }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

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

    private static LegacyLaunchRead Legacy(
        ILimitLedgerTransaction step, LimitTarget target, DateOnly date, IEnumerable<LaunchLimit> limits)
    {
        var attributed = step.ReadLegacyLaunches(target, date);
        if (!Readable(attributed.Status))
        {
            return attributed;
        }

        foreach (var limit in limits.Where(limit => !attributed.LimitIds.Contains(limit.LimitId)))
        {
            var allowed = step.ReadCounter(new LimitCounterKey(limit.LimitId, date, LimitCounter.Launches));
            var denied = step.ReadCounter(new LimitCounterKey(limit.LimitId, date, LimitCounter.DeniedAttempts));
            if (!Readable(allowed.Status) || !Readable(denied.Status) || allowed.Value != 0 || denied.Value != 0)
            {
                // A legacy rule with no trustworthy target binding is not a fresh allowance.
                return attributed with { Status = LimitRowStatus.Corrupt };
            }
        }

        return attributed;
    }

    private static long Add(long a, long b) => b > long.MaxValue - a ? long.MaxValue : a + b;

    private static bool Readable(LimitRowStatus status) => status is LimitRowStatus.Missing or LimitRowStatus.Valid;

    private static void Validate(IReadOnlyList<LaunchLimit> limits)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var limit in limits)
        {
            ArgumentException.ThrowIfNullOrEmpty(limit.LimitId);
            ArgumentException.ThrowIfNullOrEmpty(limit.ProfileId);
            ArgumentOutOfRangeException.ThrowIfLessThan(limit.MaxLaunchesPerDay, 1);
            if (!LimitTarget.App(limit.TargetId).IsValid || !ids.Add(limit.LimitId))
            {
                throw new ArgumentException("Invalid launch limit identity or application target.", nameof(limits));
            }
        }
    }
}
