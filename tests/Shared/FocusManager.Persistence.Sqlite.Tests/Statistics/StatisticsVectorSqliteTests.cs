using FocusManager.Core.Tests.Statistics;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests.Statistics;

/// <summary>
/// Runs every T104 aggregation vector through <see cref="SqliteStatisticsStore"/>: records the case, closes the store
/// and reads the aggregates back from a reopened database (criterion 4).
/// </summary>
public sealed class StatisticsVectorSqliteTests
{
    public static IEnumerable<object[]> Cases() => StatisticsVectorRunner.CaseIds().Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task VectorCase_RecordedThroughSqlite_ReadsBackAfterReopen(string caseId)
    {
        using var database = new TempDatabase();
        var testCase = StatisticsVectorRunner.LoadCase(caseId);

        await using (var recorder = database.CreateStatisticsStore())
        {
            await StatisticsVectorRunner.RecordAsync(testCase, recorder);
        }

        await using var reader = database.CreateStatisticsStore();
        await StatisticsVectorRunner.VerifyAsync(testCase, reader);
    }
}
