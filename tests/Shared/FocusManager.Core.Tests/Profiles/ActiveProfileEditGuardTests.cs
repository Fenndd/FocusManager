using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using Xunit;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>SM-005 and owner decision B1: every active profile is read-only at every protection level.</summary>
public sealed class ActiveProfileEditGuardTests
{
    public static TheoryData<string> Levels()
    {
        var data = new TheoryData<string>();
        foreach (var level in VectorProfile.ProtectionLevels)
        {
            data.Add(level);
        }

        return data;
    }

    private static VectorProfile Study(string level) =>
        new("study", ProfileMode.Allowlist, level, Websites: ["docs.example.com"], Applications: ["C:\\Tools\\editor.exe"]);

    private static async Task<(InMemoryProfileStore Store, ActiveProfileEditGuard Guard, StoredProfile Original)> ArrangeAsync(string level)
    {
        var store = new InMemoryProfileStore();
        var original = Study(level).Build(ProfilePlatform.Windows, revision: 3);
        await store.SaveProfileAsync(original);
        return (store, new ActiveProfileEditGuard(store), original);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Save_OfActiveProfile_IsRejected_AndLeavesDocumentAndRevisionUnchanged(string level)
    {
        var (store, guard, original) = await ArrangeAsync(level);
        var edited = (Study(level) with { Websites = ["docs.example.com", "wiki.example.com"] }).Build(ProfilePlatform.Windows, revision: 4);

        var result = await guard.SaveProfileAsync(edited, ["study"]);

        Assert.Equal(ProfileWriteStatus.RejectedActiveProfile, result.Status);
        Assert.False(result.IsSaved);
        Assert.Equal("study", result.ProfileId);
        var stored = await store.GetProfileAsync("study");
        Assert.Same(original, stored);
        Assert.Equal(original.DocumentJson, stored!.DocumentJson);
        Assert.Equal(3, stored.Revision);
        Assert.Equal(1, store.SaveCount);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Tombstone_OfActiveProfile_IsRejected_AndLeavesDocumentAndRevisionUnchanged(string level)
    {
        var (store, guard, original) = await ArrangeAsync(level);
        var tombstone = Study(level).Build(ProfilePlatform.Windows, revision: 4, deleted: true);
        Assert.True(tombstone.Deleted);

        var result = await guard.SaveProfileAsync(tombstone, ["study"]);

        Assert.Equal(ProfileWriteStatus.RejectedActiveProfile, result.Status);
        var stored = await store.GetProfileAsync("study");
        Assert.Same(original, stored);
        Assert.False(stored!.Deleted);
        Assert.Equal(3, stored.Revision);
        Assert.Equal(1, store.SaveCount);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Replacement_OfActiveProfile_WithSameRevisionOrOlder_IsRejected(string level)
    {
        var (store, guard, original) = await ArrangeAsync(level);
        var replacement = (Study(level) with { Mode = ProfileMode.Blocklist }).Build(ProfilePlatform.Windows, revision: 9, name: "Replaced remotely");

        var result = await guard.SaveProfileAsync(replacement, ["other", "study"]);

        Assert.False(result.IsSaved);
        Assert.Same(original, await store.GetProfileAsync("study"));
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Save_AfterTheProfileLeavesTheActiveSet_IsAccepted(string level)
    {
        var (store, guard, _) = await ArrangeAsync(level);
        var edited = (Study(level) with { Websites = ["docs.example.com", "wiki.example.com"] }).Build(ProfilePlatform.Windows, revision: 4);

        var result = await guard.SaveProfileAsync(edited, ["other"]);

        Assert.Equal(ProfileWriteStatus.Saved, result.Status);
        Assert.True(result.IsSaved);
        Assert.Same(edited, await store.GetProfileAsync("study"));
        Assert.Equal(4, store.Get("study").Revision);

        var tombstone = Study(level).Build(ProfilePlatform.Windows, revision: 5, deleted: true);
        Assert.True((await guard.SaveProfileAsync(tombstone, [])).IsSaved);
        Assert.True(store.Get("study").Deleted);
    }

    [Fact]
    public async Task Save_OfInactiveProfile_NextToAnActiveOne_WritesNormally()
    {
        var (store, guard, original) = await ArrangeAsync("strict");
        var other = new VectorProfile("other", ProfileMode.Blocklist, Websites: ["video.example.com"]).Build(ProfilePlatform.Windows);

        var result = await guard.SaveProfileAsync(other, ["study"]);

        Assert.True(result.IsSaved);
        Assert.Same(other, await store.GetProfileAsync("other"));
        Assert.Same(original, await store.GetProfileAsync("study"));
    }

    [Fact]
    public async Task ProfileIds_AreComparedExactly()
    {
        var store = new InMemoryProfileStore();
        var guard = new ActiveProfileEditGuard(store);
        var upper = new VectorProfile("Study", ProfileMode.Allowlist).Build(ProfilePlatform.Windows);

        Assert.True((await guard.SaveProfileAsync(upper, ["study"])).IsSaved);
        Assert.False((await guard.SaveProfileAsync(upper, ["Study"])).IsSaved);
        Assert.True(ActiveProfileEditGuard.IsActive("study", ["study"]));
        Assert.False(ActiveProfileEditGuard.IsActive("study", ["Study"]));
    }
}
