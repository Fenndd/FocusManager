using System.Text.Json;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Limits;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>Runs <c>test-vectors/trigger-launches.json</c> (T090) against <see cref="LaunchLimitEngine"/>.</summary>
internal static class LaunchLimitVectorRunner
{
    public static string VectorPath => Path.Combine(AppContext.BaseDirectory, "test-vectors", "trigger-launches.json");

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
            clockSpec.GetProperty("bootId").GetString(),
            TimeSpan.FromSeconds(clockSpec.GetProperty("monotonicSeconds").GetInt64()),
            LimitVectorParsing.Instant(clockSpec.GetProperty("wallClockUtc").GetString()!));
        var zones = new ZoneHolder(TimeZoneInfo.FindSystemTimeZoneById(testCase.GetProperty("zone").GetString()!));
        var port = new QueueLaunchPort();
        var store = new InMemoryLimitLedgerStore();
        var limits = testCase.GetProperty("limits").EnumerateArray().Select(ParseLimit).ToList();
        var engine = new LaunchLimitEngine(clock, zones, port, store);

        var index = 0;
        foreach (var step in testCase.GetProperty("steps").EnumerateArray())
        {
            var op = step.GetProperty("op").GetString();
            var where = $"{caseId} step {index++} ({op})";
            switch (op)
            {
                case "advance":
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
                    engine = new LaunchLimitEngine(clock, zones, port, store);
                    break;
                case "tick":
                    engine.TickAsync(limits).GetAwaiter().GetResult();
                    break;
                case "setLimit":
                    limits = limits.Select(l => l.LimitId == step.GetProperty("limit").GetString()
                        ? l with { MaxLaunchesPerDay = step.GetProperty("maxLaunchesPerDay").GetInt32() }
                        : l).ToList();
                    break;
                case "launch":
                    Launch(where, step, clock, zones, port, engine, limits);
                    break;
                case "corrupt":
                    Damage(step, store, limits, LimitRowStatus.Corrupt);
                    break;
                case "newerVersion":
                    Damage(step, store, limits, LimitRowStatus.UnsupportedVersion);
                    break;
                case "check":
                    AssertCheck(where, step, engine);
                    break;
                case "stored":
                    AssertStored(where, FindTarget(step, limits), step.GetProperty("expect"), store);
                    break;
                default:
                    throw new InvalidOperationException($"{where}: unknown op.");
            }
        }
    }

    private static LaunchLimit ParseLimit(JsonElement element) => new(
        element.GetProperty("id").GetString()!,
        element.GetProperty("profile").GetString()!,
        element.GetProperty("target").GetString()!,
        element.GetProperty("maxLaunchesPerDay").GetInt32());

    private static LaunchEventKind Kind(string text) => text switch
    {
        "deliberate" => LaunchEventKind.DeliberateOpen,
        "helper" => LaunchEventKind.HelperProcess,
        "technical" => LaunchEventKind.TechnicalRestart,
        _ => throw new InvalidOperationException($"Unknown launch kind '{text}'.")
    };

    private static LaunchOutcome Outcome(string text) => text switch
    {
        "ignored" => LaunchOutcome.Ignored,
        "counted" => LaunchOutcome.Counted,
        "denied" => LaunchOutcome.Denied,
        "unavailable" => LaunchOutcome.Unavailable,
        _ => throw new InvalidOperationException($"Unknown outcome '{text}'.")
    };

    private static void Launch(
        string where,
        JsonElement step,
        FakeProtectedClock clock,
        ZoneHolder zones,
        QueueLaunchPort port,
        LaunchLimitEngine engine,
        IReadOnlyList<LaunchLimit> limits)
    {
        var target = step.GetProperty("target").GetString()!;
        var reading = clock.Read();
        var launch = new LaunchEvent(target, Kind(step.GetProperty("kind").GetString()!), reading, Guid.NewGuid(),
            new TimeZoneDeviceCalendar(zones.Current).GetLocalDate(reading.WallClockUtc));
        port.Add(launch);

        var result = engine.TickAsync(limits).GetAwaiter().GetResult();
        var limitId = step.GetProperty("limit").GetString()!;
        var outcome = result.Results.Last(r => r.LimitId == limitId && r.Event == launch);
        var expected = Outcome(step.GetProperty("expect").GetString()!);
        Assert.True(outcome.Outcome == expected, $"{where}: outcome {outcome.Outcome}, expected {expected}");
    }

    private static LimitTarget FindTarget(JsonElement step, IReadOnlyList<LaunchLimit> limits) =>
        LimitTarget.App(limits.Single(limit => limit.LimitId == step.GetProperty("limit").GetString()).TargetId);

    private static void Damage(JsonElement step, InMemoryLimitLedgerStore store, IReadOnlyList<LaunchLimit> limits, LimitRowStatus status) =>
        store.DamageTargetLaunches(FindTarget(step, limits), LimitVectorParsing.Date(step.GetProperty("date").GetString()!), status);

    private static void AssertCheck(string where, JsonElement step, LaunchLimitEngine engine)
    {
        var limitId = step.GetProperty("limit").GetString()!;
        var expect = step.GetProperty("expect");
        var status = engine.GetCachedStatus(limitId);
        Assert.True(status is not null, $"{where}: no status after a tick");

        var state = Enum.Parse<LaunchLimitState>(expect.GetProperty("state").GetString()!, ignoreCase: true);
        Assert.True(status.State == state, $"{where}: state {status.State}, expected {state}");

        if (expect.TryGetProperty("launches", out var launches))
        {
            Assert.True(status.Launches == launches.GetInt32(), $"{where}: launches {status.Launches}");
        }

        if (expect.TryGetProperty("denied", out var denied))
        {
            Assert.True(status.DeniedAttempts == denied.GetInt32(), $"{where}: denied {status.DeniedAttempts}");
        }

        if (expect.TryGetProperty("deviceDate", out var date))
        {
            Assert.True(status.DeviceDate == LimitVectorParsing.Date(date.GetString()!), $"{where}: device date {status.DeviceDate}");
        }

        if (expect.TryGetProperty("activation", out var activation))
        {
            var report = new LaunchLimitActivationSource(engine, limitId, status.ProfileId).Evaluate();
            var expected = Enum.Parse<ActivationState>(activation.GetString()!, ignoreCase: true);
            Assert.True(report.State == expected, $"{where}: activation {report.State}, expected {expected}");
            Assert.Equal(TriggerKind.LaunchLimit, report.Kind);
        }
    }

    private static void AssertStored(string where, LimitTarget target, JsonElement expect, InMemoryLimitLedgerStore store)
    {
        var row = store.ReadTargetLaunches(target, LimitVectorParsing.Date(expect.GetProperty("date").GetString()!));
        Assert.True(row.Status == LimitVectorParsing.RowStatus(expect.GetProperty("status").GetString()!),
            $"{where}: stored row status {row.Status}");
        if (expect.TryGetProperty("value", out var value))
        {
            var actual = LimitVectorParsing.Counter(expect.GetProperty("counter").GetString()!) == LimitCounter.DeniedAttempts
                ? row.Counts.DeniedAttempts : row.Counts.Launches;
            Assert.Equal(value.GetInt64(), actual);
        }
    }
}
