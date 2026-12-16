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

/// <summary>An absolute counter value to store.</summary>
public sealed record LimitCounterValue(LimitCounterKey Key, long Value);

/// <summary>Values to store in one atomic step.</summary>
public sealed record LimitLedgerCommit(IReadOnlyList<LimitCounterValue> Counters, IReadOnlyList<LimitAnchor> Anchors);

/// <summary>
/// Device-local durable storage of daily limit counters and launch anchors (TRG-003, TRG-004, C9, C10).
/// Implementations never synchronize this state. A commit is all or nothing.
/// </summary>
public interface ILimitLedgerStore
{
    Task<LimitCounterRead> ReadCounterAsync(LimitCounterKey key, CancellationToken cancellationToken = default);

    Task<LimitAnchorRead> ReadAnchorAsync(string limitId, string targetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores every value, or none. Returns <see langword="false"/> and changes nothing when a row that the commit
    /// would overwrite is corrupt or newer.
    /// </summary>
    Task<bool> CommitAsync(LimitLedgerCommit commit, CancellationToken cancellationToken = default);

    /// <summary>Removes every counter and anchor of a limit.</summary>
    Task DeleteLimitAsync(string limitId, CancellationToken cancellationToken = default);
}
