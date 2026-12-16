using FocusManager.Core.Time;

namespace FocusManager.Core.Triggers.Limits;

/// <summary>A part of a usage interval that no earlier interval of the limit has charged.</summary>
internal sealed record UncoveredPart(LimitCoveragePoint Start, LimitCoveragePoint End)
{
    /// <summary>The protected (monotonic) duration of the part.</summary>
    public TimeSpan Measured => End.Monotonic - Start.Monotonic;
}

/// <summary>The result of adding usage intervals to the coverage of a limit.</summary>
internal sealed record UsageCoverageResult(IReadOnlyList<UncoveredPart> NewParts, IReadOnlyList<LimitCoverageSegment> Coverage);

/// <summary>
/// Counts overlapping usage once (TRG-003): the usage of a limit is the union of its intervals. Charged spans are kept as
/// coverage, so an interval that overlaps an earlier tick's interval, a restart's or another member of a group is charged
/// only for the part that was not charged before. Only intervals whose two readings come from the same boot and whose
/// monotonic readings do not decrease are measurable; others count nothing.
/// </summary>
internal static class UsageCoverage
{
    public static UsageCoverageResult Add(IEnumerable<UsageInterval> intervals, IReadOnlyList<LimitCoverageSegment> coverage)
    {
        var newParts = new List<UncoveredPart>();
        var result = new List<LimitCoverageSegment>();

        var intervalsByBoot = intervals
            .Where(i => i.Start.HasBootId && i.End.HasBootId
                && string.Equals(i.Start.BootId, i.End.BootId, StringComparison.Ordinal)
                && i.End.Monotonic > i.Start.Monotonic)
            .GroupBy(i => i.Start.BootId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var coverageByBoot = coverage
            .GroupBy(s => s.BootId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.Start.Monotonic).ToList(), StringComparer.Ordinal);

        foreach (var boot in coverageByBoot.Keys.Union(intervalsByBoot.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            var existing = coverageByBoot.GetValueOrDefault(boot) ?? [];
            if (!intervalsByBoot.TryGetValue(boot, out var bootIntervals))
            {
                result.AddRange(existing);
                continue;
            }

            // Overlapping intervals of this delivery are united first; then only the parts outside the stored coverage are new.
            var united = Unite(bootIntervals.Select(i => (Start: ToPoint(i.Start), End: ToPoint(i.End))));
            foreach (var (start, end) in united)
            {
                var cursor = start;
                foreach (var covered in existing)
                {
                    if (covered.End.Monotonic <= cursor.Monotonic)
                    {
                        continue;
                    }

                    if (covered.Start.Monotonic >= end.Monotonic)
                    {
                        break;
                    }

                    if (covered.Start.Monotonic > cursor.Monotonic)
                    {
                        newParts.Add(new UncoveredPart(cursor, covered.Start));
                    }

                    cursor = covered.End;
                }

                if (cursor.Monotonic < end.Monotonic)
                {
                    newParts.Add(new UncoveredPart(cursor, end));
                }
            }

            var all = existing.Select(s => (s.Start, s.End)).Concat(united);
            result.AddRange(Unite(all).Select(u => new LimitCoverageSegment(boot, u.Start, u.End)));
        }

        return new UsageCoverageResult(newParts, result);
    }

    private static LimitCoveragePoint ToPoint(ProtectedTimeReading reading) => new(reading.Monotonic, reading.WallClockUtc);

    /// <summary>Unites spans that overlap or touch.</summary>
    private static List<(LimitCoveragePoint Start, LimitCoveragePoint End)> Unite(IEnumerable<(LimitCoveragePoint Start, LimitCoveragePoint End)> spans)
    {
        var united = new List<(LimitCoveragePoint Start, LimitCoveragePoint End)>();
        foreach (var span in spans.OrderBy(s => s.Start.Monotonic).ThenBy(s => s.End.Monotonic))
        {
            if (united.Count > 0 && span.Start.Monotonic <= united[^1].End.Monotonic)
            {
                if (span.End.Monotonic > united[^1].End.Monotonic)
                {
                    united[^1] = (united[^1].Start, span.End);
                }
            }
            else
            {
                united.Add(span);
            }
        }

        return united;
    }
}
