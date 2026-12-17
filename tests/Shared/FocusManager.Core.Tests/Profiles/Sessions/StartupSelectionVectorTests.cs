using System.Text.Json;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Profiles.Sessions;
using Xunit;

namespace FocusManager.Core.Tests.Profiles.Sessions;

/// <summary>Runs <c>test-vectors/startup-selection.json</c> (PRF-007, T130/T153).</summary>
public sealed class StartupSelectionVectorTests
{
    private const string Suite = "startup-selection";

    public static TheoryData<string> CaseIds()
    {
        var data = new TheoryData<string>();
        foreach (var item in Cases().EnumerateArray())
        {
            data.Add(item.GetProperty("id").GetString()!);
        }

        return data;
    }

    private static JsonElement Cases() => VectorFile.Load(VectorFile.DefaultPath("startup-selection.json"), Suite).GetProperty("cases");

    [Theory]
    [MemberData(nameof(CaseIds))]
    public async Task Case_Passes(string caseId)
    {
        var item = Cases().EnumerateArray().Single(x => x.GetProperty("id").GetString() == caseId);
        var profiles = item.GetProperty("profiles").EnumerateArray()
            .Select(x => new VectorProfile(x.GetProperty("id").GetString()!, ProfileMode.Allowlist)
                .Build(ProfilePlatform.Windows, deleted: x.TryGetProperty("deleted", out var d) && d.GetBoolean()))
            .ToList();

        switch (item.GetProperty("kind").GetString())
        {
            case "resolve":
                var selection = ReadSelection(item.GetProperty("selection"));
                var resolution = StartupSelectionResolver.Resolve(selection, profiles);
                Assert.Equal(Strings(item, "expectedStart"), resolution.ProfileIdsToStart);
                Assert.Equal(Strings(item, "expectedSkipped"), resolution.SkippedProfileIds);
                break;

            case "lastUsed":
                var store = new InMemoryProfileStore();
                foreach (var profile in profiles)
                {
                    await store.SaveProfileAsync(profile);
                }

                var selectionStore = new InMemorySelectionStore();
                var clock = new FixedClock(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
                var nextSessionId = 0;
                var service = new ActiveSessionService(store, new InMemorySessionStore(), selectionStore,
                    clock, () => $"session-{++nextSessionId:D4}");
                foreach (var step in item.GetProperty("steps").EnumerateArray())
                {
                    clock.Advance(TimeSpan.FromSeconds(1));
                    switch (step.GetProperty("op").GetString())
                    {
                        case "manualStart":
                            await service.StartAsync(Strings(step, "profiles"), SessionTriggerKind.Manual);
                            break;

                        case "autoStart":
                            await service.StartAsync(Strings(step, "profiles"), SessionTriggerKind.AutoStart);
                            break;

                        case "end":
                            var id = step.GetProperty("profile").GetString();
                            var session = Assert.Single(await service.ListSessionsAsync(), x => x.ProfileId == id);
                            Assert.Equal(SessionEndStatus.Ended, (await service.EndSessionAsync(session.SessionId)).Status);
                            break;

                        default:
                            throw new InvalidDataException($"Unknown last-used step operation in '{caseId}'.");
                    }

                    Assert.Equal(Strings(step, "expectedLastUsed"), selectionStore.Selection.LastUsedProfileIds);
                }
                break;

            default:
                throw new InvalidDataException($"Unknown startup-selection case kind in '{caseId}'.");
        }
    }

    private static StartupProfileSelection ReadSelection(JsonElement element) => new()
    {
        AutoStartBlockingOnLaunch = element.GetProperty("autoStartBlockingOnLaunch").GetBoolean(),
        SelectionMode = element.GetProperty("selectionMode").GetString() switch
        {
            "lastUsed" => StartupSelectionMode.LastUsed,
            "explicit" => StartupSelectionMode.Explicit,
            var other => throw new InvalidDataException($"Unknown selection mode '{other}'.")
        },
        ExplicitProfileIds = Strings(element, "explicitProfileIds"),
        LastUsedProfileIds = Strings(element, "lastUsedProfileIds")
    };

    private static string[] Strings(JsonElement element, string property) =>
        [.. element.GetProperty(property).EnumerateArray().Select(x => x.GetString()!)];
}
