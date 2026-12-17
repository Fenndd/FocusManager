using System.Globalization;
using System.Text.Json;
using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Tests.Protection.Levels;
using FocusManager.Core.Tests.Time;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Challenges;

/// <summary>T096: the phrase and friction/recovery timeline vectors, run against <see cref="ExitChallenge"/>.</summary>
public sealed class ExitChallengeVectorTests
{
    public static TheoryData<string> PhraseIds() => ProtectionVectors.Ids("phrases");

    public static TheoryData<string> TimelineIds() => ProtectionVectors.Ids("frictionTimelines");

    [Theory]
    [MemberData(nameof(PhraseIds))]
    public void Phrase_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("phrases", id);
        var configured = vector.GetProperty("configured").GetString()!;
        var entered = vector.GetProperty("entered").GetString()!;
        var method = ProtectionVectors.Enum<PhraseInputMethod>(vector, "method");
        var expected = vector.GetProperty("expected").GetString();

        var clock = new FakeProtectedClock("boot-1", TimeSpan.Zero, DateTimeOffset.UnixEpoch);
        var challenge = ExitChallenge.CreateFriction(new FrictionConfig(0, configured), clock);
        var result = challenge.SubmitPhrase(entered, method);

        var expectedResult = expected switch
        {
            "match" => PhraseResult.Accepted,
            "mismatch" => PhraseResult.Mismatch,
            "pasteNotAllowed" => PhraseResult.PasteNotAllowed,
            _ => throw new InvalidDataException($"Unknown phrase expectation '{expected}'.")
        };
        Assert.Equal(expectedResult, result);
        if (method == PhraseInputMethod.Typed)
        {
            Assert.Equal(expected == "match", PhraseMatcher.Matches(configured, entered));
        }
    }

    [Theory]
    [MemberData(nameof(TimelineIds))]
    public void Timeline_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("frictionTimelines", id);
        var clockSpec = vector.GetProperty("clock");
        var clock = new FakeProtectedClock(
            clockSpec.GetProperty("bootId").GetString(),
            Seconds(clockSpec, "monotonicSeconds"),
            DateTimeOffset.Parse(clockSpec.GetProperty("wallClockUtc").GetString()!, CultureInfo.InvariantCulture));
        TimeSpan? freshness = vector.TryGetProperty("freshnessSeconds", out var f) ? TimeSpan.FromSeconds(f.GetDouble()) : null;
        var spec = vector.GetProperty("challenge");

        ExitChallenge Create(VisibleWaitSnapshot? saved) => spec.GetProperty("kind").GetString() switch
        {
            "friction" => ExitChallenge.CreateFriction(
                new FrictionConfig(
                    spec.GetProperty("waitSeconds").GetInt32(),
                    spec.TryGetProperty("requiredPhrase", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null),
                clock,
                saved,
                freshness),
            "recovery" => ExitChallenge.CreateRecovery(
                clock,
                new PasswordProtectionConfig("fixture", "pbkdf2-sha256", "fixture",
                    spec.TryGetProperty("recoveryWaitMinutes", out var w) ? w.GetInt32() : ProtectionLimits.RecoveryWaitDefaultMinutes),
                ProtectionVectors.Enum<RecoveryLanguage>(spec, "language"),
                saved,
                freshness),
            var other => throw new InvalidDataException($"Unknown challenge kind '{other}'.")
        };

        if (vector.TryGetProperty("expectInvalid", out var invalid) && invalid.GetBoolean())
        {
            Assert.ThrowsAny<ArgumentException>(() => Create(null));
            return;
        }

        var challenge = Create(null);
        var index = 0;
        foreach (var step in vector.GetProperty("steps").EnumerateArray())
        {
            var op = step.GetProperty("op").GetString();
            var where = $"{id} step {index++} ({op})";
            switch (op)
            {
                case "advance":
                    clock.Advance(Seconds(step, "seconds"));
                    break;
                case "setWallClock":
                    clock.SetWallClock(Seconds(step, "deltaSeconds"));
                    break;
                case "monotonicJump":
                    clock.JumpMonotonic(Seconds(step, "deltaSeconds"));
                    break;
                case "report":
                    challenge.ReportScreen(ProtectionVectors.Enum<WaitScreenState>(step, "state"));
                    break;
                case "burst":
                {
                    var state = ProtectionVectors.Enum<WaitScreenState>(step, "state");
                    for (var i = 0; i < step.GetProperty("count").GetInt32(); i++)
                    {
                        challenge.ReportScreen(state);
                    }

                    break;
                }

                case "heartbeats":
                {
                    var state = ProtectionVectors.Enum<WaitScreenState>(step, "state");
                    var interval = Seconds(step, "intervalSeconds");
                    challenge.ReportScreen(state);
                    for (var elapsed = TimeSpan.Zero; elapsed < Seconds(step, "seconds"); elapsed += interval)
                    {
                        clock.Advance(interval);
                        challenge.ReportScreen(state);
                    }

                    break;
                }

                case "phrase":
                    Assert.True(
                        ProtectionVectors.Enum<PhraseResult>(step, "expect") == challenge.SubmitPhrase(
                            step.GetProperty("text").GetString()!,
                            ProtectionVectors.Enum<PhraseInputMethod>(step, "method")),
                        where);
                    break;
                case "restart":
                {
                    var saved = challenge.SaveProgress();
                    clock.Advance(Seconds(step, "downSeconds"));
                    if (step.TryGetProperty("reboot", out var reboot) && reboot.GetBoolean())
                    {
                        clock.Reboot(TimeSpan.Zero, Seconds(step, "monotonicAfterSeconds"));
                    }

                    challenge = Create(step.GetProperty("savedState").GetString() switch
                    {
                        "kept" => saved,
                        "missing" => null,
                        "corrupt" => new VisibleWaitSnapshot(TimeSpan.FromSeconds(-1)),
                        var other => throw new InvalidDataException($"Unknown savedState '{other}'.")
                    });
                    break;
                }

                case "cancel":
                    challenge.Cancel();
                    break;
                case "check":
                    Check(challenge, step, where);
                    break;
                default:
                    throw new InvalidDataException($"Unknown step '{op}' in {where}.");
            }
        }
    }

    [Fact]
    public void TimelineVectors_CoverTheRequiredScenarios()
    {
        var ids = ProtectionVectors.IdList("frictionTimelines").ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "pause-completes-only-after-configured-visible-time", "hidden-time-credits-nothing-and-keeps-credited",
                "device-locked-time-credits-nothing", "display-off-time-credits-nothing", "stale-visible-report-credits-one-freshness-window",
                "burst-of-visible-reports-credits-only-real-time", "wall-clock-moves-do-not-change-credit", "wait-and-phrase-both-required",
                "restart-keeps-accrued-time", "recovery-default-wait-then-phrase"
            },
            ids);
    }

    private static void Check(ExitChallenge challenge, JsonElement step, string where)
    {
        var status = challenge.GetStatus();
        Assert.True(Seconds(step, "creditedSeconds") == status.Wait.Credited, $"{where}: credited {status.Wait.Credited}");
        Expect(step, "waitComplete", status.WaitComplete, where);
        Expect(step, "complete", status.IsComplete, where);
        Expect(step, "phraseRequired", status.PhraseRequired, where);
        Expect(step, "cancelled", status.IsCancelled, where);
        Expect(step, "stateLost", challenge.StateLost, where);
        Expect(step, "timeUnverified", challenge.TimeUnverified, where);
    }

    private static void Expect(JsonElement step, string name, bool actual, string where)
    {
        if (step.TryGetProperty(name, out var expected))
        {
            Assert.True(expected.GetBoolean() == actual, $"{where}: {name} expected {expected.GetBoolean()}");
        }
    }

    private static TimeSpan Seconds(JsonElement element, string name) => TimeSpan.FromSeconds(element.GetProperty(name).GetDouble());
}
