using System.Text.Json;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Network;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Network;

/// <summary>Runs <c>test-vectors/trigger-network.json</c> (T089) against <see cref="WifiMatcher"/>.</summary>
internal static class NetworkVectorRunner
{
    public static string VectorPath => Path.Combine(AppContext.BaseDirectory, "test-vectors", "trigger-network.json");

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

        var configSpec = testCase.GetProperty("config");
        var config = new WifiTriggerConfig(
            configSpec.GetProperty("ssid").GetString(),
            configSpec.TryGetProperty("accessPointIds", out var ids) ? ids.EnumerateArray().Select(x => x.GetString()!).ToList() : null,
            configSpec.TryGetProperty("graceSeconds", out var grace) ? TimeSpan.FromSeconds(grace.GetInt64()) : null);

        var state = WifiMatchState.Initial;
        WifiObservation last = new WifiObservation.Unavailable(WifiUnavailableCause.ObservationLost);
        var now = TimeSpan.FromSeconds(1000);
        var index = 0;

        foreach (var step in testCase.GetProperty("steps").EnumerateArray())
        {
            var op = step.GetProperty("op").GetString();
            var where = $"{caseId} step {index++} ({op})";
            switch (op)
            {
                case "advance":
                    now += TimeSpan.FromSeconds(step.GetProperty("seconds").GetInt64());
                    break;
                case "observe":
                    last = ParseObservation(step.GetProperty("observation"));
                    Check(where, step.GetProperty("expect"));
                    break;
                case "evaluate":
                    Check(where, step.GetProperty("expect"));
                    break;
                default:
                    throw new InvalidOperationException($"{where}: unknown op.");
            }
        }

        void Check(string where, JsonElement expect)
        {
            var result = WifiMatcher.Evaluate(config, state, last, now);
            state = result.State;

            var expectedState = Enum.Parse<ActivationState>(expect.GetProperty("state").GetString()!, ignoreCase: true);
            var expectedReason = Enum.Parse<ActivationReasonCode>(expect.GetProperty("reason").GetString()!, ignoreCase: true);
            Assert.True(result.Activation == expectedState, $"{where}: state {result.Activation}, expected {expectedState}");
            Assert.True(result.Reason == expectedReason, $"{where}: reason {result.Reason}, expected {expectedReason}");
            Assert.True(expect.GetProperty("occurrence").GetString() == result.OccurrenceId, $"{where}: occurrence {result.OccurrenceId}");
            if (expect.TryGetProperty("graceRemainingSeconds", out var remaining))
            {
                Assert.True(
                    result.GraceRemaining == TimeSpan.FromSeconds(remaining.GetInt64()),
                    $"{where}: grace remaining {result.GraceRemaining}, expected {remaining.GetInt64()} s");
            }
            else
            {
                Assert.True(result.GraceRemaining is null, $"{where}: unexpected grace {result.GraceRemaining}");
            }
        }
    }

    private static WifiObservation ParseObservation(JsonElement element)
    {
        switch (element.GetProperty("kind").GetString())
        {
            case "connected":
                return new WifiObservation.Connected(
                    element.GetProperty("ssid").GetString(),
                    element.TryGetProperty("accessPointId", out var ap) ? ap.GetString() : null);
            case "notConnected":
                return new WifiObservation.NotConnected(element.TryGetProperty("transport", out var transport)
                    ? Enum.Parse<NonWifiTransport>(transport.GetString()!, ignoreCase: true)
                    : NonWifiTransport.Disconnected);
            case "unavailable":
                return new WifiObservation.Unavailable(Enum.Parse<WifiUnavailableCause>(element.GetProperty("cause").GetString()!, ignoreCase: true));
            default:
                throw new InvalidOperationException("Unknown observation kind.");
        }
    }
}
