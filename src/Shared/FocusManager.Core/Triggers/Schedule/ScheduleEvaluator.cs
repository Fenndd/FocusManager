using System.Globalization;

namespace FocusManager.Core.Triggers.Schedule;

/// <summary>
/// Pure evaluation of a profile's weekly schedule windows at one instant (TRG-002; C3, C3.1, C4). The result
/// depends only on the windows, the instant and the zone, so the same call after a restart, a clock change or
/// a zone change gives the answer for the new situation.
/// </summary>
/// <remarks>
/// Occurrences are built for the local dates from 14 days before to 21 days after the instant. A united
/// occurrence that stays open for 8 days or more can only come from windows that cover the whole week, so it
/// is reported as continuous (never closing) with the fixed key <see cref="ScheduleOccurrence.ContinuousKey"/>.
/// </remarks>
public static class ScheduleEvaluator
{
    private const int DaysBefore = 14;
    private const int DaysAfter = 21;
    private static readonly TimeSpan ContinuousThreshold = TimeSpan.FromDays(8);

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
                current = ToOccurrence(chain);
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

    private static ScheduleOccurrence ToOccurrence(Chain chain)
    {
        var ids = chain.WindowIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
        return chain.End - chain.Start >= ContinuousThreshold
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
