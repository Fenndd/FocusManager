using Xunit;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>T090 time-budget vectors (<c>trigger-budgets.json</c>) against the shared engine.</summary>
public sealed class TimeBudgetVectorTests
{
    public static IEnumerable<object[]> Cases() => TimeBudgetVectorRunner.CaseIds();

    [Theory]
    [MemberData(nameof(Cases))]
    public void VectorCase_Passes(string caseId) => TimeBudgetVectorRunner.Run(caseId);

    [Fact]
    public void VectorFile_CoversRequiredScenarios()
    {
        var ids = Cases().Select(x => (string)x[0]).ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "accumulates-across-intervals", "overlapping-intervals-count-once", "exhaustion-at-exact-limit",
                "open-target-blocked-immediately", "rollover-at-device-midnight", "midnight-split-across-two-dates",
                "rollback-restores-prior-date", "wall-clock-forward-does-not-change-usage", "wall-clock-backward-does-not-change-usage",
                "time-zone-change-moves-device-date", "dst-spring-23-hour-day", "dst-fall-25-hour-day",
                "suspend-between-intervals-not-counted", "reboot-interval-not-measured", "group-pools-members-once",
                "unsupported-kind-reported", "edit-allowance-keeps-consumption", "removed-limit-preserves-target-history",
                "corrupt-row-unavailable-and-unchanged", "newer-row-unavailable-and-unchanged", "restart-keeps-counters"
            },
            ids);
    }
}
