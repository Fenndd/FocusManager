using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Time;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Emergency;

/// <summary>T097: unit tests for emergency exit config validation, allowance ledger, calendars, and state machine.</summary>
public sealed class EmergencyExitTests
{
    private static ProtectionConfig StrictConfig(bool accountSwitchRestriction = false) =>
        new(
            ProtectionLevel.Strict,
            Strict: new StrictProtectionConfig(),
            WindowsAccountSwitchRestriction: accountSwitchRestriction);

    private static FakeProtectedClock NewClock(string? utcIso = null) =>
        new(
            "boot-1",
            TimeSpan.FromMinutes(10),
            utcIso is null
                ? new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero)
                : DateTimeOffset.Parse(utcIso));

    [Fact]
    public void Defaults_MatchOwnerDecisionL1()
    {
        var defaults = EmergencyExitLimits.CreateDefault();

        Assert.True(defaults.Enabled);
        Assert.Equal(1, defaults.MaxUsesPerPeriod);
        Assert.Equal(EmergencyExitPeriod.Day, defaults.Period);
        Assert.Equal(5, defaults.DelayMinutes);
        Assert.Empty(EmergencyExitConfigValidator.Validate(defaults));
    }

    [Fact]
    public void Validator_EnforcesB6BoundsAndRejectsUndefinedPeriod()
    {
        Assert.Empty(EmergencyExitConfigValidator.Validate(new EmergencyExitConfig(true, 1, EmergencyExitPeriod.Day, 1)));
        Assert.Empty(EmergencyExitConfigValidator.Validate(new EmergencyExitConfig(true, 10, EmergencyExitPeriod.Week, 60)));

        Assert.Equal([EmergencyExitConfigIssue.MaxUsesOutOfRange],
            EmergencyExitConfigValidator.Validate(new EmergencyExitConfig(true, -1, EmergencyExitPeriod.Day, 5)));
        Assert.Equal([EmergencyExitConfigIssue.DelayMinutesOutOfRange],
            EmergencyExitConfigValidator.Validate(new EmergencyExitConfig(true, 1, EmergencyExitPeriod.Day, -5)));
        Assert.Equal([EmergencyExitConfigIssue.UnknownPeriod],
            EmergencyExitConfigValidator.Validate(new EmergencyExitConfig(true, 1, (EmergencyExitPeriod)99, 5)));
    }

    [Fact]
    public void Ledger_GetPeriodStart_ComputesMondayForEveryDayOfWeek()
    {
        var expectedMonday = new DateOnly(2026, 12, 14);
        for (var offset = 0; offset < 7; offset++)
        {
            var date = expectedMonday.AddDays(offset);
            Assert.Equal(expectedMonday, EmergencyExitAllowanceLedger.GetPeriodStart(date, EmergencyExitPeriod.Week));
            Assert.Equal(date, EmergencyExitAllowanceLedger.GetPeriodStart(date, EmergencyExitPeriod.Day));
        }

        // Next Monday starts a new week.
        var nextMonday = new DateOnly(2026, 12, 21);
        Assert.Equal(nextMonday, EmergencyExitAllowanceLedger.GetPeriodStart(nextMonday, EmergencyExitPeriod.Week));
    }

    [Fact]
    public void Ledger_RestoreHandlesMissingValidAndCorruptSnapshots()
    {
        var empty = EmergencyExitAllowanceLedger.Restore(null);
        Assert.False(empty.StateLost);
        Assert.Empty(empty.Snapshot().UsesByDate);

        var valid = EmergencyExitAllowanceLedger.Restore(new EmergencyExitLedgerSnapshot(
            new Dictionary<DateOnly, int>
            {
                [new DateOnly(2026, 12, 14)] = 2,
                [new DateOnly(2026, 12, 15)] = 0
            }));
        Assert.False(valid.StateLost);
        Assert.Single(valid.Snapshot().UsesByDate);
        Assert.Equal(2, valid.Snapshot().UsesByDate[new DateOnly(2026, 12, 14)]);

        var corrupt = EmergencyExitAllowanceLedger.Restore(new EmergencyExitLedgerSnapshot(
            new Dictionary<DateOnly, int>
            {
                [new DateOnly(2026, 12, 14)] = -1
            }));
        Assert.True(corrupt.StateLost);
        Assert.Empty(corrupt.Snapshot().UsesByDate);
    }

    [Fact]
    public void Ledger_TryConsumeIsAtomicUnderParallelContention()
    {
        var ledger = new EmergencyExitAllowanceLedger(new EmergencyExitConfig(MaxUsesPerPeriod: 3));
        var date = new DateOnly(2026, 12, 14);

        var grantedCount = 0;
        Parallel.For(0, 64, i =>
        {
            if (ledger.TryConsume(date, out _))
            {
                Interlocked.Increment(ref grantedCount);
            }
        });

        Assert.Equal(3, grantedCount);
        Assert.Equal(3, ledger.GetStatus(date).UsedInPeriod);
    }

    [Fact]
    public void Ledger_ChangingPeriodPreservesConsumptionAcrossRestarts()
    {
        var ledger = new EmergencyExitAllowanceLedger();
        var monday = new DateOnly(2026, 12, 14);
        Assert.True(ledger.TryConsume(monday, out _));
        Assert.True(ledger.GetStatus(monday).IsExhausted);

        var tuesday = monday.AddDays(1);
        Assert.Equal(0, ledger.GetStatus(tuesday).UsedInPeriod);
        var weekly = new EmergencyExitConfig(true, 2, EmergencyExitPeriod.Week, 5);
        var reopened = EmergencyExitAllowanceLedger.Restore(ledger.Snapshot(), weekly);
        Assert.Equal(1, reopened.GetStatus(tuesday).UsedInPeriod);
        Assert.True(reopened.TryConsume(tuesday, out var weeklyAfter));
        Assert.True(weeklyAfter.IsExhausted);
        Assert.True(EmergencyExitAllowanceLedger.Restore(reopened.Snapshot()).GetStatus(tuesday).IsExhausted);
    }

    [Fact]
    public void StateMachine_DeniesWhenWallClockUnavailable()
    {
        var clock = new MonotonicOnlyClock();
        var ledger = new EmergencyExitAllowanceLedger();
        var machine = new EmergencyExitStateMachine(
            "s1", StrictConfig(), clock, FixedOffsetDeviceCalendar.Utc, ledger);

        var status = machine.Request();

        Assert.Equal(EmergencyExitState.Denied, status.State);
        Assert.Equal(EmergencyExitDenialReason.CalendarUnavailable, status.DenialReason);
        Assert.Null(status.Grant);
    }

    [Fact]
    public void StateMachine_DoesNotCompleteWhenMonotonicSourceMissing()
    {
        var clock = new WallOnlyClock();
        var ledger = new EmergencyExitAllowanceLedger();
        var machine = new EmergencyExitStateMachine(
            "s1", StrictConfig(), clock, FixedOffsetDeviceCalendar.Utc, ledger);

        Assert.Equal(EmergencyExitState.Waiting, machine.Request().State);
        machine.ReportScreen(WaitScreenState.Visible);
        clock.Wall += TimeSpan.FromMinutes(10);
        var status = machine.ReportScreen(WaitScreenState.Visible);

        Assert.Equal(EmergencyExitState.Waiting, status.State);
        Assert.Equal(TimeSpan.Zero, status.Wait.Credited);
        Assert.True(status.TimeUnverified);
        Assert.Null(status.Grant);
        Assert.Empty(ledger.Snapshot().UsesByDate);
    }

    [Fact]
    public void StateMachine_DeniesInvalidStrictConfiguration()
    {
        var clock = NewClock();
        var ledger = new EmergencyExitAllowanceLedger();

        var missingStrict = new EmergencyExitStateMachine(
            "s1", new ProtectionConfig(ProtectionLevel.Strict), clock, FixedOffsetDeviceCalendar.Utc, ledger);
        Assert.Equal(EmergencyExitDenialReason.InvalidConfiguration, missingStrict.Request().DenialReason);

        var outOfRange = new EmergencyExitStateMachine(
            "s2", StrictConfig(), clock, FixedOffsetDeviceCalendar.Utc, new EmergencyExitAllowanceLedger(new EmergencyExitConfig(MaxUsesPerPeriod: 11)));
        Assert.Equal(EmergencyExitDenialReason.InvalidConfiguration, outOfRange.Request().DenialReason);
    }

    [Fact]
    public void StateMachine_RequestWhileWaitingIsIdempotent_AndCancelInIdleOrGrantedIsNoOp()
    {
        var clock = NewClock();
        var ledger = new EmergencyExitAllowanceLedger(new EmergencyExitConfig(DelayMinutes: 1));
        var machine = new EmergencyExitStateMachine(
            "s1", StrictConfig(accountSwitchRestriction: true), clock, FixedOffsetDeviceCalendar.Utc, ledger);

        // Idle cancel stays Idle.
        Assert.Equal(EmergencyExitState.Idle, machine.Cancel().State);
        Assert.Equal(TimeSpan.Zero, machine.SaveWaitProgress().Credited);

        Assert.Equal(EmergencyExitState.Waiting, machine.Request().State);
        machine.ReportScreen(WaitScreenState.Visible);
        clock.Advance(TimeSpan.FromSeconds(5));

        // Second Request while Waiting keeps accrued progress.
        var stillWaiting = machine.Request();
        Assert.Equal(EmergencyExitState.Waiting, stillWaiting.State);
        Assert.Equal(TimeSpan.FromSeconds(5), stillWaiting.Wait.Credited);
        Assert.Equal(TimeSpan.FromSeconds(5), machine.SaveWaitProgress().Credited);

        for (var i = 0; i < 11; i++)
        {
            machine.ReportScreen(WaitScreenState.Visible);
            clock.Advance(TimeSpan.FromSeconds(5));
        }

        Assert.True(machine.Evaluate().Wait.IsComplete);
        Assert.Empty(ledger.Snapshot().UsesByDate);
        var granted = machine.Confirm();
        Assert.Equal(EmergencyExitState.Granted, granted.State);
        Assert.NotNull(granted.Grant);
        Assert.Equal("s1", granted.Grant!.SessionId);
        Assert.True(granted.Grant.ReleaseOtherSessionRestrictions);
        Assert.True(granted.Grant.ReleaseAccountSwitchRestriction);

        // Granted is terminal: Request, Cancel, ReportScreen never undo or double-charge.
        Assert.Equal(EmergencyExitState.Granted, machine.Request().State);
        Assert.Equal(EmergencyExitState.Granted, machine.Cancel().State);
        Assert.Equal(EmergencyExitState.Granted, machine.ReportScreen(WaitScreenState.Visible).State);
        Assert.Equal(1, ledger.Snapshot().UsesByDate[new DateOnly(2026, 12, 14)]);
        Assert.Equal(TimeSpan.Zero, machine.SaveWaitProgress().Credited);
    }

    [Fact]
    public void CompletedWait_RestartRequiresConfirmation_ThenChargesExactlyOnce()
    {
        var clock = NewClock();
        var ledger = new EmergencyExitAllowanceLedger();
        var machine = new EmergencyExitStateMachine("restart", StrictConfig(), clock, FixedOffsetDeviceCalendar.Utc, ledger);
        var ready = machine.Request(new VisibleWaitSnapshot(TimeSpan.FromMinutes(5)));
        Assert.True(ready.Wait.IsComplete);
        Assert.Equal(EmergencyExitState.Waiting, ready.State);
        Assert.Empty(ledger.Snapshot().UsesByDate);
        Assert.Equal(EmergencyExitState.Granted, machine.Confirm().State);
        Assert.Equal(EmergencyExitState.Granted, machine.Confirm().State);
        Assert.Equal(1, Assert.Single(ledger.Snapshot().UsesByDate).Value);
    }

    [Fact]
    public void StateMachine_ValidatesArguments()
    {
        var clock = NewClock();
        var ledger = new EmergencyExitAllowanceLedger();
        var config = StrictConfig();

        Assert.Throws<ArgumentException>(() =>
            new EmergencyExitStateMachine("   ", config, clock, FixedOffsetDeviceCalendar.Utc, ledger));
        Assert.Throws<ArgumentNullException>(() =>
            new EmergencyExitStateMachine("s1", null!, clock, FixedOffsetDeviceCalendar.Utc, ledger));
        Assert.Throws<ArgumentNullException>(() =>
            new EmergencyExitStateMachine("s1", config, null!, FixedOffsetDeviceCalendar.Utc, ledger));
        Assert.Throws<ArgumentNullException>(() =>
            new EmergencyExitStateMachine("s1", config, clock, null!, ledger));
        Assert.Throws<ArgumentNullException>(() =>
            new EmergencyExitStateMachine("s1", config, clock, FixedOffsetDeviceCalendar.Utc, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new EmergencyExitStateMachine("s1", config, clock, FixedOffsetDeviceCalendar.Utc, ledger, TimeSpan.Zero));

        var machine = new EmergencyExitStateMachine("s1", config, clock, FixedOffsetDeviceCalendar.Utc, ledger);
        Assert.Throws<ArgumentOutOfRangeException>(() => machine.ReportScreen((WaitScreenState)99));
    }

    [Fact]
    public void DeviceCalendars_ResolveExpectedDatesAndValidateOffsets()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedOffsetDeviceCalendar(TimeSpan.FromHours(15)));
        Assert.Throws<ArgumentNullException>(() => new TimeZoneDeviceCalendar(null!));

        var utcTime = new DateTimeOffset(2026, 12, 14, 22, 30, 0, TimeSpan.Zero);
        var plusTwo = new FixedOffsetDeviceCalendar(TimeSpan.FromHours(2));
        Assert.Equal(new DateOnly(2026, 12, 15), plusTwo.GetLocalDate(utcTime));

        var customTz = TimeZoneInfo.CreateCustomTimeZone("TestPlus3", TimeSpan.FromHours(3), "Test+3", "Test+3");
        var tzCalendar = new TimeZoneDeviceCalendar(customTz);
        Assert.Equal(new DateOnly(2026, 12, 15), tzCalendar.GetLocalDate(utcTime));
    }

    [Fact]
    public void Ledger_Restore_RejectsOverflowingOrOutOfBoundsPositiveCountsAndSignalsStateLost()
    {
        var corruptSnapshot = new EmergencyExitLedgerSnapshot(new Dictionary<DateOnly, int>
        {
            [new DateOnly(2026, 12, 14)] = int.MaxValue,
            [new DateOnly(2026, 12, 15)] = 1
        });

        var restored = EmergencyExitAllowanceLedger.Restore(corruptSnapshot);
        Assert.True(restored.StateLost);

        var weeklyConfig = new EmergencyExitConfig(true, 1, EmergencyExitPeriod.Week, 5);
        var status = restored.GetStatus(new DateOnly(2026, 12, 15));
        Assert.Equal(0, status.UsedInPeriod);

        var overBoundSnapshot = new EmergencyExitLedgerSnapshot(new Dictionary<DateOnly, int>
        {
            [new DateOnly(2026, 12, 14)] = EmergencyExitAllowanceLedger.MaxRestoredUsesPerDate + 1
        });
        var restoredOverBound = EmergencyExitAllowanceLedger.Restore(overBoundSnapshot);
        Assert.True(restoredOverBound.StateLost);

        var atBoundSnapshot = new EmergencyExitLedgerSnapshot(new Dictionary<DateOnly, int>
        {
            [new DateOnly(2026, 12, 14)] = EmergencyExitAllowanceLedger.MaxRestoredUsesPerDate,
            [new DateOnly(2026, 12, 15)] = EmergencyExitAllowanceLedger.MaxRestoredUsesPerDate
        });
        var restoredAtBound = EmergencyExitAllowanceLedger.Restore(atBoundSnapshot, weeklyConfig);
        Assert.False(restoredAtBound.StateLost);
        var weekStatus = restoredAtBound.GetStatus(new DateOnly(2026, 12, 15));
        Assert.Equal(2 * EmergencyExitAllowanceLedger.MaxRestoredUsesPerDate, weekStatus.UsedInPeriod);
        Assert.True(weekStatus.IsExhausted);
        Assert.False(restoredAtBound.TryConsume(new DateOnly(2026, 12, 15), out _));
    }

    private sealed class MonotonicOnlyClock : IProtectedClock
    {
        public ProtectedTimeReading Read() =>
            new(ProtectedTimeSources.Monotonic | ProtectedTimeSources.BootIdentifier, "boot-1", TimeSpan.FromMinutes(1), default);
    }

    private sealed class WallOnlyClock : IProtectedClock
    {
        public DateTimeOffset Wall { get; set; } = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

        public ProtectedTimeReading Read() =>
            new(ProtectedTimeSources.WallClock, null, TimeSpan.Zero, Wall);
    }
}
