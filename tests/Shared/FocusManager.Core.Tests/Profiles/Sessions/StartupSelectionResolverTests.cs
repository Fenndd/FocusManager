using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Profiles.Sessions;
using Xunit;

namespace FocusManager.Core.Tests.Profiles.Sessions;

/// <summary>PRF-007 resolution and the stored-state helpers of the session set (T130).</summary>
public sealed class StartupSelectionResolverTests
{
    private static StoredProfile Profile(string id, bool deleted = false) =>
        new VectorProfile(id, ProfileMode.Allowlist).Build(ProfilePlatform.Windows, deleted: deleted);

    private static readonly StoredProfile[] Profiles = [Profile("a"), Profile("b"), Profile("c"), Profile("gone", deleted: true)];

    [Fact]
    public void DefaultSelection_IsOffAndStartsNothingEvenWithListsFilled()
    {
        Assert.False(StartupProfileSelection.Default.AutoStartBlockingOnLaunch);
        Assert.Equal(StartupSelectionMode.LastUsed, StartupProfileSelection.Default.SelectionMode);

        var selection = new StartupProfileSelection { ExplicitProfileIds = ["a"], LastUsedProfileIds = ["b"] };
        var resolution = StartupSelectionResolver.Resolve(selection, Profiles);

        Assert.Equal(StartupResolutionReason.Disabled, resolution.Reason);
        Assert.Empty(resolution.ProfileIdsToStart);
        Assert.Empty(resolution.SkippedProfileIds);
    }

    [Fact]
    public void LastUsed_UsesTheLastUsedList_AndIgnoresTheExplicitOne()
    {
        var selection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.LastUsed,
            ExplicitProfileIds = ["c"],
            LastUsedProfileIds = ["b", "a"]
        };

        var resolution = StartupSelectionResolver.Resolve(selection, Profiles);

        Assert.Equal(StartupResolutionReason.Selected, resolution.Reason);
        Assert.Equal(["b", "a"], resolution.ProfileIdsToStart);
    }

    [Fact]
    public void Explicit_UsesTheExplicitList_AndIgnoresTheLastUsedOne()
    {
        var selection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.Explicit,
            ExplicitProfileIds = ["c", "a"],
            LastUsedProfileIds = ["b"]
        };

        Assert.Equal(["c", "a"], StartupSelectionResolver.Resolve(selection, Profiles).ProfileIdsToStart);
    }

    [Theory]
    [InlineData(StartupSelectionMode.LastUsed)]
    [InlineData(StartupSelectionMode.Explicit)]
    public void MissingAndDeletedProfiles_AreSkipped_AndTheRestAreStarted(StartupSelectionMode mode)
    {
        var ids = new[] { "missing", "a", "gone", "b" };
        var selection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = mode,
            ExplicitProfileIds = mode == StartupSelectionMode.Explicit ? ids : [],
            LastUsedProfileIds = mode == StartupSelectionMode.LastUsed ? ids : []
        };

        var resolution = StartupSelectionResolver.Resolve(selection, Profiles);

        Assert.Equal(["a", "b"], resolution.ProfileIdsToStart);
        Assert.Equal(["missing", "gone"], resolution.SkippedProfileIds);
    }

    [Fact]
    public void EmptyOrFullyStaleSelection_StartsNothing()
    {
        var selection = new StartupProfileSelection { AutoStartBlockingOnLaunch = true, LastUsedProfileIds = ["gone"] };

        var resolution = StartupSelectionResolver.Resolve(selection, Profiles);

        Assert.Equal(StartupResolutionReason.Selected, resolution.Reason);
        Assert.Empty(resolution.ProfileIdsToStart);
        Assert.Equal(["gone"], resolution.SkippedProfileIds);
        Assert.Empty(StartupSelectionResolver.Resolve(selection with { LastUsedProfileIds = [] }, Profiles).ProfileIdsToStart);
    }

    [Theory]
    [InlineData("a", "a")]
    [InlineData("", "a")]
    public void SelectionWithDuplicateOrInvalidIds_IsNotValid(string first, string second)
    {
        Assert.False(new StartupProfileSelection { ExplicitProfileIds = [first, second] }.IsValid());
        Assert.False(new StartupProfileSelection { LastUsedProfileIds = [first, second] }.IsValid());
        Assert.True(StartupProfileSelection.Default.IsValid());
    }

    [Fact]
    public void Overrides_DefaultToEnabled_AndRemovalAppliesOnlyToItsKey()
    {
        var state = new DefaultExceptionOverrideState(
            [
                new DefaultExceptionOverride("calculator", false),
                new DefaultExceptionOverride("clock", true),
                new DefaultExceptionOverride(DefaultExceptionEntryKeys.WindowsFileExplorer, false)
            ], []);

        Assert.True(state.IsEnabled("file-explorer"));
        Assert.False(state.IsEnabled("calculator"));
        Assert.True(state.IsEnabled("clock"));
        Assert.Equal(["file-explorer", "clock"], state.EnabledKeys(["file-explorer", "calculator", "clock"]));
        Assert.Equal(["calculator"], DefaultExceptionOverrideState.Empty.EnabledKeys(["calculator"]));
    }

    [Theory]
    [InlineData("file-explorer", true)]
    [InlineData("", false)]
    [InlineData(" lead", false)]
    [InlineData("trail ", false)]
    [InlineData("tab\there", false)]
    public void EntryKeys_AreNonEmptyTrimmedText(string key, bool valid)
    {
        Assert.Equal(valid, DefaultExceptionEntryKeys.IsValid(key));
        Assert.False(DefaultExceptionEntryKeys.IsValid(new string('k', 129)));
    }

    [Fact]
    public void TriggerKinds_RoundTripTheirSchemaNames()
    {
        foreach (var kind in Enum.GetValues<SessionTriggerKind>())
        {
            Assert.True(SessionTriggerKinds.TryParse(kind.ToKey(), out var parsed));
            Assert.Equal(kind, parsed);
        }

        Assert.False(SessionTriggerKinds.TryParse("Manual", out _));
        Assert.False(SessionTriggerKinds.TryParse(null, out _));
    }
}
