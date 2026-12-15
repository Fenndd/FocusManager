using FocusManager.Core.Time;

namespace FocusManager.Core.Triggers.Schedule;

/// <summary>
/// Counts a fixed duration with protected time (PROT-010, C1) inside one process. Only monotonic readings that
/// are shown to be continuous count: the same boot identifier, or none on both sides within this process. A
/// reading that cannot be shown to be continuous, or that went backward, counts nothing and marks the
/// elapsed time as unverified, so the remaining duration is kept instead of shortened. The wall clock is
/// never used.
/// </summary>
/// <remarks>
/// The state lives in memory. Keeping it across a restart or reboot belongs to the platform runtimes, which
/// use the timer engine of T088 for the same rules.
/// </remarks>
public sealed class ProtectedCountdown
{
    private TimeSpan _consumed;
    private bool _checkpointHasMonotonic;
    private TimeSpan _checkpointMonotonic;
    private string? _checkpointBootId;

    public ProtectedCountdown(TimeSpan duration, ProtectedTimeReading start)
    {
        ArgumentNullException.ThrowIfNull(start);
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        Duration = duration;
        SetCheckpoint(start);
    }

    public TimeSpan Duration { get; }

    public TimeSpan Remaining => Duration - _consumed;

    public bool IsExpired => _consumed >= Duration;

    /// <summary>Some elapsed time could not be verified and was not counted.</summary>
    public bool ElapsedUnverified { get; private set; }

    /// <summary>Counts the verified time since the last reading.</summary>
    public void Update(ProtectedTimeReading now)
    {
        ArgumentNullException.ThrowIfNull(now);

        var hasMonotonic = now.Sources.HasFlag(ProtectedTimeSources.Monotonic);
        var sameBoot = now.HasBootId == (_checkpointBootId is not null) && now.BootId == _checkpointBootId;

        if (hasMonotonic && _checkpointHasMonotonic && sameBoot && now.Monotonic >= _checkpointMonotonic)
        {
            var credit = now.Monotonic - _checkpointMonotonic;
            _consumed = credit >= Remaining ? Duration : _consumed + credit;
        }
        else
        {
            ElapsedUnverified = true;
        }

        SetCheckpoint(now);
    }

    private void SetCheckpoint(ProtectedTimeReading reading)
    {
        _checkpointHasMonotonic = reading.Sources.HasFlag(ProtectedTimeSources.Monotonic);
        _checkpointMonotonic = _checkpointHasMonotonic ? reading.Monotonic : TimeSpan.Zero;
        _checkpointBootId = reading.HasBootId ? reading.BootId : null;
    }
}
