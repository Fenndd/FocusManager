using FocusManager.Core.Statistics;
using Xunit;

namespace FocusManager.Core.Tests.Statistics;

/// <summary>Device-date arithmetic used by the statistics rules (G6): Monday weeks and local day starts.</summary>
public sealed class DeviceCalendarTests
{
    private static TimeZoneInfo Zone(string id) => TimeZoneInfo.FindSystemTimeZoneById(id);

    [Theory]
    [InlineData("2026-12-13", "2026-12-07")] // Sunday belongs to the Monday-started week that began six days earlier.
    [InlineData("2026-12-14", "2026-12-14")] // Monday starts its own week.
    [InlineData("2026-12-20", "2026-12-14")]
    public void WeekStart_IsTheMondayOfTheContainingWeek(string day, string expectedMonday)
    {
        Assert.Equal(DateOnly.ParseExact(expectedMonday, "yyyy-MM-dd"), StatisticsCalculator.WeekStart(DateOnly.ParseExact(day, "yyyy-MM-dd")));
    }

    [Fact]
    public void StartOfDay_IsLocalMidnightInTheDeviceZone()
    {
        // Bratislava is UTC+1 in December and UTC+2 from 29 March 2026.
        Assert.Equal(
            DateTimeOffset.Parse("2026-12-13T23:00:00Z"),
            DeviceCalendar.StartOfDay(new DateOnly(2026, 12, 14), Zone("Europe/Bratislava")));
        Assert.Equal(
            DateTimeOffset.Parse("2026-03-28T23:00:00Z"),
            DeviceCalendar.StartOfDay(new DateOnly(2026, 3, 29), Zone("Europe/Bratislava")));
        Assert.Equal(
            DateTimeOffset.Parse("2026-03-29T22:00:00Z"),
            DeviceCalendar.StartOfDay(new DateOnly(2026, 3, 30), Zone("Europe/Bratislava")));
    }

    [Fact]
    public void StartOfDay_WhenMidnightRepeats_UsesTheFirstMidnight()
    {
        Assert.Equal(DateTimeOffset.Parse("2009-11-01T02:30:00Z"),
            DeviceCalendar.StartOfDay(new DateOnly(2009, 11, 1), Zone("America/St_Johns")));
    }

    [Fact]
    public void StartOfDay_WhenMidnightIsSkipped_UsesTheFirstValidInstant()
    {
        // São Paulo skipped directly from 23:59:59 on Nov 3 to 01:00 on Nov 4.
        Assert.Equal(DateTimeOffset.Parse("2018-11-04T03:00:00Z"),
            DeviceCalendar.StartOfDay(new DateOnly(2018, 11, 4), Zone("America/Sao_Paulo")));
    }

    [Fact]
    public void StartOfDay_InUtc_IsMidnightUtc()
    {
        Assert.Equal(DateTimeOffset.Parse("2026-12-14T00:00:00Z"), DeviceCalendar.StartOfDay(new DateOnly(2026, 12, 14), TimeZoneInfo.Utc));
    }

    [Fact]
    public void LocalDate_UsesTheDeviceZoneNotUtc()
    {
        var instant = DateTimeOffset.Parse("2026-12-14T23:30:00Z");

        Assert.Equal(new DateOnly(2026, 12, 14), DeviceCalendar.LocalDate(instant, TimeZoneInfo.Utc));
        Assert.Equal(new DateOnly(2026, 12, 15), DeviceCalendar.LocalDate(instant, Zone("Europe/Bratislava")));
        Assert.Equal(new DateOnly(2026, 12, 14), DeviceCalendar.LocalDate(instant, Zone("America/New_York")));
    }
}
