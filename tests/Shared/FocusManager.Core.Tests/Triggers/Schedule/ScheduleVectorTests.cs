using Xunit;

namespace FocusManager.Core.Tests.Triggers.Schedule;

/// <summary>T089 schedule vectors (<c>trigger-schedule.json</c>) against the shared evaluator and source.</summary>
public sealed class ScheduleVectorTests
{
    public static IEnumerable<object[]> Cases() => ScheduleVectorRunner.CaseIds();

    [Theory]
    [MemberData(nameof(Cases))]
    public void VectorCase_Passes(string caseId) => ScheduleVectorRunner.Run(caseId);

    [Fact]
    public void VectorFile_CoversRequiredScenarios()
    {
        var ids = Cases().Select(x => (string)x[0]).ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "weekday-0900-1300", "overnight-window-owned-by-start-day", "all-day-option",
                "equal-endpoints-without-all-day-are-empty", "overlapping-windows-united", "touching-windows-united",
                "spring-forward-start-in-gap", "spring-forward-window-inside-gap-never-starts", "spring-forward-end-in-gap",
                "spring-forward-start-in-gap-new-york", "fall-back-repeated-hour-does-not-reopen-ended-window",
                "fall-back-window-spanning-repeated-hour-is-one-occurrence", "fall-back-repeated-hour-new-york",
                "device-zone-change-before-start", "device-zone-change-after-start-keeps-remaining",
                "missed-start-runs-only-the-open-remainder", "missed-window-that-already-ended-is-skipped",
                "started-session-keeps-remaining-when-wall-clock-moves", "overlapping-windows-run-as-one-session"
            },
            ids);
        Assert.Equal(ids.Count, Cases().Count());
    }
}
