using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Triggers.Limits;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>The shared device-calendar daily-period rule (C9).</summary>
public sealed class DailyPeriodTests
{
    private static readonly IDeviceCalendar Bratislava = new TimeZoneDeviceCalendar(TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava"));

    [Fact]
    public void SpanInsideOneDate_IsChargedToThatDate()
    {
        var parts = DailyPeriod.Split(Bratislava, At("2026-03-10T09:00:00Z"), At("2026-03-10T09:30:00Z"), TimeSpan.FromMinutes(30));

        Assert.Equal([(new DateOnly(2026, 3, 10), TimeSpan.FromMinutes(30))], parts);
    }

    [Fact]
    public void SpanCrossingDeviceMidnight_IsSplitAtTheMidnightInstant()
    {
        var parts = DailyPeriod.Split(Bratislava, At("2026-03-09T22:50:00Z"), At("2026-03-09T23:10:00Z"), TimeSpan.FromMinutes(20));

        Assert.Equal([(new DateOnly(2026, 3, 9), TimeSpan.FromMinutes(10)), (new DateOnly(2026, 3, 10), TimeSpan.FromMinutes(10))], parts);
    }

    [Fact]
    public void SpanCrossingTwoMidnights_HasThreeParts_AddingUpToTheMeasuredTime()
    {
        var measured = TimeSpan.FromHours(50);
        var parts = DailyPeriod.Split(Bratislava, At("2026-03-09T12:00:00Z"), At("2026-03-11T14:00:00Z"), measured);

        Assert.Equal(3, parts.Count);
        Assert.Equal(measured, parts.Aggregate(TimeSpan.Zero, (sum, part) => sum + part.Span));
        Assert.Equal(new DateOnly(2026, 3, 9), parts[0].Date);
        Assert.Equal(TimeSpan.FromHours(11), parts[0].Span);
        Assert.Equal(new DateOnly(2026, 3, 10), parts[1].Date);
        Assert.Equal(TimeSpan.FromHours(24), parts[1].Span);
        Assert.Equal(new DateOnly(2026, 3, 11), parts[2].Date);
    }

    [Fact]
    public void BackwardSpan_IsChargedToTheEndDateWithoutSplit()
    {
        var parts = DailyPeriod.Split(Bratislava, At("2026-03-10T00:30:00Z"), At("2026-03-09T23:30:00Z"), TimeSpan.FromMinutes(5));

        Assert.Equal([(new DateOnly(2026, 3, 10), TimeSpan.FromMinutes(5))], parts);
    }

    [Fact]
    public void MeasuredTimeShorterThanWallSpan_StillAddsUpToMeasuredTime()
    {
        // The wall clock moved forward during the span: the cut is clamped to the measured duration.
        var parts = DailyPeriod.Split(Bratislava, At("2026-03-09T22:00:00Z"), At("2026-03-10T01:00:00Z"), TimeSpan.FromMinutes(30));

        // The midnight cut lies one hour into the span, beyond the 30 measured minutes, so all of it is on 9 March.
        Assert.Equal([(new DateOnly(2026, 3, 9), TimeSpan.FromMinutes(30))], parts);
    }

    [Fact]
    public void ZeroMeasuredTime_HasNoParts()
    {
        Assert.Empty(DailyPeriod.Split(Bratislava, At("2026-03-09T22:00:00Z"), At("2026-03-10T01:00:00Z"), TimeSpan.Zero));
    }

    [Fact]
    public void FixedOffsetCalendar_SplitsAtItsOwnMidnight()
    {
        var utc = FixedOffsetDeviceCalendar.Utc;
        var parts = DailyPeriod.Split(utc, At("2026-03-09T23:55:00Z"), At("2026-03-10T00:05:00Z"), TimeSpan.FromMinutes(10));

        Assert.Equal([(new DateOnly(2026, 3, 9), TimeSpan.FromMinutes(5)), (new DateOnly(2026, 3, 10), TimeSpan.FromMinutes(5))], parts);
    }

    [Fact]
    public void SpanLongerThanTheSplitLimit_IsChargedToTheEndDate()
    {
        var parts = DailyPeriod.Split(Bratislava, At("2025-01-01T00:00:00Z"), At("2026-03-10T00:00:00Z"), TimeSpan.FromHours(1));

        Assert.Equal([(new DateOnly(2026, 3, 10), TimeSpan.FromHours(1))], parts);
    }

    private static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);
}
