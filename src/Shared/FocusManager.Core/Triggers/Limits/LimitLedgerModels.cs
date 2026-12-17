namespace FocusManager.Core.Triggers.Limits;

/// <summary>The daily counters a limit keeps for one device calendar date (C9).</summary>
public enum LimitCounter
{
    /// <summary>Counted foreground usage in ticks (TRG-003).</summary>
    UsageTicks,

    /// <summary>Counted deliberate launches (TRG-004, C8).</summary>
    Launches,

    /// <summary>Denied launch attempts, recorded separately from <see cref="Launches"/> (C8).</summary>
    DeniedAttempts
}

/// <summary>Identifies one daily counter: the limit, the device calendar date and the counter.</summary>
public sealed record LimitCounterKey(string LimitId, DateOnly DeviceDate, LimitCounter Counter);

/// <summary>The condition of a stored row as read by <see cref="ILimitLedgerStore"/>.</summary>
public enum LimitRowStatus
{
    /// <summary>No row exists; the value is zero or no anchor.</summary>
    Missing,

    /// <summary>A readable row of the current format.</summary>
    Valid,

    /// <summary>A row whose columns cannot be read as the current format. Left unchanged (TRG-001 precedent).</summary>
    Corrupt,

    /// <summary>A row written by a newer format. Left unchanged.</summary>
    UnsupportedVersion
}

/// <summary>A counter read from the store.</summary>
public sealed record LimitCounterRead(LimitRowStatus Status, long Value)
{
    public static LimitCounterRead Missing { get; } = new(LimitRowStatus.Missing, 0);
}

/// <summary>
/// The last deliberate launch that started a coalescing group for one target (C8). The monotonic reading is
/// compared only within the same boot.
/// </summary>
public sealed record LimitAnchor(string LimitId, string TargetId, string? BootId, TimeSpan Monotonic);

/// <summary>An anchor read from the store.</summary>
public sealed record LimitAnchorRead(LimitRowStatus Status, LimitAnchor? Anchor)
{
    public static LimitAnchorRead Missing { get; } = new(LimitRowStatus.Missing, null);
}

/// <summary>One end of a covered span: the protected monotonic reading and the wall clock taken with it.</summary>
public sealed record LimitCoveragePoint(TimeSpan Monotonic, DateTimeOffset WallClockUtc);

/// <summary>
/// A span of one boot whose usage is already charged to a limit. The union of these spans is what makes overlapping
/// intervals count once across ticks, restarts and reboots (TRG-003). Spans of one boot never overlap or touch.
/// </summary>
public sealed record LimitCoverageSegment(string BootId, LimitCoveragePoint Start, LimitCoveragePoint End);

/// <summary>The covered spans of one limit as read from the store.</summary>
public sealed record LimitCoverageRead(LimitRowStatus Status, IReadOnlyList<LimitCoverageSegment> Segments)
{
    public static LimitCoverageRead Missing { get; } = new(LimitRowStatus.Missing, []);
}

/// <summary>
/// One atomic read-decide-write step on the ledger. The store holds a write lock from the first read to the end of the
/// step, so no other handle on the same database can change the rows in between; a handle that tries waits. Writes are
/// stored when the step completes and are discarded when it throws.
/// </summary>
public interface ILimitLedgerTransaction : ITargetLimitLedgerTransaction
{
    LimitCounterRead ReadCounter(LimitCounterKey key);

    LimitAnchorRead ReadAnchor(string limitId, string targetId);

    LimitCoverageRead ReadCoverage(string limitId);

    /// <summary>Stores an absolute counter value. Throws <see cref="InvalidOperationException"/> when the stored row is corrupt or newer.</summary>
    void WriteCounter(LimitCounterKey key, long value);

    /// <summary>Stores an anchor. Throws <see cref="InvalidOperationException"/> when the stored row is corrupt or newer.</summary>
    void WriteAnchor(LimitAnchor anchor);

    /// <summary>Replaces all covered spans of a limit. Throws <see cref="InvalidOperationException"/> when a stored span is corrupt or newer.</summary>
    void WriteCoverage(string limitId, IReadOnlyList<LimitCoverageSegment> segments);
}

/// <summary>
/// Device-local durable storage of daily limit counters, launch anchors and charged coverage (TRG-003, TRG-004, C9, C10).
/// Implementations never synchronize this state.
/// </summary>
public interface ILimitLedgerStore
{
    Task<LimitCounterRead> ReadCounterAsync(LimitCounterKey key, CancellationToken cancellationToken = default);

    Task<LimitAnchorRead> ReadAnchorAsync(string limitId, string targetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="work"/> as one atomic step that excludes every other handle on the same storage: all reads and
    /// writes of the step happen under one lock, and the writes are stored together or not at all. An exception from the
    /// work or from storage leaves the stored state unchanged and is passed to the caller.
    /// </summary>
    Task<T> ExecuteAsync<T>(Func<ILimitLedgerTransaction, T> work, CancellationToken cancellationToken = default);

    /// <summary>Retires the legacy rule association; historical counters and coverage survive (Q1).</summary>
    Task DeleteLimitAsync(string limitId, CancellationToken cancellationToken = default);
}
