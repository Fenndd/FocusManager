using System.Globalization;
using System.Text.Json.Nodes;
using FocusManager.Core.Statistics;
using Xunit;

namespace FocusManager.Core.Tests.Statistics;

/// <summary>
/// Runs <c>test-vectors/statistics-aggregation.json</c> (T104). A case is recorded through an
/// <see cref="IStatisticsRecorder"/> and its listed expectations are checked against an <see cref="IStatisticsReader"/>.
/// Expectations are subsets: each listed field must match, and arrays must match in count and order. The same runner
/// is linked into the SQLite tests, so the in-memory double and the store both run every case.
/// </summary>
internal static class StatisticsVectorRunner
{
    // Keys that identify an expectation entry rather than assert a value.
    private static readonly HashSet<string> IdentifierKeys = new(StringComparer.Ordinal) { "date", "anyDay", "asOf", "note" };

    public static string VectorPath => Path.Combine(AppContext.BaseDirectory, "test-vectors", "statistics-aggregation.json");

    public static IReadOnlyList<string> CaseIds() =>
        Root()["cases"]!.AsArray()
            .Select(node => node!["id"]!.GetValue<string>())
            .ToList();

    public static JsonObject LoadCase(string caseId) =>
        Root()["cases"]!.AsArray()
            .Select(node => node!.AsObject())
            .Single(node => node["id"]!.GetValue<string>() == caseId);

    public static async Task RecordAsync(JsonObject testCase, IStatisticsRecorder recorder, CancellationToken cancellationToken = default)
    {
        var input = testCase["input"]!.AsObject();
        var recordingZone = TimeZoneInfo.FindSystemTimeZoneById(testCase["zone"]!.GetValue<string>());

        foreach (var node in input["sessions"]!.AsArray())
        {
            var session = node!.AsObject();
            var started = Instant(session["startedAtUtc"]);
            var ended = Instant(session["endedAtUtc"]);
            await recorder.RecordSessionAsync(new SessionRecord(
                session["sessionId"]!.GetValue<string>(),
                session["profileId"]!.GetValue<string>(),
                started,
                ended,
                session["actualDurationSeconds"]!.GetValue<int>(),
                session["plannedDurationSeconds"] is { } planned ? planned.GetValue<int>() : null,
                OutcomeFrom(session["outcome"]!.GetValue<string>()),
                RecordingZone.At(recordingZone, started)), cancellationToken);
        }

        foreach (var node in input["usage"]!.AsArray())
        {
            var usage = node!.AsObject();
            await recorder.AddUsageAsync(new UsageRecord(
                Date(usage["date"]),
                UsageCategoryFrom(usage["category"]!.GetValue<string>()),
                usage["target"]!.GetValue<string>(),
                usage["durationSeconds"]!.GetValue<int>(),
                RecordingZone.OnDate(recordingZone, Date(usage["date"]))), cancellationToken);
        }

        // A repeated event identifier is a retried delivery and must not add an attempt (G5).
        foreach (var node in input["attempts"]!.AsArray())
        {
            var attempt = node!.AsObject();
            await recorder.RecordBlockedAttemptAsync(new BlockedAttemptRecord(
                attempt["eventId"]!.GetValue<string>(),
                AttemptCategoryFrom(attempt["category"]!.GetValue<string>()),
                attempt["target"]!.GetValue<string>(),
                Instant(attempt["attemptedAtUtc"]),
                RecordingZone.At(recordingZone, Instant(attempt["attemptedAtUtc"]))), cancellationToken);
        }
    }

    /// <summary>Checks every expectation of the case against the reader's results.</summary>
    public static async Task VerifyAsync(JsonObject testCase, IStatisticsReader reader, CancellationToken cancellationToken = default)
    {
        var caseId = testCase["id"]!.GetValue<string>();
        var zone = TimeZoneInfo.FindSystemTimeZoneById((testCase["readZone"] ?? testCase["zone"])!.GetValue<string>());
        var restDays = (testCase["restDays"] as JsonArray)?.Select(Date).ToHashSet() ?? new HashSet<DateOnly>();
        var expect = testCase["expect"]!.AsObject();

        if (expect["days"] is JsonArray days)
        {
            foreach (var node in days)
            {
                var expected = node!.AsObject();
                var date = Date(expected["date"]);
                var actual = DayJson(await reader.GetDayAsync(date, zone, cancellationToken));
                AssertSubset($"{caseId} day {date:yyyy-MM-dd}", expected, actual);
            }
        }

        if (expect["dayComparisons"] is JsonArray dayComparisons)
        {
            foreach (var node in dayComparisons)
            {
                var expected = node!.AsObject();
                var date = Date(expected["date"]);
                var comparison = await reader.GetDayComparisonAsync(date, zone, cancellationToken);
                AssertSubset($"{caseId} dayComparison {date:yyyy-MM-dd}", expected, ComparisonJson(comparison));
            }
        }

        if (expect["weekComparisons"] is JsonArray weekComparisons)
        {
            foreach (var node in weekComparisons)
            {
                var expected = node!.AsObject();
                var anyDay = Date(expected["anyDay"]);
                var comparison = await reader.GetWeekComparisonAsync(anyDay, zone, cancellationToken);
                AssertSubset($"{caseId} weekComparison {anyDay:yyyy-MM-dd}", expected, ComparisonJson(comparison));
            }
        }

        if (expect["progress"] is JsonArray progressEntries)
        {
            foreach (var node in progressEntries)
            {
                var expected = node!.AsObject();
                var asOf = Date(expected["asOf"]);
                var progress = await reader.GetProgressAsync(asOf, zone, restDays, cancellationToken);
                AssertSubset($"{caseId} progress {asOf:yyyy-MM-dd}", expected, ProgressJson(progress));
            }
        }
    }

    public static DateOnly Date(JsonNode? node) => DateOnly.ParseExact(node!.GetValue<string>(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static JsonObject Root() => JsonNode.Parse(File.ReadAllText(VectorPath))!.AsObject();

    private static DateTimeOffset Instant(JsonNode? node) =>
        DateTimeOffset.Parse(node!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private static SessionOutcome OutcomeFrom(string text) => text switch
    {
        "completed" => SessionOutcome.Completed,
        "endedEarly" => SessionOutcome.EndedEarly,
        "emergencyExit" => SessionOutcome.EmergencyExit,
        "interrupted" => SessionOutcome.Interrupted,
        _ => throw new InvalidDataException($"Unknown outcome {text}.")
    };

    private static UsageCategory UsageCategoryFrom(string text) => text switch
    {
        "app" => UsageCategory.App,
        "website" => UsageCategory.Website,
        _ => throw new InvalidDataException($"Unknown usage category {text}.")
    };

    private static BlockedAttemptCategory AttemptCategoryFrom(string text) => text switch
    {
        "app" => BlockedAttemptCategory.App,
        "website" => BlockedAttemptCategory.Website,
        "folder" => BlockedAttemptCategory.Folder,
        "content" => BlockedAttemptCategory.Content,
        _ => throw new InvalidDataException($"Unknown attempt category {text}.")
    };

    private static string UsageText(UsageCategory category) => category switch
    {
        UsageCategory.App => "app",
        UsageCategory.Website => "website",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    private static string AttemptText(BlockedAttemptCategory category) => category switch
    {
        BlockedAttemptCategory.App => "app",
        BlockedAttemptCategory.Website => "website",
        BlockedAttemptCategory.Folder => "folder",
        BlockedAttemptCategory.Content => "content",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    private static JsonObject DayJson(DayStatistics day) => new()
    {
        ["focusedSeconds"] = day.FocusedSeconds,
        ["completedSessionCount"] = day.CompletedSessionCount,
        ["endedEarlySessionCount"] = day.EndedEarlySessionCount,
        ["emergencyExitSessionCount"] = day.EmergencyExitSessionCount,
        ["interruptedSessionCount"] = day.InterruptedSessionCount,
        ["qualifyingDay"] = day.QualifyingDay,
        ["usage"] = new JsonArray(day.Usage.Select(total => (JsonNode)new JsonObject
        {
            ["category"] = UsageText(total.Category),
            ["target"] = total.Target,
            ["durationSeconds"] = total.DurationSeconds
        }).ToArray()),
        ["blockedAttempts"] = new JsonArray(day.BlockedAttempts.Select(total => (JsonNode)new JsonObject
        {
            ["category"] = AttemptText(total.Category),
            ["target"] = total.Target,
            ["count"] = total.Count
        }).ToArray())
    };

    private static JsonObject PeriodJson(PeriodSummary period) => new()
    {
        ["focusedSeconds"] = period.FocusedSeconds,
        ["completedSessionCount"] = period.CompletedSessionCount,
        ["endedEarlySessionCount"] = period.EndedEarlySessionCount,
        ["qualifyingDayCount"] = period.QualifyingDayCount,
        ["usageSeconds"] = period.UsageSeconds,
        ["blockedAttemptCount"] = period.BlockedAttemptCount
    };

    private static JsonObject ComparisonJson(PeriodComparison comparison) => new()
    {
        ["current"] = PeriodJson(comparison.Current),
        ["previous"] = PeriodJson(comparison.Previous)
    };

    private static JsonObject ProgressJson(ProgressSummary progress) => new()
    {
        ["totalFocusedSeconds"] = progress.TotalFocusedSeconds,
        ["completedSessionCount"] = progress.CompletedSessionCount,
        ["endedEarlySessionCount"] = progress.EndedEarlySessionCount,
        ["currentStreakDays"] = progress.CurrentStreakDays,
        ["bestStreakDays"] = progress.BestStreakDays
    };

    private static void AssertSubset(string where, JsonNode expected, JsonNode? actual)
    {
        switch (expected)
        {
            case JsonObject expectedObject:
                Assert.True(actual is JsonObject, $"{where}: expected an object");
                var actualObject = (JsonObject)actual!;
                foreach (var (key, value) in expectedObject)
                {
                    if (IdentifierKeys.Contains(key))
                    {
                        continue;
                    }

                    Assert.True(actualObject.ContainsKey(key), $"{where}.{key}: no such field");
                    AssertSubset($"{where}.{key}", value!, actualObject[key]);
                }

                break;

            case JsonArray expectedArray:
                Assert.True(actual is JsonArray, $"{where}: expected an array");
                var actualArray = (JsonArray)actual!;
                Assert.True(
                    expectedArray.Count == actualArray.Count,
                    $"{where}: expected {expectedArray.Count} entries, got {actualArray.Count}: {actualArray.ToJsonString()}");
                for (var index = 0; index < expectedArray.Count; index++)
                {
                    AssertSubset($"{where}[{index}]", expectedArray[index]!, actualArray[index]);
                }

                break;

            default:
                var expectedText = expected.ToJsonString();
                var actualText = actual?.ToJsonString() ?? "null";
                Assert.True(expectedText == actualText, $"{where}: expected {expectedText}, got {actualText}");
                break;
        }
    }
}
