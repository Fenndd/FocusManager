using System.Globalization;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Limits;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>
/// In-memory durable state for limit tests. It outlives engine instances, so a test simulates a restart by creating a new
/// engine over the same store. Rows can be damaged the way the SQLite store reports them.
/// </summary>
internal sealed class InMemoryLimitLedgerStore : ILimitLedgerStore
{
    private readonly Dictionary<LimitCounterKey, LimitCounterRead> _counters = new();
    private readonly Dictionary<(string Limit, string Target), LimitAnchorRead> _anchors = new();

    /// <summary>When set, every commit fails, as a storage error would.</summary>
    public bool FailCommits { get; set; }

    public Task<LimitCounterRead> ReadCounterAsync(LimitCounterKey key, CancellationToken cancellationToken = default) =>
        Task.FromResult(_counters.GetValueOrDefault(key, LimitCounterRead.Missing));

    public Task<LimitAnchorRead> ReadAnchorAsync(string limitId, string targetId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_anchors.GetValueOrDefault((limitId, targetId), LimitAnchorRead.Missing));

    public Task<bool> CommitAsync(LimitLedgerCommit commit, CancellationToken cancellationToken = default)
    {
        if (FailCommits)
        {
            return Task.FromResult(false);
        }

        foreach (var counter in commit.Counters)
        {
            if (_counters.GetValueOrDefault(counter.Key, LimitCounterRead.Missing).Status is not (LimitRowStatus.Missing or LimitRowStatus.Valid))
            {
                return Task.FromResult(false);
            }
        }

        foreach (var anchor in commit.Anchors)
        {
            if (_anchors.GetValueOrDefault((anchor.LimitId, anchor.TargetId), LimitAnchorRead.Missing).Status is not (LimitRowStatus.Missing or LimitRowStatus.Valid))
            {
                return Task.FromResult(false);
            }
        }

        foreach (var counter in commit.Counters)
        {
            _counters[counter.Key] = new LimitCounterRead(LimitRowStatus.Valid, counter.Value);
        }

        foreach (var anchor in commit.Anchors)
        {
            _anchors[(anchor.LimitId, anchor.TargetId)] = new LimitAnchorRead(LimitRowStatus.Valid, anchor);
        }

        return Task.FromResult(true);
    }

    public Task DeleteLimitAsync(string limitId, CancellationToken cancellationToken = default)
    {
        foreach (var key in _counters.Keys.Where(k => k.LimitId == limitId).ToList())
        {
            _counters.Remove(key);
        }

        foreach (var key in _anchors.Keys.Where(k => k.Limit == limitId).ToList())
        {
            _anchors.Remove(key);
        }

        return Task.CompletedTask;
    }

    /// <summary>Sets a counter as a valid value (the test's own write, as a restore would).</summary>
    public void SetCounter(LimitCounterKey key, long value) => _counters[key] = new LimitCounterRead(LimitRowStatus.Valid, value);

    /// <summary>Damages a row so that it reads as corrupt or as written by a newer format.</summary>
    public void SetRowStatus(LimitCounterKey key, LimitRowStatus status) => _counters[key] = new LimitCounterRead(status, 0);

    public void SetAnchorStatus(string limitId, string targetId, LimitRowStatus status) =>
        _anchors[(limitId, targetId)] = new LimitAnchorRead(status, null);

    public LimitRowStatus RowStatus(LimitCounterKey key) => _counters.GetValueOrDefault(key, LimitCounterRead.Missing).Status;

    public long Value(LimitCounterKey key) => _counters.GetValueOrDefault(key, LimitCounterRead.Missing).Value;
}

/// <summary>Usage port whose intervals a test queues.</summary>
internal sealed class QueueUsagePort : IUsageEventPort
{
    private readonly List<UsageInterval> _queue = [];

    public void Add(UsageInterval interval) => _queue.Add(interval);

    public Task<IReadOnlyList<UsageInterval>> DrainAsync(CancellationToken cancellationToken = default)
    {
        var drained = _queue.ToList();
        _queue.Clear();
        return Task.FromResult<IReadOnlyList<UsageInterval>>(drained);
    }
}

/// <summary>Launch port whose events a test queues.</summary>
internal sealed class QueueLaunchPort : ILaunchEventPort
{
    private readonly List<LaunchEvent> _queue = [];

    public void Add(LaunchEvent launch) => _queue.Add(launch);

    public Task<IReadOnlyList<LaunchEvent>> DrainAsync(CancellationToken cancellationToken = default)
    {
        var drained = _queue.ToList();
        _queue.Clear();
        return Task.FromResult<IReadOnlyList<LaunchEvent>>(drained);
    }
}

/// <summary>A device zone that tests can change.</summary>
internal sealed class ZoneHolder(TimeZoneInfo zone) : FocusManager.Core.Triggers.Abstractions.ITimeZoneProvider
{
    public TimeZoneInfo Current { get; set; } = zone;
}

internal static class LimitVectorParsing
{
    public static DateTimeOffset Instant(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUniversalTime();

    public static DateOnly Date(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static LimitCounter Counter(string text) => text switch
    {
        "usageTicks" => LimitCounter.UsageTicks,
        "launches" => LimitCounter.Launches,
        "deniedAttempts" => LimitCounter.DeniedAttempts,
        _ => throw new InvalidOperationException($"Unknown counter '{text}'.")
    };

    public static LimitRowStatus RowStatus(string text) => text switch
    {
        "missing" => LimitRowStatus.Missing,
        "valid" => LimitRowStatus.Valid,
        "corrupt" => LimitRowStatus.Corrupt,
        "unsupportedVersion" => LimitRowStatus.UnsupportedVersion,
        _ => throw new InvalidOperationException($"Unknown row status '{text}'.")
    };

    public static LimitTargetKind TargetKind(string text) => text switch
    {
        "app" => LimitTargetKind.App,
        "website" => LimitTargetKind.Website,
        "group" => LimitTargetKind.Group,
        _ => throw new InvalidOperationException($"Unknown target kind '{text}'.")
    };
}
