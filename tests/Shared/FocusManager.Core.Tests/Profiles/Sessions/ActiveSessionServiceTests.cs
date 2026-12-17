using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Profiles.Sessions;
using FocusManager.Core.Rules;
using Xunit;

namespace FocusManager.Core.Tests.Profiles.Sessions;

/// <summary>
/// The shared session set (T130): independent sessions per profile, the effective result after ending one,
/// start validation, the edit guard, restart state and the startup selection, with in-memory stores.
/// </summary>
public sealed class ActiveSessionServiceTests
{
    private static readonly ProfileCompositionEvaluator Evaluator = new(PathRules.Windows);

    private readonly InMemoryProfileStore _profiles = new();
    private readonly InMemorySessionStore _sessions = new();
    private readonly InMemorySelectionStore _selection = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
    private int _nextId;

    private ActiveSessionService CreateService() =>
        new(_profiles, _sessions, _selection, _clock, () => $"session-{++_nextId}");

    private Task AddProfileAsync(VectorProfile profile, bool deleted = false) =>
        _profiles.SaveProfileAsync(profile.Build(ProfilePlatform.Windows, deleted: deleted));

    private static readonly VectorProfile Study = new("study", ProfileMode.Allowlist, Applications: ["C:\\Tools\\editor.exe"], Websites: ["docs.example.com"]);
    private static readonly VectorProfile Sleep = new("sleep", ProfileMode.Blocklist, Websites: ["video.example.com"]);

    private async Task<IReadOnlyList<ProfileRules>> ActiveRulesAsync(ActiveSessionService service)
    {
        var rules = await service.GetActiveProfileRulesAsync(ProfilePlatform.Windows);
        Assert.Empty(rules.UnavailableProfileIds);
        return rules.Profiles;
    }

    [Fact]
    public async Task EndingOneOfTwoSessions_LeavesOnlyTheRemainingProfileInTheEffectiveResult()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var service = CreateService();

        var study = await service.StartAsync("study", SessionTriggerKind.Manual);
        var sleep = await service.StartAsync("sleep", SessionTriggerKind.Manual);
        Assert.Equal(SessionStartStatus.Started, study.Status);
        Assert.Equal(SessionStartStatus.Started, sleep.Status);
        Assert.NotEqual(study.Session!.SessionId, sleep.Session!.SessionId);

        var both = await ActiveRulesAsync(service);
        Assert.False(Evaluator.EvaluateSiteOpen("video.example.com", both).IsAllowed);
        Assert.False(Evaluator.EvaluateSiteOpen("other.example.com", both).IsAllowed);
        Assert.True(Evaluator.EvaluateSiteOpen("docs.example.com", both).IsAllowed);

        var ended = await service.EndSessionAsync(study.Session.SessionId);

        Assert.Equal(SessionEndStatus.Ended, ended.Status);
        Assert.Equal("study", ended.Session!.ProfileId);
        var remaining = await ActiveRulesAsync(service);
        Assert.Equal(["sleep"], remaining.Select(x => x.ProfileId));
        Assert.True(Evaluator.EvaluateSiteOpen("other.example.com", remaining).IsAllowed);
        Assert.False(Evaluator.EvaluateSiteOpen("video.example.com", remaining).IsAllowed);
        Assert.Equal(["sleep"], await service.GetActiveProfileIdsAsync());
    }

    [Fact]
    public async Task EndingTheLastSession_RestrictsNothing()
    {
        await AddProfileAsync(Study);
        var service = CreateService();
        var started = await service.StartAsync("study", SessionTriggerKind.Manual);

        await service.EndSessionAsync(started.Session!.SessionId);

        var rules = await ActiveRulesAsync(service);
        Assert.Empty(rules);
        Assert.True(Evaluator.EvaluateSiteOpen("anything.example.com", rules).IsAllowed);
        Assert.Empty(await service.ListSessionsAsync());
    }

    [Fact]
    public async Task EndingAnUnknownSession_ChangesNothing()
    {
        await AddProfileAsync(Study);
        var service = CreateService();
        await service.StartAsync("study", SessionTriggerKind.Manual);

        var result = await service.EndSessionAsync("missing");

        Assert.Equal(SessionEndStatus.NotFound, result.Status);
        Assert.Null(result.Session);
        Assert.Equal(["study"], await service.GetActiveProfileIdsAsync());
    }

    [Fact]
    public async Task StartingAnAlreadyActiveProfile_ReportsTheExistingSession_AndAddsNone()
    {
        await AddProfileAsync(Study);
        var service = CreateService();
        var first = await service.StartAsync("study", SessionTriggerKind.Manual);
        _clock.Advance(TimeSpan.FromMinutes(5));

        var again = await service.StartAsync("study", SessionTriggerKind.AutoStart);

        Assert.Equal(SessionStartStatus.AlreadyActive, again.Status);
        Assert.Equal(first.Session, again.Session);
        Assert.True(again.IsActive);
        var sessions = await service.ListSessionsAsync();
        Assert.Single(sessions);
        Assert.Equal(SessionTriggerKind.Manual, sessions[0].TriggerKind);
        Assert.Single(await ActiveRulesAsync(service));
    }

    [Fact]
    public async Task EveryStartedSession_RecordsProfileTriggerAndUtcStartTime()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var service = CreateService();

        var manual = await service.StartAsync("study", SessionTriggerKind.Manual);
        _clock.Advance(TimeSpan.FromMinutes(3));
        var auto = await service.StartAsync("sleep", SessionTriggerKind.AutoStart);

        Assert.Equal(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero), manual.Session!.StartedAtUtc);
        Assert.Equal(TimeSpan.Zero, manual.Session.StartedAtUtc.Offset);
        Assert.Equal(SessionTriggerKind.AutoStart, auto.Session!.TriggerKind);
        Assert.Null(manual.Session.PlannedEndAtUtc);
        Assert.Equal(["study", "sleep"], (await service.ListSessionsAsync()).Select(x => x.ProfileId));
    }

    [Fact]
    public async Task StartingMissingTombstonedOrInvalidProfiles_IsRejected_AndStoresNothing()
    {
        await AddProfileAsync(Study, deleted: true);
        var service = CreateService();

        Assert.Equal(SessionStartStatus.ProfileNotFound, (await service.StartAsync("missing", SessionTriggerKind.Manual)).Status);
        Assert.Equal(SessionStartStatus.ProfileDeleted, (await service.StartAsync("study", SessionTriggerKind.Manual)).Status);
        Assert.Equal(SessionStartStatus.ProfileNotFound, (await service.StartAsync("", SessionTriggerKind.Manual)).Status);
        Assert.Equal(SessionStartStatus.ProfileNotFound, (await service.StartAsync(new string('x', 129), SessionTriggerKind.Manual)).Status);

        Assert.Empty(await service.ListSessionsAsync());
        Assert.Equal(StartupProfileSelection.Default, _selection.Selection);
    }

    [Theory]
    [InlineData(SessionTriggerKind.Schedule)]
    [InlineData(SessionTriggerKind.TimeLimit)]
    [InlineData(SessionTriggerKind.LaunchLimit)]
    [InlineData(SessionTriggerKind.NetworkOrLocation)]
    public async Task OtherTriggerKinds_AreNotStartedHere(SessionTriggerKind kind)
    {
        await AddProfileAsync(Study);
        var service = CreateService();

        var result = await service.StartAsync("study", kind);

        Assert.Equal(SessionStartStatus.UnsupportedTrigger, result.Status);
        Assert.Empty(await service.ListSessionsAsync());
    }

    [Fact]
    public async Task Guard_RejectsEditsWhileAnySessionIsActive_AndAcceptsThemAfterTheLastEnds()
    {
        await AddProfileAsync(Study);
        var service = CreateService();
        var started = await service.StartAsync("study", SessionTriggerKind.Manual);
        var edited = (Study with { Websites = ["docs.example.com", "wiki.example.com"] }).Build(ProfilePlatform.Windows, revision: 2);

        var rejected = await service.SaveProfileAsync(edited);

        Assert.Equal(ProfileWriteStatus.RejectedActiveProfile, rejected.Status);
        Assert.Equal(1, _profiles.Get("study").Revision);

        await service.EndSessionAsync(started.Session!.SessionId);
        var accepted = await service.SaveProfileAsync(edited);

        Assert.True(accepted.IsSaved);
        Assert.Equal(2, _profiles.Get("study").Revision);
    }

    [Fact]
    public async Task Guard_AllowsEditsOfProfilesWithoutSessions()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var service = CreateService();
        await service.StartAsync("study", SessionTriggerKind.Manual);

        var result = await service.SaveProfileAsync((Sleep with { Websites = ["news.example.com"] }).Build(ProfilePlatform.Windows, revision: 2));

        Assert.True(result.IsSaved);
    }

    [Fact]
    public async Task SessionsSurviveANewServiceOverTheSameStores()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var first = CreateService();
        await first.StartAsync("study", SessionTriggerKind.Manual);
        var sleep = await first.StartAsync("sleep", SessionTriggerKind.Manual);
        await first.EndSessionAsync(sleep.Session!.SessionId);

        var restarted = CreateService();

        Assert.Equal(["study"], await restarted.GetActiveProfileIdsAsync());
        Assert.Equal(SessionStartStatus.AlreadyActive, (await restarted.StartAsync("study", SessionTriggerKind.AutoStart)).Status);
    }

    [Fact]
    public async Task UnreadableSessionRows_AreReported_AndNeverHidden()
    {
        await AddProfileAsync(Study);
        _sessions.Unreadable.Add("damaged");
        var service = CreateService();
        await service.StartAsync("study", SessionTriggerKind.Manual);

        var snapshot = await service.GetSnapshotAsync();

        Assert.Equal(["damaged"], snapshot.UnreadableSessionIds);
        Assert.Equal(["study"], snapshot.ActiveProfileIds);
        Assert.Equal(SessionEndStatus.Ended, (await service.EndSessionAsync("damaged")).Status);
        Assert.Empty((await service.GetSnapshotAsync()).UnreadableSessionIds);
    }

    [Fact]
    public async Task ActiveProfileWithoutUsableDocument_IsReportedUnavailable_NotSilentlyDropped()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var service = CreateService();
        await service.StartAsync("study", SessionTriggerKind.Manual);
        await service.StartAsync("sleep", SessionTriggerKind.Manual);
        await _profiles.SaveProfileAsync(Sleep.Build(ProfilePlatform.Windows, revision: 2, deleted: true));

        var rules = await service.GetActiveProfileRulesAsync(ProfilePlatform.Windows);

        Assert.Equal(["study"], rules.Profiles.Select(x => x.ProfileId));
        Assert.Equal(["sleep"], rules.UnavailableProfileIds);
    }

    [Fact]
    public async Task LastUsed_TracksAllActiveManualProfilesAndDropsTheEndedOnes()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var service = CreateService();

        var study = await service.StartAsync("study", SessionTriggerKind.Manual);
        var sleep = await service.StartAsync("sleep", SessionTriggerKind.Manual);
        Assert.Equal(["study", "sleep"], _selection.Selection.LastUsedProfileIds);

        await service.EndSessionAsync(sleep.Session!.SessionId);
        Assert.Equal(["study"], _selection.Selection.LastUsedProfileIds);

        await service.StartAsync("missing", SessionTriggerKind.Manual);
        Assert.Equal(["study"], _selection.Selection.LastUsedProfileIds);

        await service.EndSessionAsync(study.Session!.SessionId);
        Assert.Empty(_selection.Selection.LastUsedProfileIds);
    }

    [Fact]
    public async Task AutoStart_DoesNotChangeTheLastUsedProfiles()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        _selection.Selection = new StartupProfileSelection { LastUsedProfileIds = ["study"] };
        var service = CreateService();

        await service.StartAsync("sleep", SessionTriggerKind.AutoStart);

        Assert.Equal(["study"], _selection.Selection.LastUsedProfileIds);
    }

    [Fact]
    public async Task StartupSelection_Off_StartsNothing()
    {
        await AddProfileAsync(Study);
        _selection.Selection = new StartupProfileSelection { LastUsedProfileIds = ["study"] };
        var service = CreateService();

        var result = await service.StartFromStartupSelectionAsync();

        Assert.Equal(StartupResolutionReason.Disabled, result.Resolution.Reason);
        Assert.Empty(result.Starts);
        Assert.Empty(await service.ListSessionsAsync());
    }

    [Fact]
    public async Task StartupSelection_LastUsed_NeverRevivesAnEndedProfileFromAStaleSnapshot()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var service = CreateService();
        var study = await service.StartAsync("study", SessionTriggerKind.Manual);
        await service.StartAsync("sleep", SessionTriggerKind.AutoStart);
        await service.EndSessionAsync(study.Session!.SessionId);
        var stale = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            LastUsedProfileIds = ["study", "sleep"]
        };
        _selection.Selection = stale;

        var result = await CreateService().StartFromStartupSelectionAsync();

        Assert.Equal(StartupResolutionReason.Selected, result.Resolution.Reason);
        Assert.Empty(result.Resolution.ProfileIdsToStart);
        Assert.Empty(result.Starts);
        Assert.Equal(SessionTriggerKind.AutoStart, Assert.Single(await service.ListSessionsAsync()).TriggerKind);
        Assert.Equal(stale, _selection.Selection);
    }

    [Fact]
    public async Task StartupSelection_NeverEndsOrReplacesARecoveredSession()
    {
        await AddProfileAsync(Study);
        await AddProfileAsync(Sleep);
        var service = CreateService();
        var recovered = await service.StartAsync("study", SessionTriggerKind.Manual);
        _selection.Selection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.Explicit,
            ExplicitProfileIds = ["study", "sleep"]
        };

        var restarted = CreateService();
        var result = await restarted.StartFromStartupSelectionAsync();

        Assert.Equal([SessionStartStatus.AlreadyActive, SessionStartStatus.Started], result.Starts.Select(x => x.Status));
        var sessions = await restarted.ListSessionsAsync();
        Assert.Equal(2, sessions.Count);
        Assert.Contains(recovered.Session, sessions);
    }
}
