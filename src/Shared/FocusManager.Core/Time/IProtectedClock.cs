namespace FocusManager.Core.Time;

/// <summary>
/// Time sources a platform clock could provide for one reading (PROT-010, T088).
/// </summary>
[Flags]
public enum ProtectedTimeSources
{
    None = 0,

    /// <summary>A monotonic reading that the user cannot set and that includes sleep (C1).</summary>
    Monotonic = 1,

    /// <summary>An identifier that changes on every reboot, which proves monotonic continuity.</summary>
    BootIdentifier = 2,

    /// <summary>The wall clock, which the user can change.</summary>
    WallClock = 4,

    /// <summary>
    /// The wall clock has been confirmed by a source the user cannot change, for example a network
    /// time check. Only then does it count as evidence for downtime across a reboot.
    /// </summary>
    TrustedWallClock = 8
}

/// <summary>One reading from <see cref="IProtectedClock"/>.</summary>
/// <param name="Sources">The sources this reading actually provides.</param>
/// <param name="BootId">Changes on every reboot; <see langword="null"/> without <see cref="ProtectedTimeSources.BootIdentifier"/>.</param>
/// <param name="Monotonic">Time since an arbitrary origin fixed for the boot, including sleep.</param>
/// <param name="WallClockUtc">The wall clock in UTC; trusted only with <see cref="ProtectedTimeSources.TrustedWallClock"/>.</param>
public sealed record ProtectedTimeReading(
    ProtectedTimeSources Sources,
    string? BootId,
    TimeSpan Monotonic,
    DateTimeOffset WallClockUtc)
{
    public bool HasBootId => Sources.HasFlag(ProtectedTimeSources.BootIdentifier) && BootId is not null;

    public bool HasTrustedWallClock =>
        Sources.HasFlag(ProtectedTimeSources.WallClock) && Sources.HasFlag(ProtectedTimeSources.TrustedWallClock);
}

/// <summary>
/// Time that the user cannot adjust (PROT-010, F6). Platform implementations belong to T091 (Windows)
/// and T093 (Android); shared code and tests use this port only.
/// </summary>
public interface IProtectedClock
{
    /// <summary>Takes a reading. The monotonic value never decreases within one boot.</summary>
    ProtectedTimeReading Read();
}
