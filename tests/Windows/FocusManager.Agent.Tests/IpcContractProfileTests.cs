using System.Text.Json;
using System.Text.Json.Nodes;
using FocusManager.Contracts;
using Xunit;

namespace FocusManager.Agent.Tests;

public sealed partial class IpcContractSchemaTests
{
    [Fact]
    public void ProfileCommandExamples_AreCompleteAndRoundTripThroughGeneratedTypes()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "contracts");
        var schema = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "ui-agent-ipc.schema.json")))!;
        var examples = schema["x-commandExamples"]!.AsArray();
        var profile = ReadProfile("profile-study-allowlist.json");
        var commands = new HashSet<AgentCommandType>();
        foreach (var example in examples)
        {
            var request = example!["request"]!;
            var response = example["response"]!;
            ExpandProfileFixture(request, profile);
            ExpandProfileFixture(response, profile);
            var input = RoundTrip<AgentRequestEnvelope>(request);
            var output = RoundTrip<AgentResponseEnvelope>(response);
            Assert.True(commands.Add(input.Command));
            Assert.True(output.Success);
            Assert.Equal(input.Command, output.ReplyTo);
            AssertPayloadCoupling(request, "command", AgentCommandType.ListProfiles);
            AssertPayloadCoupling(response, "replyTo", AgentCommandType.DeleteProfile);
        }

        Assert.Equal(Enum.GetValues<AgentCommandType>().Where(c => (int)c is >= 5 and <= 17), commands.Order());
    }

    [Theory]
    [InlineData("profile-study-allowlist.json")]
    [InlineData("profile-sleep-blocklist.json")]
    public void ProfilePayload_UsesTheCanonicalDocumentAndRejectsNestedDrift(string file)
    {
        var profile = ReadProfile(file);
        profile["sync"]!["revision"] = 4294967296L;
        var request = new JsonObject { ["command"] = 8, ["profile"] = profile };
        Assert.Equal(4294967296L, RoundTrip<AgentRequestEnvelope>(request).Profile!.Sync.Revision);
        var originalMode = profile["mode"]!.GetValue<string>();
        profile["mode"] = "hybrid";
        AssertInvalid(request);
        profile["mode"] = originalMode;
        profile["unrecognizedDocumentField"] = true;
        AssertInvalid(request);
        profile.AsObject().Remove("unrecognizedDocumentField");
        profile["schemaVersion"] = 9999;
        AssertInvalid(request);
    }

    [Fact]
    public void ManualStart_ReportsOutcomesForEachRequestedProfile()
    {
        var request = RoundTrip<AgentRequestEnvelope>(JsonNode.Parse(
            """{"command":10,"profileIds":["study","sleep"]}""")!);
        Assert.Equal(new[] { "study", "sleep" }, request.ProfileIds);
        var reply = RoundTrip<AgentResponseEnvelope>(JsonNode.Parse("""
            {"success":true,"replyTo":10,"sessionStarts":[
              {"profileId":"study","state":"alreadyActive","session":{
                "sessionId":"a","profileId":"study","triggerKind":"manual","startedAtUtc":"2026-12-17T09:00:00Z"}},
              {"profileId":"sleep","state":"profileNotFound"}
            ]}
            """)!);
        Assert.Equal(ManualStartState.AlreadyActive, reply.SessionStarts![0].State);
        Assert.Equal(ManualStartState.ProfileNotFound, reply.SessionStarts[1].State);
        Assert.Null(reply.SessionStarts[1].Session);
    }

    [Fact]
    public void ProfileFailures_UseStableCodesAndNoSuccessfulPayload()
    {
        foreach (var code in new[] {
            "ActiveProfileReadOnly", "InvalidApplication", "ApplicationNotFound", "DuplicateApplication",
            "InvalidSite", "DuplicateSite", "InvalidFolder", "DuplicateFolder", "ProfileNotFound",
            "DuplicateProfile", "SessionNotFound", "ProtectedSession", "ProtectedSystemComponent", "FixedDefault"
        })
        {
            var response = new JsonObject { ["success"] = false, ["errorCode"] = code };
            var decoded = RoundTrip<AgentResponseEnvelope>(response);
            Assert.Equal(code, decoded.ErrorCode!.Value.ToString());
            response["profiles"] = new JsonArray();
            AssertInvalid(response);
        }
    }

    [Theory]
    [InlineData("""{"success":false,"errorCode":"ProtectedSession","kind":"response","studyModeStatus":null,"whitelist":null}""")]
    [InlineData("""{"success":false,"errorCode":"ActiveProfileReadOnly","futureDiagnostic":{"source":"test"}}""")]
    [InlineData("""{"success":false,"errorCode":"InvalidRequest","kind":"event","studyModeStatus":{"isEnabled":true},"whitelist":{"config":{"allowedApps":[],"allowedFolders":[],"allowedSites":[]}}}""")]
    [InlineData("""{"success":false,"kind":"event","studyModeStatus":{"isEnabled":true}}""")]
    public void FailureFrames_AcceptExplicitNullsAdditiveFieldsAndLegacyShapes(string json)
    {
        AssertValidAgainstSchema(json);
    }

    [Fact]
    public void PackagedPicker_PreservesTheFamilyAndApplicationId()
    {
        var response = RoundTrip<AgentResponseEnvelope>(JsonNode.Parse("""
            {"success":true,"replyTo":15,"installedApplications":[{
              "displayName":"Clock","executablePath":"Clock.exe","source":"packagedApplication",
              "package":{"name":"App","publisher":"Vendor","familyName":"App_1","fullName":"App_1.0","applicationId":"Clock"}
            }]}
            """)!);
        var package = Assert.Single(response.InstalledApplications!).Package!;
        Assert.Equal("App_1", package.FamilyName);
        Assert.Equal("Clock", package.ApplicationId);
    }

    [Theory]
    [InlineData("""{"command":6}""")]
    [InlineData("""{"command":7,"profile":{"name":"Study"}}""")]
    [InlineData("""{"command":8,"profile":null}""")]
    [InlineData("""{"command":9,"profileId":""}""")]
    [InlineData("""{"command":10,"profileIds":[]}""")]
    [InlineData("""{"command":10,"profileIds":["study","study"]}""")]
    [InlineData("""{"command":10,"profileIds":["invalid id"]}""")]
    [InlineData("""{"command":10,"sessionId":"s"}""")]
    [InlineData("""{"command":11,"sessionId":""}""")]
    [InlineData("""{"command":12,"profileId":"study"}""")]
    [InlineData("""{"command":14,"defaultException":{"key":"file-explorer","enabled":false}}""")]
    [InlineData("""{"success":true,"replyTo":13,"defaultExceptions":[{"key":"file-explorer","classification":"fixedDefault","reason":"Browse","displayName":"Explorer","enabled":false,"fullPath":"explorer.exe"}]}""")]
    [InlineData("""{"success":true,"replyTo":15,"installedApplications":[{"displayName":"Clock","executablePath":"Clock.exe","source":"packagedApplication","package":{"name":"App","publisher":"Vendor","familyName":"App_1","fullName":"App_1.0"}}]}""")]
    [InlineData("""{"command":14,"defaultException":{"key":"clock"}}""")]
    [InlineData("""{"command":14,"defaultException":{"key":"system-drive-root","enabled":false}}""")]
    [InlineData("""{"command":14,"defaultException":{"key":"explorer-shell","enabled":true}}""")]
    [InlineData("""{"command":14,"defaultException":{"key":"clock","enabled":"yes"}}""")]
    [InlineData("""{"command":17,"startupSelection":{"selectionMode":"lastUsed"}}""")]
    [InlineData("""{"command":17,"startupSelection":{"selectionMode":"explicit","autoStartBlockingOnLaunch":true,"explicitProfileIds":["study","study"],"lastUsedProfileIds":[]}}""")]
    [InlineData("""{"success":true,"replyTo":9,"error":"Failure"}""")]
    [InlineData("""{"success":true,"replyTo":5}""")]
    [InlineData("""{"success":true,"replyTo":6,"profiles":[]}""")]
    [InlineData("""{"success":true,"replyTo":10,"sessionStarts":[{"profileId":"study","state":"started"}]}""")]
    [InlineData("""{"success":true,"replyTo":12,"activeSessions":[{"sessionId":"test"}]}""")]
    [InlineData("""{"success":true,"replyTo":13,"defaultExceptions":[{"key":"system-drive-root","classification":"protectedSystemComponent","reason":"Root only","displayName":"Root","enabled":false}]}""")]
    [InlineData("""{"success":true,"replyTo":15,"installedApplications":[{"displayName":"Clock","executablePath":"Clock.exe","source":"packagedApplication"}]}""")]
    [InlineData("""{"success":true,"replyTo":17,"startupSelection":null}""")]
    [InlineData("""{"success":false,"errorCode":"ActiveProfileReadOnly","kind":"response","studyModeStatus":{"isEnabled":true}}""")]
    [InlineData("""{"success":false,"errorCode":"InvalidFolder","whitelist":{"config":{"allowedApps":[],"allowedFolders":[],"allowedSites":[]}}}""")]
    [InlineData("""{"success":false,"errorCode":"FixedDefault","kind":"event"}""")]
    [InlineData("""{"success":false,"errorCode":"ProtectedSession","replyTo":11}""")]
    [InlineData("""{"success":false,"errorCode":"ProfileNotFound","agentInfo":{"agentVersion":"1","minProtocolVersion":1,"maxProtocolVersion":1,"platform":"windows","capabilities":[]}}""")]
    [InlineData("""{"success":true,"errorCode":"ActiveProfileReadOnly"}""")]
    public void MalformedProfileMessages_AreRejected(string json) => AssertInvalid(JsonNode.Parse(json)!);

    private static void AssertPayloadCoupling(JsonNode message, string discriminator, AgentCommandType wrongCommand)
    {
        foreach (var (key, _) in message.AsObject())
        {
            if (key == discriminator || key == "success") continue;

            var missing = message.DeepClone().AsObject();
            missing.Remove(key);
            AssertInvalid(missing);
            var mismatched = message.DeepClone();
            mismatched[discriminator] = (int)wrongCommand;
            AssertInvalid(mismatched);
        }
    }

    private static void AssertInvalid(JsonNode node) =>
        Assert.False(ContractSchema.Evaluate(node, SchemaEvaluationOptions).IsValid, node.ToJsonString());

    private static T RoundTrip<T>(JsonNode message) where T : class
    {
        var before = message.ToJsonString();
        AssertValidAgainstSchema(before);
        var value = JsonSerializer.Deserialize<T>(before, IpcProtocol.JsonOptions)!;
        var after = JsonSerializer.Serialize(value, IpcProtocol.JsonOptions);
        AssertValidAgainstSchema(after);
        AssertPreserved(message, JsonNode.Parse(after));
        return value;
    }

    // Generated records may add explicit defaults. No supplied wire value may be lost.
    private static void AssertPreserved(JsonNode? expected, JsonNode? actual)
    {
        if (expected is JsonObject fields)
        {
            var obj = Assert.IsType<JsonObject>(actual);
            foreach (var (key, value) in fields)
            {
                Assert.True(obj.ContainsKey(key), key);
                AssertPreserved(value, obj[key]);
            }
        }
        else if (expected is JsonArray items)
        {
            var arr = Assert.IsType<JsonArray>(actual);
            Assert.Equal(items.Count, arr.Count);
            for (var i = 0; i < items.Count; ++i) AssertPreserved(items[i], arr[i]);
        }
        else
        {
            Assert.True(JsonNode.DeepEquals(expected, actual));
        }
    }

    private static JsonNode ReadProfile(string name) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "contracts",
            "examples", "profile-model", "valid", name)))!;

    // Fixed local fixture, not an arbitrary path or network resolver.
    private static void ExpandProfileFixture(JsonNode message, JsonNode profile)
    {
        if (message["profile"] is JsonObject single && single.ContainsKey("$fixture"))
        {
            Assert.Equal("profile-study-allowlist.json", single["$fixture"]!.GetValue<string>());
            message["profile"] = profile.DeepClone();
        }
        if (message["profiles"] is JsonArray list)
        {
            foreach (var entry in list.ToList())
            {
                Assert.Equal("profile-study-allowlist.json", entry!["$fixture"]!.GetValue<string>());
                entry!.ReplaceWith(profile.DeepClone());
            }
        }
    }
}
