using System.Text.Json;
using FocusManager.Core.Statistics;
using Xunit;

namespace FocusManager.Core.Tests.Statistics;

public sealed class StatisticsCalendarsTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 1, 0, 0, TimeSpan.Zero);

    private static SessionRecord Session(string id, DateTimeOffset start, RecordingZone? zone = null) =>
        new(id, id, start, start.AddHours(1), 3600, null, SessionOutcome.Completed, zone);

    [Fact]
    public void MissingZoneOrChangedRules_UseTheStoredOffsetInsteadOfTodaysZone()
    {
        foreach (var id in new[] { "Etc/Unavailable_Fixture", TimeZoneInfo.Utc.Id })
        {
            var zone = new RecordingZone(id, -300);
            var session = Session("study", Start, zone);
            var data = new StatisticsData([session], [], [new BlockedAttemptRecord(
                "a", BlockedAttemptCategory.App, "fixture", Start, zone)]);
            var oldDay = StatisticsCalculator.Day(data, Monday.AddDays(-1), TimeZoneInfo.Utc);
            Assert.Equal(3600, oldDay.FocusedSeconds);
            Assert.Equal(1, oldDay.CompletedSessionCount);
            Assert.Single(oldDay.BlockedAttempts);
        }
    }

    [Fact]
    public void CrossZoneOverlap_AssignsEachInstantOnceAcrossDayBoundaries()
    {
        var west = RecordingZone.At(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"), Start);
        var east = RecordingZone.At(TimeZoneInfo.Utc, Start);
        var data = new StatisticsData([Session("later", Start.AddMinutes(30), east), Session("first", Start, west)], [], []);
        Assert.Equal(3600, StatisticsCalculator.Day(data, Monday.AddDays(-1), TimeZoneInfo.Utc).FocusedSeconds);
        Assert.Equal(1800, StatisticsCalculator.Day(data, Monday, TimeZoneInfo.Utc).FocusedSeconds);
        Assert.Equal(5400, StatisticsCalculator.Progress(data, Monday, TimeZoneInfo.Utc, new HashSet<DateOnly>()).TotalFocusedSeconds);
    }

    [Fact]
    public void OnlyRepresentedProfilesMatter_AllMustAgree_AndClosedDaysKeepTheirOldSchedules()
    {
        var tuesday = Monday.AddDays(1);
        var wednesday = Monday.AddDays(2);
        var off = 1 << (int)DayOfWeek.Tuesday;
        var data = new StatisticsData([Session("study", Start), Session("work", Start)], [], []);
        int Streak(params ProfileRestSchedule[] changes) =>
            StatisticsCalculator.Progress(data with { RestHistory = changes }, wednesday, TimeZoneInfo.Utc,
                new HashSet<DateOnly>()).CurrentStreakDays;

        var study = new ProfileRestSchedule("study", Monday, off);
        var work = new ProfileRestSchedule("work", Monday, off);
        Assert.Equal(0, Streak(study));
        Assert.Equal(1, Streak(study, work, new("unused", Monday, 0)));
        Assert.Equal(1, Streak(study, work, new("study", wednesday, 0)));
        Assert.Equal(0, Streak(study, new("work", wednesday, null)));
        Assert.Equal(1, Streak(study, new("work", tuesday, null)));
        Assert.Equal(1, Streak(study, new("work", Monday, null)));
        Assert.Equal(0, Streak(study, new("study", tuesday, null), new("work", tuesday, null)));
    }

    [Fact]
    public void GraceExpiresAfterTheOpenDay_AndLegacyRestDatesStillPreserveIt()
    {
        var data = new StatisticsData([Session("study", Start)], [], []);
        var tuesday = Monday.AddDays(1);
        var wednesday = Monday.AddDays(2);
        Assert.Equal(1, StatisticsCalculator.Progress(data, tuesday, TimeZoneInfo.Utc, new HashSet<DateOnly>()).CurrentStreakDays);
        Assert.Equal(0, StatisticsCalculator.Progress(data, wednesday, TimeZoneInfo.Utc, new HashSet<DateOnly>()).CurrentStreakDays);
        Assert.Equal(1, StatisticsCalculator.Progress(data, wednesday, TimeZoneInfo.Utc, new HashSet<DateOnly> { tuesday }).CurrentStreakDays);
    }

    [Theory]
    [InlineData("[\"tue\",\"tue\"]")]
    [InlineData("[\"tuesday\"]")]
    [InlineData("[0]")]
    [InlineData("null")]
    public void RestWeekdaysRejectMalformedValues(string json)
    {
        using var document = JsonDocument.Parse(json);
        Assert.Throws<FormatException>(() => ProfileRestSchedule.ReadMask(document.RootElement));
    }
}
