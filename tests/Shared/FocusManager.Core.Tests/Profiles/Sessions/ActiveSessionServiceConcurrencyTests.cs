using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Profiles.Sessions;
using Xunit;

namespace FocusManager.Core.Tests.Profiles.Sessions;

/// <summary>
/// T130: on one service instance a start and a profile write cannot interleave. A stub profile store pauses
/// between the check and the write; the two outcomes "session started" and "profile tombstoned" never both succeed.
/// </summary>
public sealed class ActiveSessionServiceConcurrencyTests
{
    private static readonly VectorProfile Study = new("study", ProfileMode.Allowlist, Websites: ["docs.example.com"]);

    private static StoredProfile Tombstone() => Study.Build(ProfilePlatform.Windows, revision: 2, deleted: true);

    [Fact]
    public async Task StartPausedAfterItsProfileCheck_BlocksATombstoneUntilTheSessionExists_ThenTheGuardRejectsIt()
    {
        var profiles = new PausingProfileStore { PauseOnGet = true };
        await profiles.SaveProfileAsync(Study.Build(ProfilePlatform.Windows));
        var sessions = new InMemorySessionStore();
        var service = new ActiveSessionService(profiles, sessions, new InMemorySelectionStore());

        var start = service.StartAsync("study", SessionTriggerKind.Manual);
        await profiles.GetEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var save = service.SaveProfileAsync(Tombstone());
        await Task.Delay(100);
        Assert.False(save.IsCompleted);
        Assert.Equal(1, profiles.SaveCount);

        profiles.ReleaseGet.SetResult();
        var started = await start.WaitAsync(TimeSpan.FromSeconds(10));
        var saved = await save.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(SessionStartStatus.Started, started.Status);
        Assert.Equal(ProfileWriteStatus.RejectedActiveProfile, saved.Status);
        Assert.False((await profiles.GetProfileAsync("study"))!.Deleted);
        Assert.Single(sessions.Rows);
    }

    [Fact]
    public async Task TombstoneWritePaused_BlocksAStart_WhichThenReportsTheProfileDeleted()
    {
        var profiles = new PausingProfileStore { PauseOnSave = true };
        await profiles.SaveProfileAsync(Study.Build(ProfilePlatform.Windows));
        profiles.ReleaseSave = new TaskCompletionSource();
        var sessions = new InMemorySessionStore();
        var service = new ActiveSessionService(profiles, sessions, new InMemorySelectionStore());

        var save = service.SaveProfileAsync(Tombstone());
        await profiles.SaveEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var start = service.StartAsync("study", SessionTriggerKind.Manual);
        await Task.Delay(100);
        Assert.False(start.IsCompleted);

        profiles.ReleaseSave.SetResult();
        var saved = await save.WaitAsync(TimeSpan.FromSeconds(10));
        var started = await start.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(saved.IsSaved);
        Assert.Equal(SessionStartStatus.ProfileDeleted, started.Status);
        Assert.Empty(sessions.Rows);
    }

    [Fact]
    public async Task ConcurrentStartsOfOneProfile_OnOneInstance_AddOneSession()
    {
        var profiles = new PausingProfileStore();
        await profiles.SaveProfileAsync(Study.Build(ProfilePlatform.Windows));
        var sessions = new InMemorySessionStore();
        var service = new ActiveSessionService(profiles, sessions, new InMemorySelectionStore());

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.StartAsync("study", SessionTriggerKind.Manual)));

        Assert.Single(results, x => x.Status == SessionStartStatus.Started);
        Assert.Equal(5, results.Count(x => x.Status == SessionStartStatus.AlreadyActive));
        Assert.Single(sessions.Rows);
    }

    private sealed class PausingProfileStore : IProfileStore
    {
        private readonly InMemoryProfileStore _inner = new();

        public bool PauseOnGet { get; init; }

        public bool PauseOnSave { get; init; }

        public TaskCompletionSource GetEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseGet { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource SaveEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseSave { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int SaveCount => _inner.SaveCount;

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<StoredProfile>> ListProfilesAsync(CancellationToken cancellationToken = default) =>
            _inner.ListProfilesAsync(cancellationToken);

        public async Task<StoredProfile?> GetProfileAsync(string profileId, CancellationToken cancellationToken = default)
        {
            // Read first, then pause: the caller keeps acting on what it saw before the pause.
            var profile = await _inner.GetProfileAsync(profileId, cancellationToken);
            if (PauseOnGet && !GetEntered.Task.IsCompleted)
            {
                GetEntered.SetResult();
                await ReleaseGet.Task;
            }

            return profile;
        }

        public async Task SaveProfileAsync(StoredProfile profile, CancellationToken cancellationToken = default)
        {
            // Pause only for the tombstone, not for the setup write.
            if (PauseOnSave && profile.Deleted)
            {
                SaveEntered.SetResult();
                await ReleaseSave.Task;
            }

            await _inner.SaveProfileAsync(profile, cancellationToken);
        }
    }
}
