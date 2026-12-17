using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Time;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>Exact local foreground geometry. Time slices from distinct boots cannot overlap.</summary>
internal static class UsageCoverage
{
    private const ProtectedTimeSources Required = ProtectedTimeSources.Monotonic | ProtectedTimeSources.WallClock;

    public static IReadOnlyList<TargetUsageSpan> Attribute(UsageInterval interval)
    {
        if (!interval.Target.IsValid || interval.DeviceZone is null
            || !interval.Start.HasBootId || !interval.End.HasBootId
            || !string.Equals(interval.Start.BootId, interval.End.BootId, StringComparison.Ordinal)
            || !interval.Start.Sources.HasFlag(Required) || !interval.End.Sources.HasFlag(Required)
            || interval.Start.Monotonic < TimeSpan.Zero || interval.End.Monotonic <= interval.Start.Monotonic)
        {
            return [];
        }

        var cursor = interval.Start.Monotonic.Ticks;
        var spans = new List<TargetUsageSpan>();
        foreach (var (date, time) in DailyPeriod.Split(new TimeZoneDeviceCalendar(interval.DeviceZone),
                     interval.Start.WallClockUtc, interval.End.WallClockUtc, interval.End.Monotonic - interval.Start.Monotonic))
        {
            var end = checked(cursor + time.Ticks);
            var span = new TargetUsageSpan(date, interval.Start.BootId!, cursor, end);
            if (!span.IsValid)
            {
                return [];
            }

            spans.Add(span);
            cursor = end;
        }

        return spans;
    }

    /// <summary>
    /// Append only newly observed time. Existing slices own their device date even if a clock change caused a replay
    /// with a different wall reading. Adjacent spans of one boot/day are compacted without discarding history.
    /// </summary>
    public static IReadOnlyList<TargetUsageSpan> Add(TargetUsageSpan observed, IReadOnlyList<TargetUsageSpan> existing)
    {
        var additions = new List<TargetUsageSpan>();
        var cursor = observed.StartTicks;
        foreach (var old in existing.OrderBy(s => s.StartTicks))
        {
            if (old.EndTicks <= cursor)
            {
                continue;
            }

            if (old.StartTicks >= observed.EndTicks)
            {
                break;
            }

            if (old.StartTicks > cursor)
            {
                additions.Add(observed with { StartTicks = cursor, EndTicks = old.StartTicks });
            }

            cursor = old.EndTicks;
        }

        if (cursor < observed.EndTicks)
        {
            additions.Add(observed with { StartTicks = cursor });
        }

        return additions.Count == 0 ? existing : Unite(existing.Concat(additions));
    }

    public static long Total(IEnumerable<TargetUsageSpan> spans)
    {
        long ticks = 0;
        foreach (var span in Unite(spans))
        {
            var duration = span.EndTicks - span.StartTicks;
            ticks = duration > long.MaxValue - ticks ? long.MaxValue : ticks + duration;
        }

        return ticks;
    }

    private static IReadOnlyList<TargetUsageSpan> Unite(IEnumerable<TargetUsageSpan> spans)
    {
        var result = new List<TargetUsageSpan>();
        foreach (var group in spans.GroupBy(s => (s.DeviceDate, s.BootId)))
        {
            TargetUsageSpan? pending = null;
            foreach (var span in group.OrderBy(s => s.StartTicks).ThenBy(s => s.EndTicks))
            {
                if (pending is null)
                {
                    pending = span;
                }
                else if (pending.EndTicks >= span.StartTicks)
                {
                    pending = pending with { EndTicks = Math.Max(pending.EndTicks, span.EndTicks) };
                }
                else
                {
                    result.Add(pending);
                    pending = span;
                }
            }

            if (pending is not null)
            {
                result.Add(pending);
            }
        }

        return result;
    }
}
