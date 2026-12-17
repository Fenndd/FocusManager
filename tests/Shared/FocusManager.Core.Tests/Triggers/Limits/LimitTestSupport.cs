using System.Globalization;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Limits;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>
/// In-memory durable state for limit tests. It outlives engine instances, so a test simulates a restart by creating a new
/// engine over the same store. Rows can be damaged the way the SQLite store reports them. A step that throws leaves the
/// state unchanged, as the SQLite store does.
/// </summary>
internal sealed class InMemoryLimitLedgerStore : ILimitLedgerStore
{
    private Dictionary<LimitCounterKey, LimitCounterRead> _counters = new();
    private Dictionary<(string Limit, string Target), LimitAnchorRead> _anchors = new();
    private Dictionary<string, LimitCoverageRead> _coverage = new(StringComparer.Ordinal);
    private Dictionary<LimitTarget, IReadOnlyList<TargetUsageSpan>> _targetUsage = new();
    private Dictionary<(LimitTarget Target, DateOnly Date), LimitRowStatus> _usageDamage = new();
    private Dictionary<(LimitTarget Target, DateOnly Date), TargetLaunchRead> _targetLaunches = new();
    private Dictionary<Guid, LaunchReceipt> _receipts = new();

    public Task<LimitCounterRead> ReadCounterAsync(LimitCounterKey key, CancellationToken cancellationToken = default) =>
        Task.FromResult(_counters.GetValueOrDefault(key, LimitCounterRead.Missing));

    public Task<LimitAnchorRead> ReadAnchorAsync(string limitId, string targetId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_anchors.GetValueOrDefault((limitId, targetId), LimitAnchorRead.Missing));

    public Task<T> ExecuteAsync<T>(Func<ILimitLedgerTransaction, T> work, CancellationToken cancellationToken = default)
    {
        var counters = new Dictionary<LimitCounterKey, LimitCounterRead>(_counters);
        var anchors = new Dictionary<(string Limit, string Target), LimitAnchorRead>(_anchors);
        var coverage = new Dictionary<string, LimitCoverageRead>(_coverage, StringComparer.Ordinal);
        var targetUsage = new Dictionary<LimitTarget, IReadOnlyList<TargetUsageSpan>>(_targetUsage);
        var targetLaunches = new Dictionary<(LimitTarget, DateOnly), TargetLaunchRead>(_targetLaunches);
        var receipts = new Dictionary<Guid, LaunchReceipt>(_receipts);
        try
        {
            return Task.FromResult(work(new Step(this)));
        }
        catch
        {
            _counters = counters;
            _anchors = anchors;
            _coverage = coverage;
            _targetUsage = targetUsage;
            _targetLaunches = targetLaunches;
            _receipts = receipts;
            throw;
        }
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

        _coverage.Remove(limitId);
        return Task.CompletedTask;
    }

    public IReadOnlyList<TargetUsageSpan> TargetUsage(LimitTarget target) => _targetUsage.GetValueOrDefault(target, []);

    public TargetUsageRead ReadTargetUsage(LimitTarget target, DateOnly date) => new Step(this).ReadTargetUsage(target, date);

    public TargetLaunchRead ReadTargetLaunches(LimitTarget target, DateOnly date) =>
        _targetLaunches.GetValueOrDefault((target, date), TargetLaunchRead.Missing);

    public void DamageTargetUsage(LimitTarget target, DateOnly date, LimitRowStatus status) =>
        _usageDamage[(target, date)] = status;

    public void RepairTargetUsage(LimitTarget target, DateOnly date) => _usageDamage.Remove((target, date));

    public void DamageTargetLaunches(LimitTarget target, DateOnly date, LimitRowStatus status) =>
        _targetLaunches[(target, date)] = new TargetLaunchRead(status, TargetLaunchCounts.Empty);

    public void RepairTargetLaunches(LimitTarget target, DateOnly date) => _targetLaunches.Remove((target, date));

    /// <summary>Sets a counter as a valid value (the test's own write, as a restore would).</summary>
    public void SetCounter(LimitCounterKey key, long value) => _counters[key] = new LimitCounterRead(LimitRowStatus.Valid, value);

    /// <summary>Damages a row so that it reads as corrupt or as written by a newer format.</summary>
    public void SetRowStatus(LimitCounterKey key, LimitRowStatus status) => _counters[key] = new LimitCounterRead(status, 0);

    public void SetAnchorStatus(string limitId, string targetId, LimitRowStatus status) =>
        _anchors[(limitId, targetId)] = new LimitAnchorRead(status, null);

    public void SetCoverageStatus(string limitId, LimitRowStatus status) => _coverage[limitId] = new LimitCoverageRead(status, []);

    public LimitRowStatus RowStatus(LimitCounterKey key) => _counters.GetValueOrDefault(key, LimitCounterRead.Missing).Status;

    public long Value(LimitCounterKey key) => _counters.GetValueOrDefault(key, LimitCounterRead.Missing).Value;

    public IReadOnlyList<LimitCoverageSegment> Coverage(string limitId) =>
        _coverage.GetValueOrDefault(limitId, LimitCoverageRead.Missing).Segments;

    private static void RequireWritable(LimitRowStatus status)
    {
        if (status is not (LimitRowStatus.Missing or LimitRowStatus.Valid))
        {
            throw new InvalidOperationException($"A stored limit row is {status}.");
        }
    }

    private sealed class Step(InMemoryLimitLedgerStore store) : ILimitLedgerTransaction
    {
        public LimitCounterRead ReadCounter(LimitCounterKey key) => store._counters.GetValueOrDefault(key, LimitCounterRead.Missing);

        public LimitAnchorRead ReadAnchor(string limitId, string targetId) =>
            store._anchors.GetValueOrDefault((limitId, targetId), LimitAnchorRead.Missing);

        public LimitCoverageRead ReadCoverage(string limitId) => store._coverage.GetValueOrDefault(limitId, LimitCoverageRead.Missing);

        public void WriteCounter(LimitCounterKey key, long value)
        {
            RequireWritable(ReadCounter(key).Status);
            store._counters[key] = new LimitCounterRead(LimitRowStatus.Valid, value);
        }

        public void WriteAnchor(LimitAnchor anchor)
        {
            RequireWritable(ReadAnchor(anchor.LimitId, anchor.TargetId).Status);
            store._anchors[(anchor.LimitId, anchor.TargetId)] = new LimitAnchorRead(LimitRowStatus.Valid, anchor);
        }

        public TargetUsageRead ReadTargetUsage(LimitTarget target, DateOnly date)
        {
            if (store._usageDamage.TryGetValue((target, date), out var damage))
            {
                return new TargetUsageRead(damage, []);
            }

            var spans = store.TargetUsage(target).Where(x => x.DeviceDate == date).ToArray();
            return spans.Length == 0 ? TargetUsageRead.Missing : new TargetUsageRead(LimitRowStatus.Valid, spans);
        }

        public TargetUsageRead ReadTouches(LimitTarget target, string bootId, long startTicks, long endTicks)
        {
            var spans = store.TargetUsage(target)
                .Where(x => x.BootId == bootId && x.EndTicks >= startTicks && x.StartTicks <= endTicks).ToArray();
            var invalid = store._usageDamage.Where(x => x.Key.Target == target).Select(x => x.Value).FirstOrDefault();
            return invalid != default ? new(invalid, [])
                : spans.Length == 0 ? TargetUsageRead.Missing : new TargetUsageRead(LimitRowStatus.Valid, spans);
        }

        public void UpdateTargetUsage(LimitTarget target, IReadOnlyList<TargetUsageSpan> before, IReadOnlyList<TargetUsageSpan> after) =>
            store._targetUsage[target] = store.TargetUsage(target).Except(before).Concat(after).ToArray();

        public TargetLaunchRead ReadTargetLaunches(LimitTarget target, DateOnly date) => store.ReadTargetLaunches(target, date);

        public void WriteTargetLaunches(LimitTarget target, DateOnly date, TargetLaunchCounts counts) =>
            store._targetLaunches[(target, date)] = new(LimitRowStatus.Valid, counts);

        public LaunchReceiptRead ReadLaunchReceipt(Guid eventId) => store._receipts.TryGetValue(eventId, out var receipt)
            ? new LaunchReceiptRead(LimitRowStatus.Valid, receipt) : LaunchReceiptRead.Missing;

        public void WriteLaunchReceipt(LaunchReceipt receipt) => store._receipts.Add(receipt.EventId, receipt);

        public LegacyLaunchRead ReadLegacyLaunches(LimitTarget target, DateOnly date) => LegacyLaunchRead.Missing;

        public void WriteCoverage(string limitId, IReadOnlyList<LimitCoverageSegment> segments)
        {
            RequireWritable(ReadCoverage(limitId).Status);
            store._coverage[limitId] = new LimitCoverageRead(LimitRowStatus.Valid, segments.ToList());
        }
    }
}

/// <summary>Where <see cref="FaultInjectingLedgerStore"/> fails its next step.</summary>
public enum LedgerFault
{
    None,

    /// <summary>Before any read, as an unavailable database would.</summary>
    BeforeStep,

    /// <summary>After the step has read and written everything but before it is stored, as a failing commit would.</summary>
    AtCommit
}

/// <summary>Wraps a store and fails the next step once, so a test can check that nothing is lost or applied twice.</summary>
internal sealed class FaultInjectingLedgerStore(ILimitLedgerStore inner) : ILimitLedgerStore
{
    /// <summary>The fault for the next step; it is cleared when it fires.</summary>
    public LedgerFault Next { get; set; }

    public Task<LimitCounterRead> ReadCounterAsync(LimitCounterKey key, CancellationToken cancellationToken = default) =>
        inner.ReadCounterAsync(key, cancellationToken);

    public Task<LimitAnchorRead> ReadAnchorAsync(string limitId, string targetId, CancellationToken cancellationToken = default) =>
        inner.ReadAnchorAsync(limitId, targetId, cancellationToken);

    public Task<T> ExecuteAsync<T>(Func<ILimitLedgerTransaction, T> work, CancellationToken cancellationToken = default)
    {
        var fault = Next;
        Next = LedgerFault.None;
        if (fault == LedgerFault.BeforeStep)
        {
            throw new IOException("Synthetic temporary storage outage.");
        }

        return inner.ExecuteAsync(
            transaction =>
            {
                var result = work(transaction);
                if (fault == LedgerFault.AtCommit)
                {
                    throw new IOException("Synthetic commit failure.");
                }

                return result;
            },
            cancellationToken);
    }

    public Task DeleteLimitAsync(string limitId, CancellationToken cancellationToken = default) =>
        inner.DeleteLimitAsync(limitId, cancellationToken);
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
