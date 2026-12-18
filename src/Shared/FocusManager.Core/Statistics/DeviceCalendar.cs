namespace FocusManager.Core.Statistics;

/// <summary>
/// Device-date arithmetic for statistics (G6): the local date of an instant, and the first instant of a local day.
/// Uses only the supplied <see cref="TimeZoneInfo"/>; it reads no clock.
/// </summary>
public static class DeviceCalendar
{
    /// <summary>The device date on which <paramref name="instant"/> falls in <paramref name="zone"/>.</summary>
    public static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }

    /// <summary>The first instant reaching a device date, including its first midnight if midnight repeats.</summary>
    public static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone) =>
        new(GetDayBoundary(day, zone).FirstTicks, TimeSpan.Zero);

    internal static DayBoundary GetDayBoundary(DateOnly day, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);

        var midnight = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        if (zone.IsAmbiguousTime(midnight))
        {
            // A rollback can return to yesterday after midnight has already occurred. The two valid UTC
            // midnights bracket the exact offset transition. The new date is absent during [rollback, second).
            var offsets = zone.GetAmbiguousTimeOffsets(midnight);
            var earlierOffset = offsets.Max();
            var first = ClampUtcTicks(midnight.Ticks - earlierOffset.Ticks);
            var second = ClampUtcTicks(midnight.Ticks - offsets.Min().Ticks);
            var rollback = FirstMatchingSecond(first, second, ticks =>
                zone.GetUtcOffset(new DateTimeOffset(ticks, TimeSpan.Zero)) != earlierOffset);
            return new DayBoundary(first, rollback, second);
        }

        // Every supported UTC offset lies within ±14 h. This also finds the first valid instant if the
        // new date starts after midnight (or the next attainable date if the entire date was skipped).
        const long offsetBound = 14 * TimeSpan.TicksPerHour;
        var low = ClampUtcTicks(midnight.Ticks - offsetBound);
        var high = ClampUtcTicks(midnight.Ticks + offsetBound);
        return new DayBoundary(FirstMatchingSecond(low, high, ticks =>
            LocalDate(new DateTimeOffset(ticks, TimeSpan.Zero), zone) >= day));
    }

    private static long ClampUtcTicks(long ticks) =>
        Math.Clamp(ticks, DateTimeOffset.MinValue.UtcTicks, DateTimeOffset.MaxValue.UtcTicks);

    private static long FirstMatchingSecond(long lowTicks, long highTicks, Func<long, bool> matches)
    {
        // Keep the whole-second calendar rule: some Windows historical rules encode a transition
        // using the preceding second's final millisecond rather than the next second's first tick.
        var low = lowTicks / TimeSpan.TicksPerSecond;
        var high = highTicks / TimeSpan.TicksPerSecond;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (matches(middle * TimeSpan.TicksPerSecond))
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return low * TimeSpan.TicksPerSecond;
    }

    // Before FirstTicks the date is earlier. A rollback gap is also earlier; otherwise the date is
    // at least the requested date. This is a cumulative boundary, shared by adjacent date buckets.
    internal readonly record struct DayBoundary(long FirstTicks, long? RollbackTicks = null, long? SecondTicks = null)
    {
        internal long ElapsedAtOrAfter(long start, long end)
        {
            long After(long boundary) => Math.Max(0, end - Math.Max(start, boundary));

            return RollbackTicks is { } rollback && SecondTicks is { } second
                ? After(FirstTicks) - (After(rollback) - After(second))
                : After(FirstTicks);
        }
    }
}
