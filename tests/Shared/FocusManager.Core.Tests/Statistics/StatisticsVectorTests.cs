using FocusManager.Core.Statistics;
using Xunit;

namespace FocusManager.Core.Tests.Statistics;

/// <summary>T104 aggregation vectors (<c>test-vectors/statistics-aggregation.json</c>) against the pure rules through an in-memory double.</summary>
public sealed class StatisticsVectorTests
{
    public static IEnumerable<object[]> Cases() => StatisticsVectorRunner.CaseIds().Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task VectorCase_Passes(string caseId)
    {
        var testCase = StatisticsVectorRunner.LoadCase(caseId);
        var store = new InMemoryStatisticsStore();

        await StatisticsVectorRunner.RecordAsync(testCase, store);
        await StatisticsVectorRunner.VerifyAsync(testCase, store);
    }

    [Fact]
    public void VectorFile_CoversRequiredScenarios()
    {
        var ids = StatisticsVectorRunner.CaseIds().ToHashSet(StringComparer.Ordinal);
        Assert.Superset(
            new HashSet<string>(StringComparer.Ordinal)
            {
                "day-device-date-and-usage", "session-outcomes-by-day", "overlapping-profiles-count-focus-once",
                "qualifying-threshold-899-and-900-seconds", "several-sessions-need-one-qualifying-session",
                "midnight-crossing-split-and-completion-day", "streak-consecutive-days", "streak-gap-breaks-and-best-survives",
                "streak-several-sessions-one-day-count-once", "rest-day-preserves-streak-without-credit",
                "rest-day-with-qualifying-session-adds-credit", "blocked-attempts-every-real-attempt-and-retried-delivery",
                "blocked-attempt-counted-on-local-device-date", "previous-day-comparison",
                "week-monday-bucketing-and-previous-week", "ninety-one-day-old-session-remains-visible",
                "dst-spring-forward-23-hour-day", "dst-fall-back-25-hour-day",
                "session-interval-anchored-at-start", "time-zone-new-york-day-boundary",
                "streak-open-day-grace-then-closed-gap"
            },
            ids);
    }

    [Fact]
    public void VectorFile_UsesConfirmedRules()
    {
        foreach (var id in StatisticsVectorRunner.CaseIds())
        {
            Assert.False(StatisticsVectorRunner.LoadCase(id).ContainsKey("provisional"));
        }
    }
}
