using FocusManager.Core.Triggers.Schedule;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Schedule;

/// <summary>
/// Checks the "earliest instant at which the clock reads the time or later" rule (C3.1) against a brute-force
/// scan of the zone, including a zone with a 30-minute daylight-saving shift.
/// </summary>
public sealed class LocalTimeConverterTests
{
    public static IEnumerable<object[]> TransitionDays()
    {
        yield return new object[] { "Europe/Bratislava", "2026-03-29" };
        yield return new object[] { "Europe/Bratislava", "2026-10-25" };
        yield return new object[] { "America/New_York", "2026-03-08" };
        yield return new object[] { "America/New_York", "2026-11-01" };
        yield return new object[] { "Australia/Sydney", "2026-10-04" };
        yield return new object[] { "Australia/Sydney", "2027-04-04" };
        yield return new object[] { "Australia/Lord_Howe", "2026-10-04" };
        yield return new object[] { "Australia/Lord_Howe", "2027-04-04" };
        yield return new object[] { "Asia/Kolkata", "2026-12-14" };
    }

    [Theory]
    [MemberData(nameof(TransitionDays))]
    public void EveryLocalMinute_ConvertsToTheEarliestInstantThatReadsItOrLater(string zoneId, string day)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var start = DateTime.SpecifyKind(DateTime.Parse(day, System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Unspecified).AddDays(-1);

        for (var minute = 0; minute < 3 * 24 * 60; minute++)
        {
            var local = start.AddMinutes(minute);
            var instant = LocalTimeConverter.EarliestInstantAtOrAfter(zone, local);

            Assert.True(Read(zone, instant) >= local, $"{zoneId} {local:s}: the clock reads {Read(zone, instant):s} at {instant:O}");
            Assert.True(Read(zone, instant.AddSeconds(-1)) < local, $"{zoneId} {local:s}: {instant:O} is not the earliest instant");

            // No earlier instant reads the time either (scan the previous 26 hours in five-minute steps).
            for (var back = 5; back <= 26 * 60; back += 5)
            {
                Assert.True(Read(zone, instant.AddMinutes(-back)) < local, $"{zoneId} {local:s}: {instant.AddMinutes(-back):O} already reads it");
            }
        }
    }

    [Fact]
    public void IanaIdentifiersFromTheProfileFormatResolve()
    {
        foreach (var id in new[] { "Europe/Bratislava", "America/New_York", "Asia/Tokyo", "Australia/Lord_Howe", "UTC" })
        {
            Assert.NotNull(TimeZoneInfo.FindSystemTimeZoneById(id));
        }
    }

    private static DateTime Read(TimeZoneInfo zone, DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant, zone).DateTime;
}
