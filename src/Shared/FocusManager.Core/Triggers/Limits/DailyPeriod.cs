using FocusManager.Core.Protection.Emergency;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>
/// The device-calendar daily-period rule (C9) that the time-budget and launch-limit engines share and nothing else.
/// A day is the device calendar date at the moment of the event. A measured span that crosses device midnight is
/// split at the midnight instant, which is found from UTC readings with <see cref="IDeviceCalendar"/>.
/// </summary>
public static class DailyPeriod
{
    /// <summary>Spans longer than this are not split: the whole measured time is charged to the end date.</summary>
    public static readonly TimeSpan MaximumSplitSpan = TimeSpan.FromDays(366);

    /// <summary>
    /// Attributes <paramref name="measured"/> to device dates. <paramref name="startUtc"/> and <paramref name="endUtc"/>
    /// are wall-clock readings; <paramref name="measured"/> is the protected (monotonic) duration of the span. The
    /// parts add up exactly to <paramref name="measured"/>. A span that ends before it starts (the clock was moved back)
    /// is charged to the end date without a split.
    /// </summary>
    public static IReadOnlyList<(DateOnly Date, TimeSpan Span)> Split(
        IDeviceCalendar calendar,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        TimeSpan measured)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentOutOfRangeException.ThrowIfLessThan(measured, TimeSpan.Zero);

        var endDate = calendar.GetLocalDate(endUtc);
        var startDate = calendar.GetLocalDate(startUtc);
        if (endUtc < startUtc || startDate == endDate || endUtc - startUtc > MaximumSplitSpan)
        {
            return measured > TimeSpan.Zero ? [(endDate, measured)] : [];
        }

        var parts = new List<(DateOnly Date, TimeSpan Span)>();
        var cursorDate = startDate;
        var cursorInstant = startUtc;
        var cursorOffset = TimeSpan.Zero;
        while (cursorDate != endDate)
        {
            var boundary = FirstInstantAfterDate(calendar, cursorInstant, endUtc, cursorDate);
            var cut = boundary - startUtc;
            if (cut > measured)
            {
                cut = measured;
            }

            if (cut > cursorOffset)
            {
                parts.Add((cursorDate, cut - cursorOffset));
                cursorOffset = cut;
            }

            cursorInstant = boundary;
            cursorDate = calendar.GetLocalDate(boundary);
        }

        if (measured > cursorOffset)
        {
            parts.Add((endDate, measured - cursorOffset));
        }

        return parts;
    }

    /// <summary>
    /// The smallest instant in (<paramref name="from"/>, <paramref name="to"/>] whose device date is not
    /// <paramref name="date"/>, where <paramref name="from"/> has device date <paramref name="date"/>. Dates do not
    /// decrease along one span, so a bisection finds the device midnight to one tick.
    /// </summary>
    private static DateTimeOffset FirstInstantAfterDate(IDeviceCalendar calendar, DateTimeOffset from, DateTimeOffset to, DateOnly date)
    {
        var low = from;
        var high = to;
        while (high - low > TimeSpan.FromTicks(1))
        {
            var middle = low + TimeSpan.FromTicks((high - low).Ticks / 2);
            if (calendar.GetLocalDate(middle) == date)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return high;
    }
}
