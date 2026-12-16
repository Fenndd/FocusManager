namespace FocusManager.Core.Statistics;

/// <summary>
/// Device-date arithmetic for statistics (G6): the local date of an instant, and the first instant of a local day.
/// Uses only the supplied <see cref="TimeZoneInfo"/>; it reads no clock.
/// </summary>
public static class DeviceCalendar
{
    // Local offsets range from UTC-12 to UTC+14, so local midnight of a date lies within this window of 00:00 UTC.
    private const long MaxWestOffsetSeconds = 15 * 3600;
    private const long MaxEastOffsetSeconds = 14 * 3600;

    /// <summary>The device date on which <paramref name="instant"/> falls in <paramref name="zone"/>.</summary>
    public static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }

    /// <summary>
    /// The first instant of <paramref name="day"/> in <paramref name="zone"/>: local midnight, or the first instant of
    /// the day when a daylight-saving change skips midnight. Found by bisection over whole seconds, so it does not depend
    /// on <see cref="TimeZoneInfo.ConvertTimeToUtc(DateTime, TimeZoneInfo)"/> and its invalid-time exception.
    /// </summary>
    public static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);

        var anchor = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeSeconds();
        var low = anchor - MaxWestOffsetSeconds;
        var high = anchor + MaxEastOffsetSeconds;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (LocalDate(DateTimeOffset.FromUnixTimeSeconds(middle), zone) >= day)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return DateTimeOffset.FromUnixTimeSeconds(low);
    }
}
