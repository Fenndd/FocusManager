using System.Globalization;
using System.Text.Json;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Schedule;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Schedule;

/// <summary>A device zone that tests can change.</summary>
internal sealed class MutableTimeZoneProvider : ITimeZoneProvider
{
    public MutableTimeZoneProvider(TimeZoneInfo zone) => Current = zone;

    public TimeZoneInfo Current { get; set; }
}

/// <summary>Runs <c>test-vectors/trigger-schedule.json</c> (T089) against the schedule evaluator and source.</summary>
internal static class ScheduleVectorRunner
{
    public static string VectorPath => Path.Combine(AppContext.BaseDirectory, "test-vectors", "trigger-schedule.json");

    public static IEnumerable<object[]> CaseIds()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath));
        return document.RootElement.GetProperty("cases").EnumerateArray()
            .Select(c => new object[] { c.GetProperty("id").GetString()! })
            .ToList();
    }

    public static void Run(string caseId)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath));
        var testCase = document.RootElement.GetProperty("cases").EnumerateArray()
            .Single(c => c.GetProperty("id").GetString() == caseId);

        var zone = TimeZoneInfo.FindSystemTimeZoneById(testCase.GetProperty("zone").GetString()!);
        var windows = testCase.GetProperty("windows").EnumerateArray().Select(ParseWindow).ToList();

        FakeProtectedClock? clock = null;
        var zones = new MutableTimeZoneProvider(zone);
        if (testCase.TryGetProperty("clock", out var clockSpec))
        {
            clock = new FakeProtectedClock(
                clockSpec.GetProperty("bootId").GetString(),
                TimeSpan.FromSeconds(clockSpec.GetProperty("monotonicSeconds").GetInt64()),
                Instant(clockSpec.GetProperty("wallClockUtc").GetString()!));
        }

        ScheduleActivationSource? source = null;
        var index = 0;
        foreach (var step in testCase.GetProperty("steps").EnumerateArray())
        {
            var op = step.GetProperty("op").GetString();
            var where = $"{caseId} step {index++} ({op})";
            switch (op)
            {
                case "query":
                    AssertQuery(where, step, ScheduleEvaluator.Evaluate(windows, Instant(step.GetProperty("atUtc").GetString()!), zones.Current));
                    break;
                case "advance":
                    Clock().Advance(TimeSpan.FromSeconds(step.GetProperty("seconds").GetInt64()));
                    break;
                case "setWallClock":
                    Clock().SetWallClock(TimeSpan.FromSeconds(step.GetProperty("deltaSeconds").GetInt64()));
                    break;
                case "setZone":
                    zones.Current = TimeZoneInfo.FindSystemTimeZoneById(step.GetProperty("zone").GetString()!);
                    break;
                case "restart":
                    source = null;
                    break;
                case "evaluate":
                    source ??= new ScheduleActivationSource("schedule", "p1", windows, Clock(), zones);
                    AssertEvaluation(where, step.GetProperty("expect"), source.Evaluate(), source);
                    break;
                default:
                    throw new InvalidOperationException($"{where}: unknown op.");
            }
        }

        FakeProtectedClock Clock() => clock ?? throw new InvalidOperationException($"{caseId}: the case has no clock.");
    }

    public static DateTimeOffset Instant(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUniversalTime();

    private static ScheduleWindow ParseWindow(JsonElement element)
    {
        var days = element.GetProperty("days").EnumerateArray().Select(d => d.GetString() switch
        {
            "mon" => DayOfWeek.Monday,
            "tue" => DayOfWeek.Tuesday,
            "wed" => DayOfWeek.Wednesday,
            "thu" => DayOfWeek.Thursday,
            "fri" => DayOfWeek.Friday,
            "sat" => DayOfWeek.Saturday,
            "sun" => DayOfWeek.Sunday,
            var other => throw new InvalidOperationException($"Unknown day {other}.")
        }).ToList();

        return new ScheduleWindow(
            element.GetProperty("id").GetString()!,
            !element.TryGetProperty("enabled", out var enabled) || enabled.GetBoolean(),
            days,
            TimeOnly.ParseExact(element.GetProperty("start").GetString()!, "HH:mm", CultureInfo.InvariantCulture),
            TimeOnly.ParseExact(element.GetProperty("end").GetString()!, "HH:mm", CultureInfo.InvariantCulture),
            element.TryGetProperty("allDay", out var allDay) && allDay.GetBoolean());
    }

    private static void AssertQuery(string where, JsonElement step, ScheduleSnapshot snapshot)
    {
        var expect = step.GetProperty("expect");
        Assert.True(expect.GetProperty("open").GetBoolean() == (snapshot.Current is not null), $"{where}: open is {snapshot.Current is not null}");

        if (snapshot.Current is { } current)
        {
            Text(where, expect, "key", current.Key);
            Instant(where, expect, "startUtc", current.StartUtc);
            Instant(where, expect, "endUtc", current.EndUtc);
            if (expect.TryGetProperty("continuous", out var continuous))
            {
                Assert.True(continuous.GetBoolean() == current.IsContinuous, $"{where}: continuous is {current.IsContinuous}");
            }

            if (expect.TryGetProperty("windowIds", out var ids))
            {
                var expected = ids.EnumerateArray().Select(x => x.GetString()!).ToList();
                Assert.True(expected.SequenceEqual(current.WindowIds), $"{where}: windows [{string.Join(", ", current.WindowIds)}]");
            }
        }

        Instant(where, expect, "nextStartUtc", snapshot.NextStartUtc);
        Instant(where, expect, "nextTransitionUtc", snapshot.NextTransitionUtc);
    }

    private static void AssertEvaluation(string where, JsonElement expect, ActivationReport report, ScheduleActivationSource source)
    {
        var state = Enum.Parse<ActivationState>(expect.GetProperty("state").GetString()!, ignoreCase: true);
        var reason = Enum.Parse<ActivationReasonCode>(expect.GetProperty("reason").GetString()!, ignoreCase: true);
        Assert.True(report.State == state, $"{where}: state {report.State}, expected {state}");
        Assert.True(report.Reason == reason, $"{where}: reason {report.Reason}, expected {reason}");
        Assert.Equal(TriggerKind.Schedule, report.Kind);

        if (expect.TryGetProperty("occurrence", out var occurrence))
        {
            Assert.True(occurrence.GetString() == report.OccurrenceId, $"{where}: occurrence {report.OccurrenceId}");
        }

        if (expect.TryGetProperty("remainingSeconds", out var remaining))
        {
            TimeSpan? expected = remaining.ValueKind == JsonValueKind.Null ? null : TimeSpan.FromSeconds(remaining.GetInt64());
            Assert.True(expected == report.ProtectedRemaining, $"{where}: remaining {report.ProtectedRemaining}, expected {expected}");
        }

        if (expect.TryGetProperty("elapsedUnverified", out var unverified))
        {
            Assert.True(unverified.GetBoolean() == (source.CurrentRun?.ElapsedUnverified ?? false), $"{where}: elapsedUnverified");
        }
    }

    private static void Text(string where, JsonElement expect, string name, string actual)
    {
        if (expect.TryGetProperty(name, out var value))
        {
            Assert.True(value.GetString() == actual, $"{where}: {name} {actual}, expected {value.GetString()}");
        }
    }

    private static void Instant(string where, JsonElement expect, string name, DateTimeOffset? actual)
    {
        if (!expect.TryGetProperty(name, out var value))
        {
            return;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            Assert.True(actual is null, $"{where}: {name} is {actual:O}, expected none");
        }
        else
        {
            Assert.True(actual == Instant(value.GetString()!), $"{where}: {name} is {actual:O}, expected {value.GetString()}");
        }
    }
}
