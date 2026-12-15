using FocusManager.Core.Time;

namespace FocusManager.Core.Protection.Challenges;

/// <summary>
/// What the host knows about the FocusManager waiting screen (PROT-002, B3). Only <see cref="Visible"/> credits time:
/// an illuminated display alone is insufficient.
/// </summary>
public enum WaitScreenState
{
    /// <summary>The waiting screen is visible and focused (including a focused split-screen window).</summary>
    Visible,

    /// <summary>Closed, minimized, hidden or not focused.</summary>
    Hidden,

    /// <summary>The device is locked.</summary>
    DeviceLocked,

    /// <summary>The display is off.</summary>
    DisplayOff
}

/// <summary>The accrued wait; the only state that must survive a restart (B3).</summary>
public sealed record VisibleWaitSnapshot(TimeSpan Credited);

public readonly record struct VisibleWaitProgress(TimeSpan Credited, TimeSpan Required, bool IsComplete)
{
    public TimeSpan Remaining => Credited >= Required ? TimeSpan.Zero : Required - Credited;
}

/// <summary>
/// Accumulates visible waiting time on the protected clock (PROT-002, PROT-010, B3, T096).
/// </summary>
/// <remarks>
/// Reports carry no timestamp: the accumulator stamps each one with the monotonic reading of
/// <see cref="IProtectedClock"/> when it receives it. A "visible" report vouches for the following
/// <see cref="Freshness"/> window only. At each evaluation the credited time is the overlap of the elapsed monotonic
/// interval with that window, so hidden, locked, display-off and stale periods credit nothing and never reduce the
/// credited amount, repeated or forged reports cannot credit more than the real elapsed time, and a forward jump of
/// the monotonic reading credits at most one window. The wall clock is never read. A new boot, a monotonic reading
/// that goes backward or a clock without a monotonic source credits nothing for that gap
/// (<see cref="TimeUnverified"/>). After a restore nothing is vouched for until the next fresh "visible" report.
/// </remarks>
public sealed class VisibleWaitAccumulator
{
    /// <summary>The default length of time one "visible" report vouches for; hosts report more often than this.</summary>
    public static readonly TimeSpan DefaultFreshness = TimeSpan.FromSeconds(5);

    private readonly object _gate = new();
    private readonly IProtectedClock _clock;
    private TimeSpan _credited;
    private bool _hasAnchor;
    private string? _anchorBootId;
    private TimeSpan _anchorMonotonic;
    private bool _vouching;
    private TimeSpan _vouchStart;

    public VisibleWaitAccumulator(IProtectedClock clock, TimeSpan required, TimeSpan? freshness = null)
        : this(clock, required, freshness, snapshot: null)
    {
    }

    private VisibleWaitAccumulator(IProtectedClock clock, TimeSpan required, TimeSpan? freshness, VisibleWaitSnapshot? snapshot)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        ArgumentOutOfRangeException.ThrowIfLessThan(required, TimeSpan.Zero);
        var window = freshness ?? DefaultFreshness;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);
        Required = required;
        Freshness = window;

        if (snapshot is { } saved && saved.Credited >= TimeSpan.Zero)
        {
            _credited = saved.Credited > required ? required : saved.Credited;
        }
        else if (snapshot is not null)
        {
            StateLost = true;
        }

        Anchor(_clock.Read());
    }

    public TimeSpan Required { get; }

    public TimeSpan Freshness { get; }

    /// <summary>Some elapsed time could not be verified and was not credited.</summary>
    public bool TimeUnverified { get; private set; }

    /// <summary>The restored snapshot was unusable, so the wait restarted from zero (B7).</summary>
    public bool StateLost { get; }

    /// <summary>
    /// Continues a wait from a saved snapshot. A <see langword="null"/> snapshot starts a new wait; an unusable one
    /// (negative credit) also restarts from zero and sets <see cref="StateLost"/>. Nothing is credited for the time
    /// the process was down.
    /// </summary>
    public static VisibleWaitAccumulator Restore(
        IProtectedClock clock,
        TimeSpan required,
        VisibleWaitSnapshot? snapshot,
        TimeSpan? freshness = null) => new(clock, required, freshness, snapshot);

    /// <summary>Records the state of the waiting screen now and returns the progress up to now.</summary>
    public VisibleWaitProgress Report(WaitScreenState state)
    {
        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown waiting screen state.");
        }

        lock (_gate)
        {
            var reading = _clock.Read();
            Credit(reading);
            if (state == WaitScreenState.Visible && _hasAnchor)
            {
                _vouching = true;
                _vouchStart = _anchorMonotonic;
            }
            else
            {
                _vouching = false;
            }

            return Progress();
        }
    }

    /// <summary>Credits what the last report still vouches for and returns the progress.</summary>
    public VisibleWaitProgress Evaluate()
    {
        lock (_gate)
        {
            Credit(_clock.Read());
            return Progress();
        }
    }

    /// <summary>The state to persist (evaluates first).</summary>
    public VisibleWaitSnapshot Snapshot()
    {
        lock (_gate)
        {
            Credit(_clock.Read());
            return new VisibleWaitSnapshot(_credited);
        }
    }

    private VisibleWaitProgress Progress() => new(_credited, Required, _credited >= Required);

    private void Credit(ProtectedTimeReading reading)
    {
        if (!reading.Sources.HasFlag(ProtectedTimeSources.Monotonic))
        {
            // No source the user cannot adjust: credit nothing and vouch for nothing.
            TimeUnverified = true;
            _hasAnchor = false;
            _vouching = false;
            return;
        }

        var sameBoot = _hasAnchor && string.Equals(_anchorBootId, reading.HasBootId ? reading.BootId : null, StringComparison.Ordinal);
        if (!sameBoot || reading.Monotonic < _anchorMonotonic)
        {
            if (_hasAnchor)
            {
                TimeUnverified = true;
            }

            _vouching = false;
            Anchor(reading);
            return;
        }

        if (_vouching && _credited < Required)
        {
            var from = _anchorMonotonic > _vouchStart ? _anchorMonotonic : _vouchStart;
            var vouchEnd = _vouchStart + Freshness;
            var to = reading.Monotonic < vouchEnd ? reading.Monotonic : vouchEnd;
            if (to > from)
            {
                var credit = to - from;
                var room = Required - _credited;
                _credited += credit > room ? room : credit;
            }
        }

        _anchorMonotonic = reading.Monotonic;
    }

    private void Anchor(ProtectedTimeReading reading)
    {
        if (!reading.Sources.HasFlag(ProtectedTimeSources.Monotonic))
        {
            _hasAnchor = false;
            return;
        }

        _hasAnchor = true;
        _anchorBootId = reading.HasBootId ? reading.BootId : null;
        _anchorMonotonic = reading.Monotonic;
    }
}
