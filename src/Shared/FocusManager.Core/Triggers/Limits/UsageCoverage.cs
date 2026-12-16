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
/// only for the part that was not charged before. The spans are kept ordered by the recency of their boot (the most
/// recently extended boot last), which needs no wall clock. Only intervals whose two readings come from the same boot and whose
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

        // Stored boot order first; the boots of this delivery move to the end, in the order they were delivered.
        var bootOrder = coverage.Select(s => s.BootId).Distinct(StringComparer.Ordinal).ToList();
        foreach (var delivered in intervalsByBoot.Keys)
        {
            bootOrder.Remove(delivered);
            bootOrder.Add(delivered);
        }

        foreach (var boot in bootOrder)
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

    /// <summary>
    /// Bounds the stored coverage without reading the wall clock, so editing the clock can neither drop nor keep spans. Only
    /// the monotonic age within the current boot and the order of boots are used. A span of the current boot is dropped
    /// when it ended more than <see cref="MaximumSpanAge"/> before the current monotonic reading; only the
    /// <see cref="RetainedBoots"/> most recently extended boots (and the current boot) keep their spans. An interval that
    /// is delivered after its span was dropped is charged in full, which can only count more, never less.
    /// </summary>
    public static IReadOnlyList<LimitCoverageSegment> Prune(
        IReadOnlyList<LimitCoverageSegment> coverage,
        string? currentBootId,
        TimeSpan currentMonotonic)
    {
        var keptBoots = coverage.Select(s => s.BootId).Distinct(StringComparer.Ordinal).Reverse().Take(RetainedBoots).ToHashSet(StringComparer.Ordinal);
        return coverage
            .Where(s => keptBoots.Contains(s.BootId) || string.Equals(s.BootId, currentBootId, StringComparison.Ordinal))
            .Where(s => !string.Equals(s.BootId, currentBootId, StringComparison.Ordinal) || s.End.Monotonic >= currentMonotonic - MaximumSpanAge)
            .ToList();
    }

    /// <summary>How long (monotonic time of the current boot) a charged span is kept.</summary>
    public static readonly TimeSpan MaximumSpanAge = TimeSpan.FromDays(2);

    /// <summary>How many boots (the most recently extended ones) keep their charged spans.</summary>
    public const int RetainedBoots = 4;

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
