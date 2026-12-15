using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Tests.Profiles;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Levels;

/// <summary>T096: the decision matrix, service stops, validation, weakening and active-edit vectors.</summary>
public sealed class ProtectionPolicyVectorTests
{
    public static TheoryData<string> DecisionIds() => ProtectionVectors.Ids("cases");

    public static TheoryData<string> ServiceStopIds() => ProtectionVectors.Ids("serviceStops");

    public static TheoryData<string> ValidationIds() => ProtectionVectors.Ids("configValidation");

    public static TheoryData<string> WeakeningIds() => ProtectionVectors.Ids("weakening");

    public static TheoryData<string> ActiveEditIds() => ProtectionVectors.Ids("activeEdits");

    [Theory]
    [MemberData(nameof(DecisionIds))]
    public void Decision_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("cases", id);
        var level = ProtectionVectors.Enum<ProtectionLevel>(vector, "level");
        var action = vector.GetProperty("action").GetString()!;

        var actual = action == "startSession"
            ? ProtectionPolicy.DecideStart(level, vector.GetProperty("hasFiniteDeadline").GetBoolean())
            : ProtectionPolicy.Decide(level, ProtectionVectors.Enum<ProtectionAction>(action));

        Assert.Equal(ProtectionVectors.ReadDecision(vector.GetProperty("expected")), actual);
    }

    [Fact]
    public void DecisionVectors_CoverEveryLevelAgainstEveryAction()
    {
        var covered = ProtectionVectors.Group("cases")
            .Select(x => (x.GetProperty("level").GetString(), x.GetProperty("action").GetString()))
            .ToHashSet();

        var actions = System.Enum.GetNames<ProtectionAction>().Select(x => char.ToLowerInvariant(x[0]) + x[1..]).Append("startSession");
        foreach (var level in System.Enum.GetNames<ProtectionLevel>().Select(x => x.ToLowerInvariant()))
        {
            foreach (var action in actions)
            {
                Assert.Contains((level, action), covered);
            }
        }
    }

    [Theory]
    [MemberData(nameof(ServiceStopIds))]
    public void ServiceStop_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("serviceStops", id);
        var levels = vector.GetProperty("levels").EnumerateArray().Select(x => ProtectionVectors.Enum<ProtectionLevel>(x.GetString()!)).ToList();
        var expected = vector.GetProperty("expected").EnumerateArray().Select(ProtectionVectors.ReadDecision).ToList();

        Assert.Equal(expected, ProtectionPolicy.DecideServiceStop(levels));
    }

    [Theory]
    [MemberData(nameof(ValidationIds))]
    public void ConfigValidation_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("configValidation", id);
        var config = ProtectionVectors.ReadConfig(vector.GetProperty("protection"));
        var expected = vector.GetProperty("expectedIssues").EnumerateArray().Select(x => ProtectionVectors.Enum<ProtectionConfigIssue>(x.GetString()!)).ToList();

        Assert.Equal(expected, ProtectionConfigValidator.Validate(config));
    }

    [Theory]
    [MemberData(nameof(WeakeningIds))]
    public void WeakeningComparison_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("weakening", id);
        var before = ProtectionVectors.ReadConfig(vector.GetProperty("before"));
        var after = ProtectionVectors.ReadConfig(vector.GetProperty("after"));

        Assert.Equal(ProtectionVectors.Enum<ProtectionChange>(vector, "expected"), ProtectionConfigComparer.Compare(before, after));
    }

    [Fact]
    public void WeakeningComparison_IsSymmetricForStrongerAndWeaker()
    {
        foreach (var vector in ProtectionVectors.Group("weakening"))
        {
            var before = ProtectionVectors.ReadConfig(vector.GetProperty("before"));
            var after = ProtectionVectors.ReadConfig(vector.GetProperty("after"));
            var forward = ProtectionConfigComparer.Compare(before, after);
            var backward = ProtectionConfigComparer.Compare(after, before);

            var expectedBackward = forward switch
            {
                ProtectionChange.Weakened => ProtectionChange.Strengthened,
                ProtectionChange.Strengthened => ProtectionChange.Weakened,
                _ => forward
            };
            Assert.True(expectedBackward == backward, vector.GetProperty("id").GetString());
        }
    }

    [Theory]
    [MemberData(nameof(ActiveEditIds))]
    public async Task ActiveProfileChange_IsDeniedAtEveryLevel_AndGuardRejectsTheWrite(string id)
    {
        var vector = ProtectionVectors.Case("activeEdits", id);
        var level = ProtectionVectors.Enum<ProtectionLevel>(vector, "level");
        var before = ProtectionVectors.ReadConfig(vector.GetProperty("before"));
        var after = ProtectionVectors.ReadConfig(vector.GetProperty("after"));
        var change = vector.GetProperty("change").GetString();

        // The decision is the same however the change compares (B1) and is not a check to pass.
        Assert.Equal(ProtectionVectors.ReadDecision(vector.GetProperty("expectedDecision")), ProtectionPolicy.Decide(level, ProtectionAction.EditActiveProfile));
        Assert.Equal(ProtectionVectors.Enum<ProtectionChange>(vector, "expectedComparison"), ProtectionConfigComparer.Compare(before, after));

        // The storage boundary agrees: the write of the active profile is rejected and nothing changes.
        var profile = new VectorProfile("study", ProfileMode.Allowlist, level.ToString().ToLowerInvariant(), Websites: ["docs.example.com"]);
        var store = new InMemoryProfileStore();
        var original = profile.Build(ProfilePlatform.Windows, revision: 3);
        await store.SaveProfileAsync(original);
        var attempted = change == "delete"
            ? profile.Build(ProfilePlatform.Windows, revision: 4, deleted: true)
            : (profile with { Websites = ["docs.example.com", "other.example.com"] }).Build(ProfilePlatform.Windows, revision: 4);

        var result = await new ActiveProfileEditGuard(store).SaveProfileAsync(attempted, ["study"]);

        Assert.Equal(ProfileWriteStatus.RejectedActiveProfile, result.Status);
        Assert.Same(original, await store.GetProfileAsync("study"));
    }

    [Fact]
    public void EveryVectorCase_CitesItsRequirements()
    {
        var groups = new[]
        {
            "cases", "serviceStops", "configValidation", "weakening", "activeEdits", "phrases", "frictionTimelines",
            "codeDerivation", "codeCreation", "codeVerification", "codePolicy"
        };

        foreach (var group in groups)
        {
            foreach (var vector in ProtectionVectors.Group(group))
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
    public void Decide_RejectsUnknownLevelOrAction()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProtectionPolicy.Decide((ProtectionLevel)99, ProtectionAction.EndSession));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProtectionPolicy.Decide(ProtectionLevel.Normal, (ProtectionAction)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProtectionPolicy.DecideStart((ProtectionLevel)99, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProtectionPolicy.DecideServiceStop([(ProtectionLevel)99]));
    }

    [Fact]
    public void FrictionValidation_RejectsOverlongPhraseByCharacterCount()
    {
        var atLimit = new FrictionConfig(0, new string('a', 200));
        var overLimit = new FrictionConfig(0, new string('a', 201));
        var twoHundredEmoji = new FrictionConfig(0, string.Concat(Enumerable.Repeat("\U0001F600", 200)));
        var surrounded = new FrictionConfig(0, "  " + new string('a', 200) + "  ");

        Assert.Empty(ProtectionConfigValidator.ValidateFriction(atLimit));
        Assert.Equal([ProtectionConfigIssue.FrictionPhraseInvalid], ProtectionConfigValidator.ValidateFriction(overLimit));
        Assert.Empty(ProtectionConfigValidator.ValidateFriction(twoHundredEmoji));
        Assert.Empty(ProtectionConfigValidator.ValidateFriction(surrounded));
    }

    [Fact]
    public void ProtectionPolicy_AgreesWithTimerEngineEarlyExitRules()
    {
        // T088 engine: normal allows, friction/password need the early-exit check, strict never allows (C2).
        Assert.Equal(ProtectionDecisionKind.Allowed, ProtectionPolicy.Decide(ProtectionLevel.Normal, ProtectionAction.PauseSession).Kind);
        Assert.Equal(ProtectionDecisionKind.CheckRequired, ProtectionPolicy.Decide(ProtectionLevel.Friction, ProtectionAction.ShortenSession).Kind);
        Assert.Equal(ProtectionDecisionKind.CheckRequired, ProtectionPolicy.Decide(ProtectionLevel.Password, ProtectionAction.PauseSession).Kind);
        Assert.True(ProtectionPolicy.Decide(ProtectionLevel.Strict, ProtectionAction.PauseSession).IsDenied);
    }

    [Fact]
    public void PasswordConfig_ToString_DoesNotPrintHashOrSalt()
    {
        var config = new PasswordProtectionConfig("pbkdf2-sha256$v1$i=1$SECRETHASHVALUE", "pbkdf2-sha256", "SECRETSALTVALUE");

        var text = new ProtectionConfig(ProtectionLevel.Password, Password: config).ToString();

        Assert.DoesNotContain("SECRETHASHVALUE", text);
        Assert.DoesNotContain("SECRETSALTVALUE", text);
        Assert.DoesNotContain("SECRETHASHVALUE", config.ToString());
    }
}
