using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Time;

namespace FocusManager.Core.Protection.Emergency;

/// <summary>
/// Strict-level emergency exit state machine (PROT-005, L1, B3, B6, C9, SM-004).
/// </summary>
/// <remarks>
/// Reuses <see cref="VisibleWaitAccumulator"/> over <see cref="IProtectedClock"/> so only focused visible
/// waiting advances the delay, and shares an <see cref="EmergencyExitAllowanceLedger"/> per OS user per device
/// across profiles. Allowances are charged only when the exit is granted, never on request or cancellation.
/// </remarks>
public sealed class EmergencyExitStateMachine
{
    private readonly object _gate = new();
    private readonly ProtectionConfig _protection;
    private readonly IProtectedClock _clock;
    private readonly IDeviceCalendar _calendar;
    private readonly EmergencyExitAllowanceLedger _ledger;
    private readonly TimeSpan? _freshness;

    private EmergencyExitState _state = EmergencyExitState.Idle;
    private EmergencyExitDenialReason _denialReason = EmergencyExitDenialReason.None;
    private VisibleWaitAccumulator? _wait;
    private VisibleWaitProgress? _finalWait;
    private bool _finalStateLost;
    private bool _finalTimeUnverified;
    private EmergencyExitGrant? _grant;

    public EmergencyExitStateMachine(
        string sessionId,
        ProtectionConfig protection,
        IProtectedClock clock,
        IDeviceCalendar calendar,
        EmergencyExitAllowanceLedger ledger,
        TimeSpan? freshness = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        SessionId = sessionId;
        _protection = protection ?? throw new ArgumentNullException(nameof(protection));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        if (freshness is { } window)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);
        }

        _freshness = freshness;
    }

    public string SessionId { get; }

    /// <summary>
    /// Starts an emergency exit request (or re-evaluates from <see cref="EmergencyExitState.Cancelled"/> or
    /// <see cref="EmergencyExitState.Denied"/>). Idempotent while <see cref="EmergencyExitState.Waiting"/> or
    /// <see cref="EmergencyExitState.Granted"/>.
    /// </summary>
    public EmergencyExitStatus Request(VisibleWaitSnapshot? savedWait = null)
    {
        lock (_gate)
        {
            if (_state is EmergencyExitState.Waiting or EmergencyExitState.Granted)
            {
                return BuildStatus();
            }

            _grant = null;
            _finalWait = null;
            _finalStateLost = false;
            _finalTimeUnverified = false;

            if (_protection.Level != ProtectionLevel.Strict)
            {
                return TransitionDenied(EmergencyExitDenialReason.NotStrictSession);
            }

            if (_protection.Strict is null
                || EmergencyExitConfigValidator.Validate(_protection.Strict.EmergencyExit).Count > 0)
            {
                return TransitionDenied(EmergencyExitDenialReason.InvalidConfiguration);
            }

            var emergencyConfig = _protection.Strict.EmergencyExit;
            if (!emergencyConfig.Enabled)
            {
                return TransitionDenied(EmergencyExitDenialReason.Disabled);
            }

            var reading = _clock.Read();
            if (!reading.Sources.HasFlag(ProtectedTimeSources.WallClock))
            {
                return TransitionDenied(EmergencyExitDenialReason.CalendarUnavailable);
            }

            var deviceDate = _calendar.GetLocalDate(reading.WallClockUtc);
            var allowance = _ledger.GetStatus(deviceDate, emergencyConfig);
            if (allowance.IsExhausted)
            {
                return TransitionDenied(EmergencyExitDenialReason.AllowanceExhausted, allowance);
            }

            var required = TimeSpan.FromMinutes(emergencyConfig.DelayMinutes);
            _wait = VisibleWaitAccumulator.Restore(_clock, required, savedWait, _freshness);
            _state = EmergencyExitState.Waiting;
            _denialReason = EmergencyExitDenialReason.None;
            return BuildStatus(allowance);
        }
    }

    /// <summary>Records the waiting screen state now and transitions to granted if the wait completed.</summary>
    public EmergencyExitStatus ReportScreen(WaitScreenState screenState)
    {
        if (!Enum.IsDefined(screenState))
        {
            throw new ArgumentOutOfRangeException(nameof(screenState), screenState, "Unknown waiting screen state.");
        }

        lock (_gate)
        {
            if (_state != EmergencyExitState.Waiting || _wait is null)
            {
                return BuildStatus();
            }

            var progress = _wait.Report(screenState);
            if (progress.IsComplete)
            {
                CompleteWait(progress);
            }

            return BuildStatus();
        }
    }

    /// <summary>Evaluates credited visible time (and completes if ready) without issuing a new screen report.</summary>
    public EmergencyExitStatus Evaluate()
    {
        lock (_gate)
        {
            if (_state != EmergencyExitState.Waiting || _wait is null)
            {
                return BuildStatus();
            }

            var progress = _wait.Evaluate();
            if (progress.IsComplete)
            {
                CompleteWait(progress);
            }

            return BuildStatus();
        }
    }

    /// <summary>Gets the current status, evaluating any vouched-for wait time if waiting.</summary>
    public EmergencyExitStatus GetStatus() => Evaluate();

    /// <summary>
    /// Cancels an active wait (or abandons it on session end). Drops accrued wait time and never charges the allowance (B3, B6).
    /// </summary>
    public EmergencyExitStatus Cancel()
    {
        lock (_gate)
        {
            if (_state == EmergencyExitState.Waiting)
            {
                _wait = null;
                _state = EmergencyExitState.Cancelled;
                _denialReason = EmergencyExitDenialReason.None;
            }

            return BuildStatus();
        }
    }

    /// <summary>The accrued wait to persist across restarts while waiting (B3).</summary>
    public VisibleWaitSnapshot SaveWaitProgress()
    {
        lock (_gate)
        {
            return _state == EmergencyExitState.Waiting && _wait is not null
                ? _wait.Snapshot()
                : new VisibleWaitSnapshot(TimeSpan.Zero);
        }
    }

    private void CompleteWait(VisibleWaitProgress completedProgress)
    {
        var reading = _clock.Read();
        if (!reading.Sources.HasFlag(ProtectedTimeSources.WallClock))
        {
            _wait = null;
            _state = EmergencyExitState.Denied;
            _denialReason = EmergencyExitDenialReason.CalendarUnavailable;
            return;
        }

        var deviceDate = _calendar.GetLocalDate(reading.WallClockUtc);
        var emergencyConfig = _protection.Strict!.EmergencyExit;
        if (!_ledger.TryConsume(deviceDate, emergencyConfig, out _))
        {
            _wait = null;
            _state = EmergencyExitState.Denied;
            _denialReason = EmergencyExitDenialReason.AllowanceExhausted;
            return;
        }

        _state = EmergencyExitState.Granted;
        _denialReason = EmergencyExitDenialReason.None;
        _finalWait = completedProgress;
        _finalStateLost = _wait?.StateLost ?? false;
        _finalTimeUnverified = _wait?.TimeUnverified ?? false;
        _wait = null;
        _grant = new EmergencyExitGrant(
            SessionId,
            ReleaseOtherSessionRestrictions: true,
            ReleaseAccountSwitchRestriction: _protection.WindowsAccountSwitchRestriction,
            GrantedOnDeviceDate: deviceDate);
    }

    private EmergencyExitStatus TransitionDenied(
        EmergencyExitDenialReason reason,
        EmergencyExitAllowanceStatus? allowance = null)
    {
        _wait = null;
        _finalWait = null;
        _finalStateLost = false;
        _finalTimeUnverified = false;
        _grant = null;
        _state = EmergencyExitState.Denied;
        _denialReason = reason;
        return BuildStatus(allowance);
    }

    private EmergencyExitStatus BuildStatus(EmergencyExitAllowanceStatus? precomputedAllowance = null)
    {
        var required = GetRequiredWait();
        var waitProgress = _finalWait
            ?? (_wait is not null
                ? _wait.Evaluate()
                : new VisibleWaitProgress(TimeSpan.Zero, required, IsComplete: false));

        var allowance = precomputedAllowance ?? TryReadAllowance();
        var stateLost = _finalStateLost || (_wait?.StateLost ?? false) || _ledger.StateLost;
        var timeUnverified = _finalTimeUnverified || (_wait?.TimeUnverified ?? false);

        return new EmergencyExitStatus(
            SessionId,
            _state,
            _denialReason,
            waitProgress,
            allowance,
            _grant,
            stateLost,
            timeUnverified);
    }

    private TimeSpan GetRequiredWait()
    {
        if (_protection.Level == ProtectionLevel.Strict
            && _protection.Strict is { } strict
            && EmergencyExitConfigValidator.Validate(strict.EmergencyExit).Count == 0)
        {
            return TimeSpan.FromMinutes(strict.EmergencyExit.DelayMinutes);
        }

        return TimeSpan.Zero;
    }

    private EmergencyExitAllowanceStatus? TryReadAllowance()
    {
        if (_protection.Level != ProtectionLevel.Strict
            || _protection.Strict is null
            || EmergencyExitConfigValidator.Validate(_protection.Strict.EmergencyExit).Count > 0)
        {
            return null;
        }

        var reading = _clock.Read();
        if (!reading.Sources.HasFlag(ProtectedTimeSources.WallClock))
        {
            return null;
        }

        var deviceDate = _calendar.GetLocalDate(reading.WallClockUtc);
        return _ledger.GetStatus(deviceDate, _protection.Strict.EmergencyExit);
    }
}
