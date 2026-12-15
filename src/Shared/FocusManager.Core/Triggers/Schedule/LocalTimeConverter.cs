namespace FocusManager.Core.Triggers.Schedule;

/// <summary>
/// Converts a local wall-clock time to an instant by one rule that also covers daylight-saving changes: the
/// earliest instant at which the zone's clock reads that time or later (C3.1).
/// </summary>
/// <remarks>
/// A time inside a spring-forward gap becomes the instant the clock skips past it. A time that occurs twice at
/// a fall-back change becomes its first occurrence. Other times give the single instant at which they occur.
/// </remarks>
public static class LocalTimeConverter
{
    // Offsets stay within -12 h to +14 h, so the instant lies in [local - 15 h, local + 15 h].
    private static readonly TimeSpan Margin = TimeSpan.FromHours(15);
    private static readonly TimeSpan SampleStep = TimeSpan.FromHours(1);

    public static DateTimeOffset EarliestInstantAtOrAfter(TimeZoneInfo zone, DateTime local)
    {
        var localAsUtc = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Utc));
        var low = localAsUtc - Margin;
        var high = localAsUtc + Margin;

        // Split [low, high] into stretches with one UTC offset. A stretch [from, to) at offset o reads
        // local time t + o, so the earliest instant in it that reads at least `local` is max(from, local - o).
        var from = low;
        var offset = zone.GetUtcOffset(low);
        var previous = low;

        for (var t = low + SampleStep; ; t += SampleStep)
        {
            var sample = t > high ? high : t;
            var sampleOffset = zone.GetUtcOffset(sample);
            if (sampleOffset != offset)
            {
                var change = FindChange(zone, previous, sample, sampleOffset);
                if (Candidate(from, change, offset, localAsUtc) is { } found)
                {
                    return found;
                }

                from = change;
                offset = sampleOffset;
            }

            previous = sample;
            if (sample == high)
            {
                break;
            }
        }

        return Candidate(from, DateTimeOffset.MaxValue, offset, localAsUtc) ?? high;
    }

    private static DateTimeOffset? Candidate(DateTimeOffset from, DateTimeOffset to, TimeSpan offset, DateTimeOffset localAsUtc)
    {
        var candidate = localAsUtc - offset;
        if (candidate < from)
        {
            candidate = from;
        }

        return candidate < to ? candidate : null;
    }

    /// <summary>The first whole second after <paramref name="before"/> at which the offset is <paramref name="newOffset"/>.</summary>
    private static DateTimeOffset FindChange(TimeZoneInfo zone, DateTimeOffset before, DateTimeOffset after, TimeSpan newOffset)
    {
        var low = before.ToUnixTimeSeconds();
        var high = after.ToUnixTimeSeconds();
        while (high - low > 1)
        {
            var middle = low + (high - low) / 2;
            if (zone.GetUtcOffset(DateTimeOffset.FromUnixTimeSeconds(middle)) == newOffset)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        return DateTimeOffset.FromUnixTimeSeconds(high);
    }
}
