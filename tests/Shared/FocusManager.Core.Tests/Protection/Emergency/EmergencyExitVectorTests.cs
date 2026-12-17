using System.Globalization;
using System.Text.Json;
using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Tests.Profiles;
using FocusManager.Core.Tests.Protection.Levels;
using FocusManager.Core.Tests.Time;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Emergency;

/// <summary>T097: strict-level emergency exit vectors from <c>test-vectors/emergency-exit.json</c>.</summary>
public sealed class EmergencyExitVectorTests
{
    public const string Suite = "emergency-exit";

    private static readonly Lazy<JsonElement> RootElement =
        new(() => VectorFile.Load(VectorFile.DefaultPath("emergency-exit.json"), Suite));

    private static EmergencyExitConfig ReadSettings(JsonElement vector)
    {
        var settings = vector.GetProperty("emergencyExit");
        return new EmergencyExitConfig(
            settings.GetProperty("enabled").GetBoolean(),
            settings.GetProperty("maxUsesPerPeriod").GetInt32(),
            ProtectionVectors.Enum<EmergencyExitPeriod>(settings, "period"),
            settings.GetProperty("delayMinutes").GetInt32());
    }

    public static TheoryData<string> ConfigValidationIds() => Ids("configValidation");

    public static TheoryData<string> CaseIds() => Ids("cases");

    [Theory]
    [MemberData(nameof(ConfigValidationIds))]
    public void ConfigValidation_MatchesVector(string id)
    {
        var vector = Case("configValidation", id);
        var config = ProtectionVectors.ReadConfig(vector.GetProperty("protection"));
        var expected = vector.GetProperty("expectedIssues")
            .EnumerateArray()
            .Select(x => ProtectionVectors.Enum<EmergencyExitConfigIssue>(x.GetString()!))
            .ToList();

        Assert.Equal(expected, EmergencyExitConfigValidator.Validate(config, ReadSettings(vector)));
    }

    [Theory]
    [MemberData(nameof(CaseIds))]
    public void Scenario_MatchesVector(string id)
    {
        var vector = Case("cases", id);
        var clockSpec = vector.GetProperty("clock");
        var clock = new FakeProtectedClock(
            clockSpec.GetProperty("bootId").GetString(),
            Seconds(clockSpec, "monotonicSeconds"),
            DateTimeOffset.Parse(clockSpec.GetProperty("wallClockUtc").GetString()!, CultureInfo.InvariantCulture));
        if (clockSpec.TryGetProperty("localOffsetMinutes", out var offsetMinutes))
        {
            clock.ShiftDaylightSaving(TimeSpan.FromMinutes(offsetMinutes.GetDouble()));
        }

        var calendar = new FakeClockDeviceCalendar(clock);
        TimeSpan? freshness = vector.TryGetProperty("freshnessSeconds", out var f)
            ? TimeSpan.FromSeconds(f.GetDouble())
            : null;

        var initialUses = new Dictionary<DateOnly, int>();
        if (vector.TryGetProperty("initialLedger", out var ledgerJson))
        {
            foreach (var entry in ledgerJson.EnumerateObject())
            {
                initialUses[DateOnly.ParseExact(entry.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture)] =
                    entry.Value.GetInt32();
            }
        }

        var ledger = EmergencyExitAllowanceLedger.Restore(new EmergencyExitLedgerSnapshot(initialUses), ReadSettings(vector));

        var configs = new Dictionary<string, ProtectionConfig>(StringComparer.Ordinal);
        var machines = new Dictionary<string, EmergencyExitStateMachine>(StringComparer.Ordinal);
        foreach (var sessionProp in vector.GetProperty("sessions").EnumerateObject())
        {
            var config = ProtectionVectors.ReadConfig(sessionProp.Value.GetProperty("protection"));
            configs[sessionProp.Name] = config;
            machines[sessionProp.Name] = new EmergencyExitStateMachine(
                sessionProp.Name, config, clock, calendar, ledger, freshness);
        }

        var stepIndex = 0;
        foreach (var step in vector.GetProperty("steps").EnumerateArray())
        {
            var op = step.GetProperty("op").GetString()!;
            var where = $"{id} step {stepIndex++} ({op})";
            switch (op)
            {
                case "confirm":
                    machines[step.GetProperty("session").GetString()!].Confirm();
                    break;
                case "request":
                    machines[step.GetProperty("session").GetString()!].Request();
                    break;
                case "report":
                    machines[step.GetProperty("session").GetString()!]
                        .ReportScreen(ProtectionVectors.Enum<WaitScreenState>(step, "state"));
                    break;
                case "burst":
                {
                    var machine = machines[step.GetProperty("session").GetString()!];
                    var state = ProtectionVectors.Enum<WaitScreenState>(step, "state");
                    var count = step.GetProperty("count").GetInt32();
                    for (var i = 0; i < count; i++)
                    {
                        machine.ReportScreen(state);
                    }

                    break;
                }

                case "heartbeats":
                {
                    var machine = machines[step.GetProperty("session").GetString()!];
                    var state = ProtectionVectors.Enum<WaitScreenState>(step, "state");
                    var interval = Seconds(step, "intervalSeconds");
                    var total = Seconds(step, "seconds");
                    machine.ReportScreen(state);
                    for (var elapsed = TimeSpan.Zero; elapsed < total; elapsed += interval)
                    {
                        clock.Advance(interval);
                        machine.ReportScreen(state);
                    }

                    break;
                }

                case "advance":
                    clock.Advance(Seconds(step, "seconds"));
                    break;
                case "suspend":
                    clock.Suspend(Seconds(step, "seconds"));
                    break;
                case "setWallClock":
                    clock.SetWallClock(Seconds(step, "deltaSeconds"));
                    break;
                case "shiftLocalOffset":
                    clock.ShiftDaylightSaving(TimeSpan.FromMinutes(step.GetProperty("deltaMinutes").GetDouble()));
                    break;
                case "monotonicJump":
                    clock.JumpMonotonic(Seconds(step, "deltaSeconds"));
                    break;
                case "restart":
                {
                    var sessionId = step.GetProperty("session").GetString()!;
                    var savedWait = machines[sessionId].SaveWaitProgress();
                    var savedLedger = ledger.Snapshot();

                    clock.Advance(Seconds(step, "downSeconds"));
                    if (step.TryGetProperty("reboot", out var reboot) && reboot.GetBoolean())
                    {
                        clock.Reboot(TimeSpan.Zero, Seconds(step, "monotonicAfterSeconds"));
                    }

                    ledger = EmergencyExitAllowanceLedger.Restore(savedLedger, ReadSettings(vector));
                    var restoredWait = step.GetProperty("savedState").GetString() switch
                    {
                        "kept" => savedWait,
                        "missing" => null,
                        "corrupt" => new VisibleWaitSnapshot(TimeSpan.FromSeconds(-1)),
                        var other => throw new InvalidDataException($"Unknown savedState '{other}' in {where}.")
                    };

                    var recreated = new EmergencyExitStateMachine(
                        sessionId, configs[sessionId], clock, calendar, ledger, freshness);
                    recreated.Request(restoredWait);
                    machines[sessionId] = recreated;
                    break;
                }

                case "cancel":
                    machines[step.GetProperty("session").GetString()!].Cancel();
                    break;
                case "check":
                {
                    var sessionId = step.GetProperty("session").GetString()!;
                    AssertStatus(machines[sessionId].GetStatus(), step, where);
                    break;
                }

                case "checkLedger":
                {
                    var expectedUses = new Dictionary<DateOnly, int>();
                    foreach (var entry in step.GetProperty("expectedUsesByDate").EnumerateObject())
                    {
                        expectedUses[DateOnly.ParseExact(entry.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture)] =
                            entry.Value.GetInt32();
                    }

                    Assert.Equal(expectedUses, ledger.Snapshot().UsesByDate);
                    break;
                }

                default:
                    throw new InvalidDataException($"Unknown step op '{op}' in {where}.");
            }
        }
    }

    [Fact]
    public void EveryVectorCase_CitesItsRequirements()
    {
        foreach (var group in new[] { "configValidation", "cases" })
        {
            foreach (var vector in Group(group))
            {
                var id = vector.GetProperty("id").GetString();
                Assert.True(
                    vector.TryGetProperty("requirements", out var requirements)
                    && requirements.GetArrayLength() > 0
                    && requirements.EnumerateArray().All(x => !string.IsNullOrWhiteSpace(x.GetString())),
                    $"{group}/{id} has no requirements citation.");
            }
        }
    }

    [Fact]
    public void VectorSuite_CoversRequiredScenarios()
    {
        var ids = Group("cases").Select(x => x.GetProperty("id").GetString()!).ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "defaults-grant-one-per-day-after-five-visible-minutes-then-second-denied",
                "disabled-emergency-exit-denies-every-request",
                "non-strict-sessions-are-denied",
                "hidden-locked-display-off-stale-burst-and-wall-clock-do-not-bypass-wait",
                "sleep-shutdown-and-restart-keep-saved-wait-without-crediting-downtime",
                "cancel-discards-wait-and-never-charges-allowance",
                "daily-midnight-rollover-and-clock-rollback-c9",
                "weekly-monday-reset-and-rollback-c9",
                "shared-allowance-across-profiles-and-session-scoped-grant-flags",
                "wall-clock-rollback-to-exhausted-date-during-wait-denies-at-completion",
                "local-offset-dst-shift-crosses-midnight-without-affecting-wait"
            },
            ids);
    }

    private static void AssertStatus(EmergencyExitStatus status, JsonElement step, string where)
    {
        Assert.True(
            ProtectionVectors.Enum<EmergencyExitState>(step, "expectedState") == status.State,
            $"{where}: expected state {step.GetProperty("expectedState").GetString()} but got {status.State} (denial={status.DenialReason}).");

        if (step.TryGetProperty("expectedDenialReason", out var reason))
        {
            Assert.Equal(ProtectionVectors.Enum<EmergencyExitDenialReason>(reason.GetString()!), status.DenialReason);
        }

        if (step.TryGetProperty("creditedSeconds", out var credited))
        {
            Assert.Equal(TimeSpan.FromSeconds(credited.GetDouble()), status.Wait.Credited);
        }

        if (step.TryGetProperty("requiredSeconds", out var required))
        {
            Assert.Equal(TimeSpan.FromSeconds(required.GetDouble()), status.Wait.Required);
        }

        if (step.TryGetProperty("usedInPeriod", out var used))
        {
            Assert.NotNull(status.Allowance);
            Assert.Equal(used.GetInt32(), status.Allowance!.UsedInPeriod);
        }

        if (step.TryGetProperty("maxUsesPerPeriod", out var maxUses))
        {
            Assert.NotNull(status.Allowance);
            Assert.Equal(maxUses.GetInt32(), status.Allowance!.MaxUsesPerPeriod);
        }

        if (step.TryGetProperty("grant", out var grantElement))
        {
            if (grantElement.ValueKind == JsonValueKind.Null)
            {
                Assert.Null(status.Grant);
            }
            else
            {
                var expectedGrant = new EmergencyExitGrant(
                    grantElement.GetProperty("sessionId").GetString()!,
                    grantElement.GetProperty("releaseOtherSessionRestrictions").GetBoolean(),
                    grantElement.GetProperty("releaseAccountSwitchRestriction").GetBoolean(),
                    DateOnly.ParseExact(
                        grantElement.GetProperty("grantedOnDeviceDate").GetString()!,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture));
                Assert.Equal(expectedGrant, status.Grant);
            }
        }

        if (step.TryGetProperty("stateLost", out var stateLost))
        {
            Assert.Equal(stateLost.GetBoolean(), status.StateLost);
        }

        if (step.TryGetProperty("timeUnverified", out var timeUnverified))
        {
            Assert.Equal(timeUnverified.GetBoolean(), status.TimeUnverified);
        }
    }

    private static IEnumerable<JsonElement> Group(string name) => RootElement.Value.GetProperty(name).EnumerateArray();

    private static JsonElement Case(string group, string id) =>
        Group(group).Single(x => x.GetProperty("id").GetString() == id);

    private static TheoryData<string> Ids(string group)
    {
        var data = new TheoryData<string>();
        foreach (var vector in Group(group))
        {
            data.Add(vector.GetProperty("id").GetString()!);
        }

        return data;
    }

    private static TimeSpan Seconds(JsonElement element, string name) =>
        TimeSpan.FromSeconds(element.GetProperty(name).GetDouble());

    private sealed class FakeClockDeviceCalendar(FakeProtectedClock clock) : IDeviceCalendar
    {
        public DateOnly GetLocalDate(DateTimeOffset wallClockUtc) =>
            DateOnly.FromDateTime(wallClockUtc.ToOffset(clock.LocalOffset).DateTime);
    }
}
