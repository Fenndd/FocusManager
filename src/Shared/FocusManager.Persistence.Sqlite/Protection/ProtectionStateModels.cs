using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Emergency;

namespace FocusManager.Persistence.Sqlite.Protection;

/// <summary>
/// Outcome of loading one device-local protection record (T098, OB B7). The store never throws for these
/// states and never substitutes a default value for them; the host decides how to recover.
/// </summary>
public enum ProtectionRecordStatus
{
    /// <summary>The record exists, is readable and was written by this or an older build.</summary>
    Valid,

    /// <summary>No record exists for the requested key.</summary>
    Missing,

    /// <summary>The record exists but its columns or content cannot be read or fail validation. Left unchanged.</summary>
    Corrupt,

    /// <summary>The record was written with a newer row format than this build reads. Left unchanged.</summary>
    UnsupportedVersion
}

/// <summary>A loaded record with its outcome. <see cref="Value"/> is non-null only when <see cref="Status"/> is Valid.</summary>
public sealed record ProtectionRecord<T>(ProtectionRecordStatus Status, T? Value);

/// <summary>A resumable emergency-exit wait for one session (B3, PROT-005): the required visible time and the credited part.</summary>
public sealed record ResumableExitWait(string SessionId, TimeSpan Required, VisibleWaitSnapshot Snapshot);

public enum EmergencyExitConsumeOutcome
{
    /// <summary>One use was charged to the device date in the same transaction as the check.</summary>
    Consumed,

    /// <summary>The allowance for the current period was already used up; nothing was charged.</summary>
    AllowanceExhausted,

    /// <summary>The ledger is corrupt; nothing was charged. The host decides on loss recovery (B7).</summary>
    LedgerCorrupt,

    /// <summary>The ledger uses a newer row format; nothing was charged.</summary>
    LedgerUnsupportedVersion,
    SettingsCorrupt,
    SettingsChangedOrDisabled
}

/// <summary>Result of <see cref="SqliteProtectionStateStore.TryConsumeEmergencyExitAsync"/>.</summary>
public sealed record EmergencyExitConsumeResult(EmergencyExitConsumeOutcome Outcome, EmergencyExitAllowanceStatus? Allowance);
