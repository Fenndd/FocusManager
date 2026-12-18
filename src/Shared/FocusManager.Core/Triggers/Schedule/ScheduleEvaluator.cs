using System.Globalization;

namespace FocusManager.Core.Triggers.Schedule;

/// <summary>
/// Pure evaluation of a profile's weekly schedule windows at one instant (TRG-002; C3, C3.1, C4). The result
/// depends only on the windows, the instant and the zone, so the same call after a restart, a clock change or
/// a zone change gives the answer for the new situation.
/// </summary>
/// <remarks>
/// Occurrences are built over a bounded range of local dates around the instant. A continuous schedule
/// covers the whole recurring local week, reported with the fixed key <see cref="ScheduleOccurrence.ContinuousKey"/>.
/// A DST gap can remove a weekly break for one occurrence without making the schedule continuous.
/// </remarks>
public static class ScheduleEvaluator
{
    private const int DaysBefore = 14;
    private const int DaysAfter = 21;
    private const long TicksPerWeek = 7 * TimeSpan.TicksPerDay;

    public static ScheduleSnapshot Evaluate(IReadOnlyList<ScheduleWindow> windows, DateTimeOffset instantUtc, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(zone);

        var usable = windows.Where(w => w.IsUsable).ToList();
        if (usable.Count == 0)
        {
            return new ScheduleSnapshot(null, null, null);
        }

        var today = TimeZoneInfo.ConvertTime(instantUtc, zone).Date;
        var intervals = new List<(DateTimeOffset Start, DateTimeOffset End, string WindowId)>();

        for (var offset = -DaysBefore; offset < DaysAfter; offset++)
        {
            var date = today.AddDays(offset);
            foreach (var window in usable)
            {
                if (!window.Days.Contains(date.DayOfWeek))
                {
                    continue;
                }

                var (startLocal, endLocal) = LocalBounds(window, date);
                var start = LocalTimeConverter.EarliestInstantAtOrAfter(zone, startLocal);
                var end = LocalTimeConverter.EarliestInstantAtOrAfter(zone, endLocal);
                if (end > start)
                {
                    intervals.Add((start, end, window.Id));
                }
            }
        }

        var chains = Unite(intervals);

        ScheduleOccurrence? current = null;
        DateTimeOffset? nextStart = null;
        foreach (var chain in chains)
        {
            if (chain.Start <= instantUtc && instantUtc < chain.End)
            {
                current = ToOccurrence(chain, CoversWeek(usable));
            }
            else if (chain.Start > instantUtc)
            {
                nextStart = chain.Start;
                break;
            }
        }

        DateTimeOffset? nextTransition = current is null ? nextStart : current.EndUtc;
        if (current is not null)
        {
            // The start of the next occurrence is the first chain that begins after the open one ends.
            nextStart = current.EndUtc is { } end
                ? chains.Where(c => c.Start >= end).Select(c => (DateTimeOffset?)c.Start).FirstOrDefault()
                : null;
        }

        return new ScheduleSnapshot(current, nextStart, nextTransition);
    }

    private static (DateTime Start, DateTime End) LocalBounds(ScheduleWindow window, DateTime date)
    {
        if (window.AllDay)
        {
            return (date, date.AddDays(1));
        }

        var start = date + window.Start.ToTimeSpan();
        var end = (window.End > window.Start ? date : date.AddDays(1)) + window.End.ToTimeSpan();
        return (start, end);
    }

    private static List<Chain> Unite(List<(DateTimeOffset Start, DateTimeOffset End, string WindowId)> intervals)
    {
        var chains = new List<Chain>();
        foreach (var interval in intervals.OrderBy(i => i.Start).ThenBy(i => i.End))
        {
            if (chains.Count > 0 && interval.Start <= chains[^1].End)
            {
                var last = chains[^1];
                last.End = interval.End > last.End ? interval.End : last.End;
                last.WindowIds.Add(interval.WindowId);
            }
            else
            {
                chains.Add(new Chain(interval.Start, interval.End, interval.WindowId));
            }
        }

        return chains;
    }

    private static bool CoversWeek(IReadOnlyList<ScheduleWindow> windows)
    {
        var spans = new List<(long Start, long End)>();
        foreach (var window in windows)
        {
            var startInDay = window.AllDay ? 0L : window.Start.Ticks;
            var endInDay = window.AllDay ? TimeSpan.TicksPerDay : window.End.Ticks;
            foreach (var day in window.Days)
            {
                if ((uint)day >= 7)
                {
                    continue; // An unsupported weekday cannot match a calendar date.
                }

                // Both the calendar and the repeating mask keep an overnight window on its start day.
                var dayStart = ((int)day + 6) % 7 * TimeSpan.TicksPerDay;
                var start = dayStart + startInDay;
                var end = dayStart + endInDay + (endInDay <= startInDay ? TimeSpan.TicksPerDay : 0L);
                spans.Add((start, Math.Min(end, TicksPerWeek)));
                if (end > TicksPerWeek)
                {
                    spans.Add((0L, end - TicksPerWeek));
                }
            }
        }

        long coveredUntil = 0;
        foreach (var span in spans.OrderBy(s => s.Start))
        {
            if (span.Start > coveredUntil)
            {
                return false;
            }

            coveredUntil = Math.Max(coveredUntil, span.End);
            if (coveredUntil == TicksPerWeek)
            {
                return true;
            }
        }

        return false;
    }

    private static ScheduleOccurrence ToOccurrence(Chain chain, bool continuous)
    {
        var ids = chain.WindowIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
        return continuous
            ? new ScheduleOccurrence(ScheduleOccurrence.ContinuousKey, chain.Start, null, ids)
            : new ScheduleOccurrence(KeyFor(chain.Start), chain.Start, chain.End, ids);
    }

    public static string KeyFor(DateTimeOffset startUtc) =>
        startUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private sealed class Chain
    {
        public Chain(DateTimeOffset start, DateTimeOffset end, string windowId)
        {
            Start = start;
            End = end;
            WindowIds = [windowId];
        }

        public DateTimeOffset Start { get; }

        public DateTimeOffset End { get; set; }

        public List<string> WindowIds { get; }
    }
}
