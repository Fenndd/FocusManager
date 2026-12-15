using Xunit;

namespace FocusManager.Core.Tests.Triggers.Combination;

/// <summary>T089 combination vectors (<c>trigger-combination.json</c>) against <c>TriggerCombiner</c>.</summary>
public sealed class CombinationVectorTests
{
    public static IEnumerable<object[]> Cases() => CombinationVectorRunner.CaseIds();

    [Theory]
    [MemberData(nameof(Cases))]
    public Task VectorCase_Passes(string caseId) => CombinationVectorRunner.RunAsync(caseId);

    [Theory]
    [MemberData(nameof(Cases))]
    public Task VectorCase_GivesTheSameResultWhenEveryBatchIsReversed(string caseId) =>
        CombinationVectorRunner.RunAsync(caseId, ReportOrder.Reversed);

    [Theory]
    [MemberData(nameof(Cases))]
    public Task VectorCase_GivesTheSameResultWhenEveryBatchIsRotated(string caseId) =>
        CombinationVectorRunner.RunAsync(caseId, ReportOrder.Rotated);

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task VectorCase_GivesTheSameResultWhenEveryBatchIsShuffled(string caseId)
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            await CombinationVectorRunner.RunAsync(caseId, ReportOrder.Shuffled, seed);
        }
    }

    [Fact]
    public void VectorFile_CoversRequiredScenarios()
    {
        var ids = Cases().Select(x => (string)x[0]).ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "manual-then-schedule-overlap", "schedule-then-manual-overlap", "wifi-lost-keeps-timer-and-timer-expiry-keeps-wifi",
                "early-end-suppresses-the-same-window", "early-end-wifi-needs-genuine-reconnection",
                "early-end-covers-all-current-occurrences", "trigger-edit-mid-session-is-rejected",
                "batch-with-mixed-states-is-order-independent", "strict-keeps-the-session-while-unavailable",
                "profiles-with-active-triggers-stay-independent"
            },
            ids);
        Assert.Equal(ids.Count, Cases().Count());
    }
}
