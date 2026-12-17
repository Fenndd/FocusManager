using Xunit;

namespace FocusManager.Core.Tests.Triggers.Network;

/// <summary>T089 Wi-Fi vectors (<c>trigger-network.json</c>) against <c>WifiMatcher</c>.</summary>
public sealed class NetworkVectorTests
{
    public static IEnumerable<object[]> Cases() => NetworkVectorRunner.CaseIds();

    [Theory]
    [MemberData(nameof(Cases))]
    public void VectorCase_Passes(string caseId) => NetworkVectorRunner.Run(caseId);

    [Fact]
    public void VectorFile_CoversRequiredScenarios()
    {
        var ids = Cases().Select(x => (string)x[0]).ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "exact-match", "comparison-is-exact-and-ordinal", "unicode-forms-are-not-normalized",
                "brief-disconnect-within-grace-keeps-the-connection", "disconnect-beyond-grace-confirms-departure",
                "roaming-between-access-points-is-continuous", "access-point-binding",
                "unavailable-input-is-reported-as-unavailable", "unavailable-does-not-start-or-pause-grace"
            },
            ids);
        Assert.Equal(ids.Count, Cases().Count());
    }
}
