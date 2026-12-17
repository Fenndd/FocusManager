using System.Text.Json;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Limits;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>Runs <c>test-vectors/trigger-budgets.json</c> (T090) against <see cref="TimeBudgetEngine"/>.</summary>
internal static class TimeBudgetVectorRunner
{
    private static readonly LimitTargetKind[] AllKinds = [LimitTargetKind.App, LimitTargetKind.Website, LimitTargetKind.Group];

    public static string VectorPath => Path.Combine(AppContext.BaseDirectory, "test-vectors", "trigger-budgets.json");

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

        var clockSpec = testCase.GetProperty("clock");
        var clock = new FakeProtectedClock(
            clockSpec.GetProperty("bootId").ValueKind == JsonValueKind.Null ? null : clockSpec.GetProperty("bootId").GetString(),
            TimeSpan.FromSeconds(clockSpec.GetProperty("monotonicSeconds").GetInt64()),
            LimitVectorParsing.Instant(clockSpec.GetProperty("wallClockUtc").GetString()!));
        var zones = new ZoneHolder(TimeZoneInfo.FindSystemTimeZoneById(testCase.GetProperty("zone").GetString()!));
        var port = new QueueUsagePort();
        var store = new InMemoryLimitLedgerStore();
        var supported = testCase.TryGetProperty("supportedKinds", out var kinds)
            ? kinds.EnumerateArray().Select(k => LimitVectorParsing.TargetKind(k.GetString()!)).ToList()
            : AllKinds.ToList();

        var limits = testCase.GetProperty("limits").EnumerateArray().Select(ParseLimit).ToList();
        var known = limits.ToDictionary(limit => limit.LimitId, StringComparer.Ordinal);
        var engine = new TimeBudgetEngine(clock, zones, port, store, supported);
        var marks = new Dictionary<string, ProtectedTimeReading>(StringComparer.Ordinal);

        var index = 0;
        foreach (var step in testCase.GetProperty("steps").EnumerateArray())
        {
            var op = step.GetProperty("op").GetString();
            var where = $"{caseId} step {index++} ({op})";
            switch (op)
            {
                case "mark":
                    marks[step.GetProperty("name").GetString()!] = clock.Read();
                    break;
                case "interval":
                    var start = marks[step.GetProperty("startMark").GetString()!];
                    var end = step.TryGetProperty("endMark", out var endMark) ? marks[endMark.GetString()!] : clock.Read();
                    var id = step.GetProperty("target").GetString()!;
                    var target = known.Values.SelectMany(limit => limit.Members).FirstOrDefault(member => member.Id == id)
                        ?? LimitTarget.App(id);
                    port.Add(new UsageInterval(target, start, end, zones.Current));
                    break;
                case "advance":
                case "suspend":
                    clock.Advance(TimeSpan.FromSeconds(step.GetProperty("seconds").GetInt64()));
                    break;
                case "setWallClock":
                    clock.SetWallClock(TimeSpan.FromSeconds(step.GetProperty("deltaSeconds").GetInt64()));
                    break;
                case "setZone":
                    zones.Current = TimeZoneInfo.FindSystemTimeZoneById(step.GetProperty("zone").GetString()!);
                    break;
                case "reboot":
                    clock.Reboot(
                        TimeSpan.FromSeconds(step.GetProperty("downtimeSeconds").GetInt64()),
                        TimeSpan.FromSeconds(step.GetProperty("monotonicAfterSeconds").GetInt64()));
                    break;
                case "restart":
                    engine = new TimeBudgetEngine(clock, zones, port, store, supported);
                    break;
                case "tick":
                    engine.TickAsync(limits).GetAwaiter().GetResult();
                    break;
                case "setLimit":
                    limits = limits.Select(l => l.LimitId == step.GetProperty("limit").GetString()
                        ? l with { Allowance = TimeSpan.FromSeconds(step.GetProperty("allowanceSeconds").GetInt64()) }
                        : l).ToList();
                    break;
                case "remove":
                    var removed = step.GetProperty("limit").GetString()!;
                    engine.RemoveLimitAsync(removed).GetAwaiter().GetResult();
                    limits = limits.Where(l => l.LimitId != removed).ToList();
                    break;
                case "corrupt":
                    Damage(step, known, store, LimitRowStatus.Corrupt);
                    break;
                case "newerVersion":
                    Damage(step, known, store, LimitRowStatus.UnsupportedVersion);
                    break;
                case "check":
                    AssertCheck(where, step, engine, store, known);
                    break;
                case "stored":
                    AssertStored(where, known[step.GetProperty("limit").GetString()!], step.GetProperty("expect"), store);
                    break;
                default:
                    throw new InvalidOperationException($"{where}: unknown op.");
            }
        }
    }

    private static TimeBudgetLimit ParseLimit(JsonElement element) => new(
        element.GetProperty("id").GetString()!,
        element.GetProperty("profile").GetString()!,
        LimitVectorParsing.TargetKind(element.GetProperty("kind").GetString()!),
        element.GetProperty("targets").EnumerateArray().Select(t => t.GetString()!).ToList(),
        TimeSpan.FromSeconds(element.GetProperty("allowanceSeconds").GetInt64()));

    private static void Damage(JsonElement step, Dictionary<string, TimeBudgetLimit> known, InMemoryLimitLedgerStore store, LimitRowStatus status) =>
        store.DamageTargetUsage(known[step.GetProperty("limit").GetString()!].Members.Single(),
            LimitVectorParsing.Date(step.GetProperty("date").GetString()!), status);

    private static void AssertCheck(string where, JsonElement step, TimeBudgetEngine engine, InMemoryLimitLedgerStore store,
        Dictionary<string, TimeBudgetLimit> known)
    {
        var limitId = step.GetProperty("limit").GetString()!;
        var expect = step.GetProperty("expect");
        var status = engine.GetCachedStatus(limitId);
        Assert.True(status is not null, $"{where}: no status after a tick");

        var state = Enum.Parse<TimeBudgetState>(expect.GetProperty("state").GetString()!, ignoreCase: true);
        Assert.True(status.State == state, $"{where}: state {status.State}, expected {state}");

        if (expect.TryGetProperty("consumedSeconds", out var consumed))
        {
            Assert.True(status.Consumed == TimeSpan.FromSeconds(consumed.GetInt64()), $"{where}: consumed {status.Consumed}");
        }

        if (expect.TryGetProperty("remainingSeconds", out var remaining))
        {
            Assert.True(status.Remaining == TimeSpan.FromSeconds(remaining.GetInt64()), $"{where}: remaining {status.Remaining}");
        }

        if (expect.TryGetProperty("deviceDate", out var date))
        {
            Assert.True(status.DeviceDate == LimitVectorParsing.Date(date.GetString()!), $"{where}: device date {status.DeviceDate}");
        }

        if (expect.TryGetProperty("activation", out var activation))
        {
            var report = new TimeBudgetActivationSource(engine, limitId, status.ProfileId).Evaluate();
            var expected = Enum.Parse<ActivationState>(activation.GetString()!, ignoreCase: true);
            Assert.True(report.State == expected, $"{where}: activation {report.State}, expected {expected}");
            Assert.Equal(TriggerKind.TimeLimit, report.Kind);
        }

        if (expect.TryGetProperty("stored", out var stored))
        {
            AssertStored(where, known[limitId], stored, store);
        }
    }

    private static void AssertStored(string where, TimeBudgetLimit limit, JsonElement expect, InMemoryLimitLedgerStore store)
    {
        var row = store.ReadTargetUsage(limit.Members.Single(), LimitVectorParsing.Date(expect.GetProperty("date").GetString()!));
        Assert.True(row.Status == LimitVectorParsing.RowStatus(expect.GetProperty("status").GetString()!),
            $"{where}: stored row status {row.Status}");
        if (expect.TryGetProperty("seconds", out var seconds))
        {
            Assert.Equal(TimeSpan.FromSeconds(seconds.GetInt64()).Ticks, row.Spans.Sum(span => span.EndTicks - span.StartTicks));
        }
    }
}
