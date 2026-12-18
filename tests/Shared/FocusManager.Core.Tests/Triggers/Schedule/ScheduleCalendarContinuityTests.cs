using System.Globalization;
using FocusManager.Core.Profiles;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Schedule;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Schedule;

public sealed class ScheduleCalendarContinuityTests
{
    private static readonly TimeZoneInfo Bratislava = TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava");

    private const string WeeklyGapProfile = """
        {
          "schemaVersion": 4,
          "documentKind": "profile",
          "profileId": "calendar-gap",
          "name": "Calendar gap",
          "mode": "allowlist",
          "restWeekdays": [],
          "createdAtUtc": "2027-01-01T00:00:00Z",
          "sharedRules": {},
          "platformRules": {},
          "triggers": {
            "schedules": [
              {"id":"mon-sat","enabled":true,"daysOfWeek":["mon","tue","wed","thu","fri","sat"],"startTime":"00:00","endTime":"00:00","allDay":true},
              {"id":"sunday-early","enabled":true,"daysOfWeek":["sun"],"startTime":"00:00","endTime":"02:00","allDay":false},
              {"id":"sunday-late","enabled":true,"daysOfWeek":["sun"],"startTime":"03:00","endTime":"00:00","allDay":false},
              {"id":"disabled-gap","enabled":false,"daysOfWeek":["sun"],"startTime":"02:00","endTime":"03:00","allDay":false}
            ]
          },
          "protection": {"level":"normal"},
          "sync": {"revision":1,"deleted":false,"deletedAtUtc":null}
        }
        """;

    [Fact]
    public void SkippedWeeklyGapStillHasTheNextRealFiniteBoundary()
    {
        var windows = ScheduleProfileReader.Read(ProfileDocumentMapper.FromJson(WeeklyGapProfile));
        var end = Utc("2027-04-04T00:00:00Z");
        var next = Utc("2027-04-04T01:00:00Z");
        foreach (var now in new[] { "2027-03-28T00:59:59Z", "2027-03-28T01:00:00Z", "2027-04-01T10:00:00Z" })
        {
            // The local Sunday 02:00-03:00 closure was skipped by spring-forward on March 28.
            var result = ScheduleEvaluator.Evaluate(windows, Utc(now), Bratislava);
            var occurrence = Assert.IsType<ScheduleOccurrence>(result.Current);
            Assert.False(occurrence.IsContinuous);
            Assert.Equal("2027-03-21T02:00:00Z", occurrence.Key);
            Assert.Equal(end, occurrence.EndUtc);
            Assert.Equal(end, result.NextTransitionUtc);
            Assert.Equal(next, result.NextStartUtc);
        }

        var closed = ScheduleEvaluator.Evaluate(windows, end, Bratislava);
        Assert.Null(closed.Current);
        Assert.Equal(next, closed.NextTransitionUtc);
        Assert.Equal("2027-04-04T01:00:00Z", ScheduleEvaluator.Evaluate(windows, next, Bratislava).Current?.Key);
    }

    [Fact]
    public void StoredProfileActivationUsesProtectedRemainingAndDoesNotReopenTheCompletedOccurrence()
    {
        var duringMergedOccurrence = Utc("2027-03-28T01:00:00Z");
        var remaining = Utc("2027-04-04T00:00:00Z") - duringMergedOccurrence;
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromMinutes(1), duringMergedOccurrence);
        var source = new ScheduleActivationSource(
            "schedule", ProfileDocumentMapper.FromJson(WeeklyGapProfile), clock, new MutableTimeZoneProvider(Bratislava));

        var started = source.Evaluate();
        Assert.Equal(ActivationState.Active, started.State);
        Assert.Equal("2027-03-21T02:00:00Z", started.OccurrenceId);
        Assert.Equal(remaining, started.ProtectedRemaining);

        clock.JumpMonotonic(remaining);
        var rewound = source.Evaluate();
        Assert.Equal(ActivationState.Inactive, rewound.State);
        Assert.Equal(ActivationReasonCode.ScheduleAlreadyRan, rewound.Reason);

        clock.SetWallClock(Utc("2027-04-04T01:00:00Z") - clock.WallClockUtc);
        Assert.Equal("2027-04-04T01:00:00Z", source.Evaluate().OccurrenceId);
    }

    [Fact]
    public void ExactWeeklyCoverageIsContinuousAcrossWeekRolloverAndDaylightSaving()
    {
        var days = Enum.GetValues<DayOfWeek>();
        ScheduleWindow[] windows =
        [
            new("overnight", true, days, new TimeOnly(21, 0), new TimeOnly(9, 0)),
            new("daytime", true, days, new TimeOnly(8, 0), new TimeOnly(21, 0))
        ];
        foreach (var now in new[] { "2027-03-28T01:00:00Z", "2027-10-31T01:00:00Z", "2027-04-04T23:00:00Z" })
        {
            var result = ScheduleEvaluator.Evaluate(windows, Utc(now), Bratislava);
            var occurrence = Assert.IsType<ScheduleOccurrence>(result.Current);
            Assert.True(occurrence.IsContinuous);
            Assert.Equal(ScheduleOccurrence.ContinuousKey, occurrence.Key);
            Assert.Null(result.NextTransitionUtc);
            Assert.Null(result.NextStartUtc);
        }
    }

    private static DateTimeOffset Utc(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);
}
