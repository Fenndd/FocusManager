using System.Text.Json;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Combination;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Combination;

/// <summary>How the runner orders the reports of every batch (the result must not change).</summary>
internal enum ReportOrder
{
    AsWritten,
    Reversed,
    Rotated,
    Shuffled
}

internal sealed class RecordingActivator : ISessionActivator
{
    public List<string> Calls { get; } = [];

    public List<SessionStartRequest> Starts { get; } = [];

    public List<SessionEndRequest> Ends { get; } = [];

    public Func<SessionStartRequest, Task>? OnStart { get; set; }

    public Func<SessionEndRequest, Task>? OnEnd { get; set; }

    public async Task StartAsync(SessionStartRequest request, CancellationToken cancellationToken = default)
    {
        if (OnStart is not null)
        {
            await OnStart(request);
        }

        Starts.Add(request);
        Calls.Add($"start {request.ProfileId} {request.SessionId}");
    }

    public async Task EndAsync(SessionEndRequest request, CancellationToken cancellationToken = default)
    {
        if (OnEnd is not null)
        {
            await OnEnd(request);
        }

        Ends.Add(request);
        Calls.Add($"end {request.ProfileId} {request.SessionId}");
    }
}

/// <summary>Runs <c>test-vectors/trigger-combination.json</c> (T089) against <see cref="TriggerCombiner"/>.</summary>
internal static class CombinationVectorRunner
{
    public static string VectorPath => Path.Combine(AppContext.BaseDirectory, "test-vectors", "trigger-combination.json");

    public static IEnumerable<object[]> CaseIds()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath));
        return document.RootElement.GetProperty("cases").EnumerateArray()
            .Select(c => new object[] { c.GetProperty("id").GetString()! })
            .ToList();
    }

    public static async Task RunAsync(string caseId, ReportOrder order = ReportOrder.AsWritten, int seed = 0)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath));
        var testCase = document.RootElement.GetProperty("cases").EnumerateArray()
            .Single(c => c.GetProperty("id").GetString() == caseId);

        var activator = new RecordingActivator();
        var counter = 0;
        var combiner = new TriggerCombiner(activator, () => $"s{++counter}");
        var random = new Random(seed);

        foreach (var profile in testCase.GetProperty("profiles").EnumerateArray())
        {
            var id = profile.GetProperty("id").GetString()!;
            var result = await combiner.ConfigureProfileAsync(Configuration(id, profile));
            Assert.Equal(ConfigurationResult.Applied, result);
        }

        var index = 0;
        foreach (var step in testCase.GetProperty("steps").EnumerateArray())
        {
            var op = step.GetProperty("op").GetString()!;
            var where = $"{caseId} [{order}] step {index++} ({op})";
            var expect = step.GetProperty("expect");
            var profileId = step.TryGetProperty("profile", out var p) ? p.GetString()! : "p1";
            activator.Calls.Clear();
            activator.Starts.Clear();
            activator.Ends.Clear();

            switch (op)
            {
                case "report":
                    var reports = step.GetProperty("reports").EnumerateArray().Select(ParseReport).ToList();
                    var batch = Reorder(reports, order, random);
                    var batchResult = await combiner.ReportBatchAsync(batch);
                    if (expect.TryGetProperty("ignored", out var ignored))
                    {
                        Assert.True(ignored.GetInt32() == batchResult.Ignored, $"{where}: ignored {batchResult.Ignored}");
                    }

                    break;
                case "endByUser":
                    var ended = await combiner.EndByUserAsync(profileId);
                    Assert.True(
                        string.Equals(expect.GetProperty("result").GetString(), ended.ToString(), StringComparison.OrdinalIgnoreCase),
                        $"{where}: result {ended}");
                    break;
                case "configure":
                    var configured = await combiner.ConfigureProfileAsync(Configuration(profileId, step));
                    Assert.True(
                        string.Equals(expect.GetProperty("result").GetString(), configured.ToString(), StringComparison.OrdinalIgnoreCase),
                        $"{where}: result {configured}");
                    break;
                case "restoreSession":
                    var restored = await combiner.RestoreSessionAsync(
                        profileId,
                        step.GetProperty("session").GetString()!,
                        ParseKind(step.GetProperty("kind").GetString()!));
                    Assert.True(expect.GetProperty("result").GetBoolean() == restored, $"{where}: restored {restored}");
                    break;
                default:
                    throw new InvalidOperationException($"{where}: unknown op.");
            }

            AssertCalls(where, expect.GetProperty("calls"), activator);
            if (expect.TryGetProperty("state", out var state))
            {
                var stateProfile = state.TryGetProperty("profile", out var sp) ? sp.GetString()! : profileId;
                AssertState(where, state, await combiner.GetStateAsync(stateProfile));
            }
        }
    }

    public static TriggerKind ParseKind(string text) => Enum.Parse<TriggerKind>(text, ignoreCase: true);

    private static ProfileTriggerConfiguration Configuration(string profileId, JsonElement element) => new(
        profileId,
        element.GetProperty("revision").GetString()!,
        element.GetProperty("sources").EnumerateArray()
            .Select(s => new SourceDescriptor(s.GetProperty("id").GetString()!, ParseKind(s.GetProperty("kind").GetString()!)))
            .ToList(),
        Enum.Parse<ProtectionLevel>(element.GetProperty("protection").GetString()!, ignoreCase: true));

    private static ActivationReport ParseReport(JsonElement element)
    {
        var source = element.GetProperty("source").GetString()!;
        var kind = element.TryGetProperty("kindOverride", out var over)
            ? ParseKind(over.GetString()!)
            : source switch
            {
                "manual" => TriggerKind.Manual,
                "schedule" => TriggerKind.Schedule,
                _ => TriggerKind.NetworkOrLocation
            };

        return new ActivationReport(
            source,
            kind,
            element.TryGetProperty("profile", out var profile) ? profile.GetString()! : "p1",
            Enum.Parse<ActivationState>(element.GetProperty("state").GetString()!, ignoreCase: true),
            element.TryGetProperty("reason", out var reason) ? Enum.Parse<ActivationReasonCode>(reason.GetString()!, ignoreCase: true) : ActivationReasonCode.Unspecified,
            element.TryGetProperty("occurrence", out var occurrence) ? occurrence.GetString() : null,
            element.TryGetProperty("remainingSeconds", out var remaining) ? TimeSpan.FromSeconds(remaining.GetInt64()) : null);
    }

    private static List<ActivationReport> Reorder(List<ActivationReport> reports, ReportOrder order, Random random)
    {
        switch (order)
        {
            case ReportOrder.Reversed:
                return Enumerable.Reverse(reports).ToList();
            case ReportOrder.Rotated when reports.Count > 1:
                return reports.Skip(1).Concat(reports.Take(1)).ToList();
            case ReportOrder.Shuffled:
                return reports.OrderBy(_ => random.Next()).ToList();
            default:
                return reports;
        }
    }

    private static void AssertCalls(string where, JsonElement expected, RecordingActivator activator)
    {
        var expectedCalls = expected.EnumerateArray().ToList();
        var starts = activator.Starts.ToList();
        var ends = activator.Ends.ToList();
        var startIndex = 0;
        var endIndex = 0;
        Assert.True(expectedCalls.Count == activator.Calls.Count, $"{where}: calls [{string.Join("; ", activator.Calls)}], expected {expectedCalls.Count}");

        for (var i = 0; i < expectedCalls.Count; i++)
        {
            var call = expectedCalls[i];
            var kind = call.GetProperty("call").GetString();
            var actualText = activator.Calls[i];
            Assert.StartsWith(kind + " ", actualText);

            if (kind == "start")
            {
                var request = starts[startIndex++];
                Assert.True(call.GetProperty("session").GetString() == request.SessionId, $"{where}: session {request.SessionId}");
                Assert.True(
                    ParseKind(call.GetProperty("kind").GetString()!) == request.TriggerKind,
                    $"{where}: kind {request.TriggerKind}");
                var reasons = call.GetProperty("reasons").EnumerateArray().Select(x => x.GetString()!).ToList();
                Assert.True(reasons.SequenceEqual(request.Reasons.Select(r => r.SourceId)), $"{where}: reasons [{string.Join(", ", request.Reasons.Select(r => r.SourceId))}]");
                if (call.TryGetProperty("remainingSeconds", out var remaining))
                {
                    TimeSpan? expectedRemaining = remaining.ValueKind == JsonValueKind.Null ? null : TimeSpan.FromSeconds(remaining.GetInt64());
                    Assert.True(expectedRemaining == request.ProtectedRemaining, $"{where}: remaining {request.ProtectedRemaining}");
                }

                if (call.TryGetProperty("profile", out var profile))
                {
                    Assert.Equal(profile.GetString(), request.ProfileId);
                }
            }
            else
            {
                var request = ends[endIndex++];
                Assert.True(call.GetProperty("session").GetString() == request.SessionId, $"{where}: session {request.SessionId}");
                Assert.True(
                    string.Equals(call.GetProperty("reason").GetString(), request.Reason.ToString(), StringComparison.OrdinalIgnoreCase),
                    $"{where}: reason {request.Reason}");
                if (call.TryGetProperty("profile", out var profile))
                {
                    Assert.Equal(profile.GetString(), request.ProfileId);
                }
            }
        }
    }

    private static void AssertState(string where, JsonElement expect, ProfileActivationState? state)
    {
        Assert.True(state is not null, $"{where}: no state");
        if (expect.TryGetProperty("session", out var session))
        {
            Assert.True(session.GetString() == state.SessionId, $"{where}: session {state.SessionId}");
        }

        if (expect.TryGetProperty("kind", out var kind))
        {
            TriggerKind? expectedKind = kind.ValueKind == JsonValueKind.Null ? null : ParseKind(kind.GetString()!);
            Assert.True(expectedKind == state.SessionKind, $"{where}: kind {state.SessionKind}");
        }

        List(where, expect, "reasons", state.Reasons.Select(r => r.SourceId));
        List(where, expect, "suppressed", state.SuppressedSources);
        List(where, expect, "unavailable", state.UnavailableSources);

        if (expect.TryGetProperty("remainingSeconds", out var remaining))
        {
            TimeSpan? expected = remaining.ValueKind == JsonValueKind.Null ? null : TimeSpan.FromSeconds(remaining.GetInt64());
            Assert.True(expected == state.ProtectedRemaining, $"{where}: remaining {state.ProtectedRemaining}");
        }
    }

    private static void List(string where, JsonElement expect, string name, IEnumerable<string> actual)
    {
        if (!expect.TryGetProperty(name, out var value))
        {
            return;
        }

        var expected = value.EnumerateArray().Select(x => x.GetString()!).ToList();
        var actualList = actual.ToList();
        Assert.True(expected.SequenceEqual(actualList), $"{where}: {name} [{string.Join(", ", actualList)}], expected [{string.Join(", ", expected)}]");
    }
}
