using System.Text.Json;
using System.Text.Json.Nodes;
using FocusManager.Agent.Enforcement;
using FocusManager.Agent.Monitoring;
using FocusManager.Agent.Services;
using FocusManager.Agent.Tests.TestDoubles;
using FocusManager.Agent.Tray;
using FocusManager.Contracts;
using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using FocusManager.Core.Session;
using FocusManager.Platform.Windows;
using Json.Schema;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;
using Xunit;

namespace FocusManager.Agent.Tests;

public sealed class IpcContractSchemaTests
{
    private static readonly JsonSchema ContractSchema = LoadContractSchema();
    private static readonly EvaluationOptions SchemaEvaluationOptions = new()
    {
        OutputFormat = OutputFormat.List
    };

    [Fact]
    public void RequestEnvelopes_ForAllCommands_ValidateAgainstSchema_AndPreserveWireFormat()
    {
        var populatedConfig = CreatePopulatedWhitelistDto();

        var requests = new[]
        {
            new AgentRequestEnvelope(AgentCommandType.GetStudyModeStatus),
            new AgentRequestEnvelope(AgentCommandType.SetStudyMode, SetStudyMode: new SetStudyModeRequest(true)),
            new AgentRequestEnvelope(AgentCommandType.SetStudyMode, SetStudyMode: new SetStudyModeRequest(false)),
            new AgentRequestEnvelope(AgentCommandType.GetWhitelist),
            new AgentRequestEnvelope(AgentCommandType.SaveWhitelist, SaveWhitelist: new SaveWhitelistRequest(WhitelistConfigDto.Empty)),
            new AgentRequestEnvelope(AgentCommandType.SaveWhitelist, SaveWhitelist: new SaveWhitelistRequest(populatedConfig))
        };

        foreach (var request in requests)
        {
            var json = JsonSerializer.Serialize(request, IpcProtocol.JsonOptions);
            AssertValidAgainstSchema(json);

            var obj = JsonNode.Parse(json)!.AsObject();
            Assert.True(obj.TryGetPropertyValue("command", out var commandNode));
            Assert.Equal(JsonValueKind.Number, commandNode!.GetValueKind());
            Assert.Equal((int)request.Command, commandNode.GetValue<int>());
            Assert.True(obj.ContainsKey("setStudyMode"));
            Assert.True(obj.ContainsKey("saveWhitelist"));
        }
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task AgentHostedService_SerializedResponses_ForAllCommands_ValidateAgainstSchema()
    {
        using var harness = new AgentServiceTestHarness();

        // 1. GetStudyModeStatus
        var getStatusReq = JsonSerializer.Serialize(
            new AgentRequestEnvelope(AgentCommandType.GetStudyModeStatus),
            IpcProtocol.JsonOptions);
        var getStatusRespJson = await harness.Service.ProcessRawRequestAsync(getStatusReq);
        AssertValidAgainstSchema(getStatusRespJson);
        var getStatusResp = JsonSerializer.Deserialize<AgentResponseEnvelope>(getStatusRespJson, IpcProtocol.JsonOptions);
        Assert.NotNull(getStatusResp);
        Assert.True(getStatusResp!.Success);
        Assert.Null(getStatusResp.Error);
        Assert.NotNull(getStatusResp.StudyModeStatus);
        Assert.False(getStatusResp.StudyModeStatus!.IsEnabled);

        // 2. SetStudyMode (false — exercises command dispatch and response serialization without starting live OS monitors)
        var setStudyModeReq = JsonSerializer.Serialize(
            new AgentRequestEnvelope(AgentCommandType.SetStudyMode, SetStudyMode: new SetStudyModeRequest(false)),
            IpcProtocol.JsonOptions);
        var setStudyModeRespJson = await harness.Service.ProcessRawRequestAsync(setStudyModeReq);
        AssertValidAgainstSchema(setStudyModeRespJson);
        var setStudyModeResp = JsonSerializer.Deserialize<AgentResponseEnvelope>(setStudyModeRespJson, IpcProtocol.JsonOptions);
        Assert.NotNull(setStudyModeResp);
        Assert.True(setStudyModeResp!.Success);
        Assert.Null(setStudyModeResp.Error);

        // 3. GetWhitelist (empty)
        var getWhitelistReq = JsonSerializer.Serialize(
            new AgentRequestEnvelope(AgentCommandType.GetWhitelist),
            IpcProtocol.JsonOptions);
        var emptyWhitelistRespJson = await harness.Service.ProcessRawRequestAsync(getWhitelistReq);
        AssertValidAgainstSchema(emptyWhitelistRespJson);
        var emptyWhitelistResp = JsonSerializer.Deserialize<AgentResponseEnvelope>(emptyWhitelistRespJson, IpcProtocol.JsonOptions);
        Assert.NotNull(emptyWhitelistResp?.Whitelist?.Config);
        Assert.Empty(emptyWhitelistResp!.Whitelist!.Config.AllowedApps);
        Assert.Empty(emptyWhitelistResp.Whitelist.Config.AllowedFolders);
        Assert.Empty(emptyWhitelistResp.Whitelist.Config.AllowedSites);

        // 4. SaveWhitelist (populated)
        var populatedDto = CreatePopulatedWhitelistDto();
        var saveWhitelistReq = JsonSerializer.Serialize(
            new AgentRequestEnvelope(AgentCommandType.SaveWhitelist, SaveWhitelist: new SaveWhitelistRequest(populatedDto)),
            IpcProtocol.JsonOptions);
        AssertValidAgainstSchema(saveWhitelistReq);

        var saveWhitelistRespJson = await harness.Service.ProcessRawRequestAsync(saveWhitelistReq);
        AssertValidAgainstSchema(saveWhitelistRespJson);
        var saveWhitelistResp = JsonSerializer.Deserialize<AgentResponseEnvelope>(saveWhitelistRespJson, IpcProtocol.JsonOptions);
        Assert.NotNull(saveWhitelistResp);
        Assert.True(saveWhitelistResp!.Success);

        // 5. GetWhitelist (populated round-trip)
        var populatedWhitelistRespJson = await harness.Service.ProcessRawRequestAsync(getWhitelistReq);
        AssertValidAgainstSchema(populatedWhitelistRespJson);
        var populatedWhitelistResp = JsonSerializer.Deserialize<AgentResponseEnvelope>(populatedWhitelistRespJson, IpcProtocol.JsonOptions);
        Assert.NotNull(populatedWhitelistResp?.Whitelist?.Config);
        Assert.Equal(populatedDto.AllowedApps, populatedWhitelistResp!.Whitelist!.Config.AllowedApps);
        Assert.Equal(populatedDto.AllowedFolders, populatedWhitelistResp.Whitelist.Config.AllowedFolders);
        Assert.Equal(populatedDto.AllowedSites, populatedWhitelistResp.Whitelist.Config.AllowedSites);
    }

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{not valid json")]
    [InlineData("""{"command":1}""")]
    [InlineData("""{"command":3}""")]
    [InlineData("""{"command":99}""")]
    public async Task AgentHostedService_FailureResponses_ValidateAgainstSchema(string? rawRequest)
    {
        using var harness = new AgentServiceTestHarness();

        var responseJson = await harness.Service.ProcessRawRequestAsync(rawRequest);
        AssertValidAgainstSchema(responseJson);

        var response = JsonSerializer.Deserialize<AgentResponseEnvelope>(responseJson, IpcProtocol.JsonOptions);
        Assert.NotNull(response);
        Assert.False(response!.Success);
        Assert.False(string.IsNullOrWhiteSpace(response.Error));
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"command":"GetStudyModeStatus"}""")]
    [InlineData("""{"command":99}""")]
    [InlineData("""{"Command":0}""")]
    [InlineData("""{"command":0,"unexpected":true}""")]
    [InlineData("""{"command":1}""")]
    [InlineData("""{"command":1,"setStudyMode":null}""")]
    [InlineData("""{"command":1,"setStudyMode":{}}""")]
    [InlineData("""{"command":3}""")]
    [InlineData("""{"command":3,"saveWhitelist":null}""")]
    [InlineData("""{"success":"true"}""")]
    [InlineData("""{"success":true,"extraField":123}""")]
    [InlineData("""{"success":true,"whitelist":{"config":{"allowedApps":[]}}}""")]
    public void InvalidPayloads_AreRejectedBySchema(string invalidJson)
    {
        var node = JsonNode.Parse(invalidJson);
        var evaluation = ContractSchema.Evaluate(node, SchemaEvaluationOptions);
        Assert.False(evaluation.IsValid, $"Expected payload to be rejected by schema: {invalidJson}");
    }

    private static WhitelistConfigDto CreatePopulatedWhitelistDto()
    {
        return new WhitelistConfigDto(
            [
                new AllowedAppDto("VS Code", @"C:\Program Files\Microsoft VS Code\Code.exe")
            ],
            [
                new AllowedFolderDto("Notes", @"D:\Study\Notes", AllowSubfolders: true),
                new AllowedFolderDto("Slides", @"D:\Study\Slides", AllowSubfolders: false)
            ],
            [
                new AllowedSiteDto("Wikipedia", "wikipedia.org"),
                new AllowedSiteDto("Docs", "*.microsoft.com")
            ]);
    }

    private static void AssertValidAgainstSchema(string json)
    {
        var node = JsonNode.Parse(json);
        Assert.NotNull(node);

        var evaluation = ContractSchema.Evaluate(node, SchemaEvaluationOptions);
        if (!evaluation.IsValid)
        {
            var errors = evaluation.Details
                .Where(d => d.HasErrors)
                .SelectMany(d => d.Errors!.Select(kvp => $"{d.InstanceLocation}: {kvp.Key} - {kvp.Value}"));
            Assert.Fail($"JSON failed schema validation.{Environment.NewLine}JSON: {json}{Environment.NewLine}Errors: {string.Join("; ", errors)}");
        }
    }

    private static JsonSchema LoadContractSchema()
    {
        var schemaPath = Path.Combine(AppContext.BaseDirectory, "contracts", "ui-agent-ipc.schema.json");
        Assert.True(File.Exists(schemaPath), $"Contract schema not found at '{schemaPath}'.");
        return JsonSchema.FromText(File.ReadAllText(schemaPath));
    }

    private sealed class AgentServiceTestHarness : IDisposable
    {
        private readonly string _registryRootPath;
        private readonly TrayHost _trayHost = new();
        private readonly SessionController _sessionController;

        public AgentServiceTestHarness()
        {
            _registryRootPath = $"Software\\FocusManager.Tests\\{Guid.NewGuid():N}";
            var policyPath = $"{_registryRootPath}\\ChromePolicy";

            var store = new InMemoryWhitelistStore();
            var notifier = new RecordingNotifier();
            var ruleEvaluator = new RuleEvaluator(PathRules.Windows);

            _sessionController = new SessionController(
                store,
                ruleEvaluator,
                new ProcessStartMonitor(new WmiProcessWatcher()),
                new AppEnforcer(ruleEvaluator, notifier, NullLogger<AppEnforcer>.Instance),
                new SiteEnforcer(new ChromePolicyRegistry(policyPath)),
                new ExplorerMonitor(new ExplorerInterop()),
                new FolderEnforcer(ruleEvaluator, new ExplorerInterop(), notifier, NullLogger<FolderEnforcer>.Instance),
                new SessionSnapshotService());

            Service = new AgentHostedService(
                NullLogger<AgentHostedService>.Instance,
                new StubHostApplicationLifetime(),
                _trayHost,
                _sessionController);
        }

        public AgentHostedService Service { get; }

        public void Dispose()
        {
            _sessionController.Dispose();
            _trayHost.Dispose();
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(_registryRootPath, throwOnMissingSubKey: false);
            }
            catch
            {
                // Best-effort cleanup only.
            }
        }
    }

    private sealed class InMemoryWhitelistStore : IWhitelistStore
    {
        private WhitelistConfig _config = new();
        private bool _studyModeEnabled;

        public Task<WhitelistConfig> LoadAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_config);
        }

        public Task SaveAsync(WhitelistConfig config, CancellationToken cancellationToken = default)
        {
            _config = config;
            return Task.CompletedTask;
        }

        public Task<bool> IsStudyModeEnabledAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_studyModeEnabled);
        }

        public Task SetStudyModeEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            _studyModeEnabled = enabled;
            return Task.CompletedTask;
        }
    }

    private sealed class StubHostApplicationLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication()
        {
        }
    }
}
