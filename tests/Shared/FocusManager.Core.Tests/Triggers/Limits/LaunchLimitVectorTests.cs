using Xunit;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>T090 launch-limit vectors (<c>trigger-launches.json</c>) against the shared engine.</summary>
public sealed class LaunchLimitVectorTests
{
    public static IEnumerable<object[]> Cases() => LaunchLimitVectorRunner.CaseIds();

    [Theory]
    [MemberData(nameof(Cases))]
    public void VectorCase_Passes(string caseId) => LaunchLimitVectorRunner.Run(caseId);

    [Fact]
    public void VectorFile_CoversRequiredScenarios()
    {
        var ids = Cases().Select(x => (string)x[0]).ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "counts-up-to-limit-and-denies-next", "coalesces-rapid-repeats-within-ten-seconds",
                "helper-and-technical-restarts-ignored", "denied-attempts-recorded-separately",
                "rollover-resets-and-rollback-restores", "wall-clock-change-does-not-change-coalescing",
                "reboot-starts-a-new-group", "restart-keeps-counts", "edit-limit-keeps-counts",
                "corrupt-counter-unavailable-and-unchanged"
            },
            ids);
        Assert.Equal(ids.Count, Cases().Count());
    }
}
