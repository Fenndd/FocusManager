using FocusManager.Core.Tests.Time;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Schedule;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Schedule;

public sealed class ScheduleSourceTests
{
    private static readonly TimeZoneInfo Bratislava = TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava");

    private static readonly ScheduleWindow Weekdays = new(
        "w1",
        true,
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
        new TimeOnly(9, 0),
        new TimeOnly(13, 0));

    private static FakeProtectedClock ClockAt(string utc) =>
        new("boot-1", TimeSpan.FromSeconds(1000), DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void Source_ReportsScheduleKindAndIdentity()
    {
        var source = new ScheduleActivationSource("sched", "p9", [Weekdays], ClockAt("2026-12-14T08:00:00Z"), new MutableTimeZoneProvider(Bratislava));

        var report = source.Evaluate();

        Assert.Equal("sched", report.SourceId);
        Assert.Equal("p9", report.ProfileId);
        Assert.Equal(TriggerKind.Schedule, report.Kind);
        Assert.Equal("sched", ((IActivationSource)source).SourceId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingWallClock_CannotOpenAWindowFromAnUnavailableField(bool useStaleWall)
    {
        var start = ClockAt("2026-12-14T08:00:00Z").Read();
        var clock = new ReadingClock(start with
        {
            Sources = start.Sources & ~ProtectedTimeSources.WallClock,
            WallClockUtc = useStaleWall ? start.WallClockUtc : default
        });
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, new MutableTimeZoneProvider(Bratislava));

        var report = source.Evaluate();

        Assert.Equal(ActivationState.Unavailable, report.State);
        Assert.Null(report.OccurrenceId);
        Assert.Null(source.CurrentRun);
    }

    [Fact]
    public void MissingWallClock_DoesNotInterruptProtectedRunOrRestartExpiredOccurrence()
    {
        var start = ClockAt("2026-12-14T08:00:00Z").Read();
        var clock = new ReadingClock(start);
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, new MutableTimeZoneProvider(Bratislava));
        var active = source.Evaluate();

        clock.Reading = start with
        {
            Sources = start.Sources & ~ProtectedTimeSources.WallClock,
            Monotonic = start.Monotonic + TimeSpan.FromHours(1),
            WallClockUtc = default
        };
        var withoutWall = source.Evaluate();
        Assert.Equal(ActivationState.Active, withoutWall.State);
        Assert.Equal(active.OccurrenceId, withoutWall.OccurrenceId);
        Assert.Equal(TimeSpan.FromHours(3), withoutWall.ProtectedRemaining);

        clock.Reading = clock.Reading with { Monotonic = start.Monotonic + TimeSpan.FromHours(4) };
        Assert.Equal(ActivationState.Unavailable, source.Evaluate().State);
        Assert.Null(source.CurrentRun);

        clock.Reading = clock.Reading with { Sources = start.Sources, WallClockUtc = start.WallClockUtc };
        Assert.Equal(ActivationReasonCode.ScheduleAlreadyRan, source.Evaluate().Reason);
        clock.Reading = clock.Reading with { WallClockUtc = start.WallClockUtc.AddDays(1) };
        Assert.Equal(ActivationState.Active, source.Evaluate().State);
    }

    [Fact]
    public void ClockWithoutMonotonicSource_KeepsTheRemainingDurationAndReportsUnverified()
    {
        var clock = new NoMonotonicClock(DateTimeOffset.Parse("2026-12-14T08:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, new MutableTimeZoneProvider(Bratislava));

        var first = source.Evaluate();
        clock.Wall += TimeSpan.FromHours(10);
        var later = source.Evaluate();

        Assert.Equal(ActivationState.Active, first.State);
        Assert.Equal(ActivationState.Active, later.State);
        Assert.Equal(TimeSpan.FromHours(4), later.ProtectedRemaining);
        Assert.True(source.CurrentRun!.ElapsedUnverified);
    }

    [Fact]
    public void ChangedBootIdentifier_CountsNothingAndKeepsTheRemainingDuration()
    {
        var clock = ClockAt("2026-12-14T08:00:00Z");
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, new MutableTimeZoneProvider(Bratislava));
        source.Evaluate();
        clock.Advance(TimeSpan.FromHours(1));

        clock.Reboot(TimeSpan.FromHours(5), TimeSpan.FromSeconds(10));
        var report = source.Evaluate();

        Assert.Equal(ActivationState.Active, report.State);
        Assert.Equal(TimeSpan.FromHours(4), report.ProtectedRemaining);
        Assert.True(source.CurrentRun!.ElapsedUnverified);
    }

    [Fact]
    public void MonotonicReadingGoingBackward_DoesNotShortenTheRun()
    {
        var clock = ClockAt("2026-12-14T08:00:00Z");
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, new MutableTimeZoneProvider(Bratislava));
        source.Evaluate();
        clock.Advance(TimeSpan.FromHours(1));
        source.Evaluate();

        clock.JumpMonotonic(TimeSpan.FromMinutes(-30));
        var report = source.Evaluate();

        Assert.Equal(TimeSpan.FromHours(3), report.ProtectedRemaining);
        Assert.True(source.CurrentRun!.ElapsedUnverified);
    }

    [Fact]
    public void ExtremeMonotonicJump_EndsTheRunWithoutOverflow()
    {
        var clock = ClockAt("2026-12-14T08:00:00Z");
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, new MutableTimeZoneProvider(Bratislava));
        source.Evaluate();

        clock.JumpMonotonic(TimeSpan.FromDays(100000));
        clock.SetWallClock(TimeSpan.FromHours(1));
        var report = source.Evaluate();

        Assert.Equal(ActivationState.Inactive, report.State);
        Assert.Equal(ActivationReasonCode.ScheduleAlreadyRan, report.Reason);
    }

    [Fact]
    public void RemembersOnlyRecentRuns_AndOldOnesCanStartAgain()
    {
        var clock = ClockAt("2026-12-14T08:00:00Z");
        var zones = new MutableTimeZoneProvider(Bratislava);
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, zones);

        // 40 completed daily runs: the first one falls out of the bounded memory.
        for (var day = 0; day < 40; day++)
        {
            Assert.Equal(ActivationState.Active, source.Evaluate().State);
            clock.Advance(TimeSpan.FromHours(4));
            Assert.Equal(ActivationState.Inactive, source.Evaluate().State);
            clock.SetWallClock(TimeSpan.FromDays(1));
            clock.SetWallClock(-TimeSpan.FromHours(4));
            // Skip weekends by moving to a weekday start.
            while (TimeZoneInfo.ConvertTime(clock.WallClockUtc, Bratislava).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                clock.SetWallClock(TimeSpan.FromDays(1));
            }
        }

        clock.SetWallClock(DateTimeOffset.Parse("2026-12-14T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture) - clock.WallClockUtc);

        Assert.Equal(ActivationState.Active, source.Evaluate().State);
    }

    [Fact]
    public async Task ConcurrentEvaluations_StartExactlyOneRun()
    {
        var clock = ClockAt("2026-12-14T08:00:00Z");
        var source = new ScheduleActivationSource("s", "p1", [Weekdays], clock, new MutableTimeZoneProvider(Bratislava));

        var reports = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(source.Evaluate)));

        Assert.All(reports, r => Assert.Equal(TimeSpan.FromHours(4), r.ProtectedRemaining));
        Assert.All(reports, r => Assert.Equal("2026-12-14T08:00:00Z", r.OccurrenceId));
    }

    [Fact]
    public void Evaluator_RejectsNothingForEmptyWindowLists()
    {
        var snapshot = ScheduleEvaluator.Evaluate([], DateTimeOffset.UnixEpoch, Bratislava);

        Assert.Null(snapshot.Current);
        Assert.Null(snapshot.NextStartUtc);
        Assert.Null(snapshot.NextTransitionUtc);
    }

    [Fact]
    public void LocalZoneProvider_ReturnsTheBclLocalZone()
    {
        Assert.Same(TimeZoneInfo.Local, new LocalTimeZoneProvider().Current);
    }

    [Fact]
    public void ProtectedCountdown_RejectsNegativeDuration()
    {
        var reading = new ProtectedTimeReading(ProtectedTimeSources.Monotonic, null, TimeSpan.Zero, DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentOutOfRangeException>(() => new ProtectedCountdown(TimeSpan.FromSeconds(-1), reading));
    }

    private sealed class ReadingClock(ProtectedTimeReading reading) : IProtectedClock
    {
        public ProtectedTimeReading Reading { get; set; } = reading;

        public ProtectedTimeReading Read() => Reading;
    }

    private sealed class NoMonotonicClock : IProtectedClock
    {
        public NoMonotonicClock(DateTimeOffset wall) => Wall = wall;

        public DateTimeOffset Wall { get; set; }

        public ProtectedTimeReading Read() => new(ProtectedTimeSources.WallClock, null, TimeSpan.Zero, Wall);
    }
}
