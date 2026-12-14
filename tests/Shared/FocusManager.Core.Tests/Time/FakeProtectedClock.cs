using FocusManager.Core.Time;

namespace FocusManager.Core.Tests.Time;

/// <summary>
/// An adjustable <see cref="IProtectedClock"/> for tests (T088): advance or suspend (both move the
/// suspend-inclusive monotonic reading and the wall clock), set the wall clock, shift daylight saving,
/// jump the monotonic reading, and reboot with a new boot identifier.
/// </summary>
internal sealed class FakeProtectedClock : IProtectedClock
{
    private int _bootCount;

    public FakeProtectedClock(string? bootId, TimeSpan monotonic, DateTimeOffset wallClockUtc, bool wallClockTrusted = false)
    {
        BootIdentifierAvailable = bootId is not null;
        BootId = bootId;
        Monotonic = monotonic;
        WallClockUtc = wallClockUtc.ToUniversalTime();
        WallClockTrusted = wallClockTrusted;
    }

    public bool BootIdentifierAvailable { get; set; }

    public string? BootId { get; private set; }

    public TimeSpan Monotonic { get; private set; }

    public DateTimeOffset WallClockUtc { get; private set; }

    public bool WallClockTrusted { get; set; }

    /// <summary>The local UTC offset; daylight saving changes only this.</summary>
    public TimeSpan LocalOffset { get; private set; }

    public DateTimeOffset LocalWallClock => WallClockUtc.ToOffset(LocalOffset);

    public ProtectedTimeReading Read()
    {
        var sources = ProtectedTimeSources.Monotonic | ProtectedTimeSources.WallClock;
        if (BootIdentifierAvailable)
        {
            sources |= ProtectedTimeSources.BootIdentifier;
        }

        if (WallClockTrusted)
        {
            sources |= ProtectedTimeSources.TrustedWallClock;
        }

        return new ProtectedTimeReading(sources, BootIdentifierAvailable ? BootId : null, Monotonic, WallClockUtc);
    }

    /// <summary>Real time passes: monotonic and wall clock both move.</summary>
    public void Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        Monotonic += elapsed;
        WallClockUtc += elapsed;
    }

    /// <summary>The device sleeps; the suspend-inclusive monotonic reading keeps counting (C1).</summary>
    public void Suspend(TimeSpan duration) => Advance(duration);

    /// <summary>The user sets the wall clock; nothing else changes.</summary>
    public void SetWallClock(TimeSpan delta) => WallClockUtc += delta;

    /// <summary>A daylight-saving change: the local offset moves, UTC does not.</summary>
    public void ShiftDaylightSaving(TimeSpan delta) => LocalOffset += delta;

    /// <summary>A faulty or manipulated monotonic reading within the same boot.</summary>
    public void JumpMonotonic(TimeSpan delta) => Monotonic += delta;

    /// <summary>
    /// A reboot: a new boot identifier, the monotonic reading restarts at <paramref name="monotonicAfterBoot"/>,
    /// and the wall clock moves by <paramref name="wallClockDelta"/> (the real downtime, or a manipulated value).
    /// </summary>
    public void Reboot(TimeSpan wallClockDelta, TimeSpan monotonicAfterBoot)
    {
        _bootCount++;
        BootId = $"fake-boot-{_bootCount}-{Guid.NewGuid():N}";
        Monotonic = monotonicAfterBoot;
        WallClockUtc += wallClockDelta;
    }
}
