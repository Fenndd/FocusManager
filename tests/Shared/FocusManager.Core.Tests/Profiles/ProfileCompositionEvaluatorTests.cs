using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Rules;
using Xunit;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>Cases that are about the evaluator's contract rather than shared identifiers.</summary>
public sealed class ProfileCompositionEvaluatorTests
{
    private static readonly ProfileCompositionEvaluator Windows = new(PathRules.Windows);

    private static ProfileRules Rules(string id, ProfileMode mode, string[]? apps = null, string[]? sites = null, ProfileFolderRule[]? folders = null) =>
        new() { ProfileId = id, Mode = mode, Applications = apps ?? [], Websites = sites ?? [], Folders = folders ?? [] };

    [Fact]
    public void SingleAllowlist_GivesTheSameResultsAsTheExistingRuleEvaluator()
    {
        var config = new WhitelistConfig
        {
            AllowedApps = [new AllowedApp("a", "C:\\Tools\\a.exe")],
            AllowedSites = [new AllowedSite("d", "docs.example.com")],
            AllowedFolders = [new AllowedFolder("s", "C:\\Study", true), new AllowedFolder("r", "C:\\", false)]
        };
        var profile = Rules(
            "study",
            ProfileMode.Allowlist,
            ["C:\\Tools\\a.exe"],
            ["docs.example.com"],
            [new ProfileFolderRule("C:\\Study", true), new ProfileFolderRule("C:\\", false)]);
        var legacy = new RuleEvaluator(PathRules.Windows);

        foreach (var app in new[] { "C:\\Tools\\a.exe", "c:/tools/A.EXE", "C:\\Tools\\b.exe", "a.exe", "" })
        {
            Assert.Equal(legacy.EvaluateApplicationStart(app, config).IsAllowed, Windows.EvaluateApplicationStart(app, [profile]).IsAllowed);
        }

        foreach (var site in new[] { "docs.example.com", "https://x.docs.example.com/a", "news.example.net", "" })
        {
            Assert.Equal(legacy.EvaluateSiteOpen(site, config).IsAllowed, Windows.EvaluateSiteOpen(site, [profile]).IsAllowed);
        }

        foreach (var folder in new[] { "C:\\Study", "C:\\Study\\Math", "C:\\", "C:\\Games", "D:\\Study", "" })
        {
            Assert.Equal(legacy.EvaluateFolderOpen(folder, config).IsAllowed, Windows.EvaluateFolderOpen(folder, [profile]).IsAllowed);
        }
    }

    [Fact]
    public void ProfilesAreConsideredInAnyOrder()
    {
        var allow = Rules("allow", ProfileMode.Allowlist, sites: ["docs.example.com", "wiki.example.com"]);
        var block = Rules("block", ProfileMode.Blocklist, sites: ["wiki.example.com"]);

        Assert.False(Windows.EvaluateSiteOpen("wiki.example.com", [allow, block]).IsAllowed);
        Assert.False(Windows.EvaluateSiteOpen("wiki.example.com", [block, allow]).IsAllowed);
        Assert.True(Windows.EvaluateSiteOpen("docs.example.com", [block, allow]).IsAllowed);
    }

    [Fact]
    public void ProtectedSystemComponent_IsAllowedForAnyIdentityForm_AndNeverWidensOtherApplications()
    {
        var essentials = new EssentialExceptions { ProtectedSystemComponents = ["C:\\Windows\\System32\\winlogon.exe"] };
        var block = Rules("block", ProfileMode.Blocklist, ["C:\\Windows\\System32\\winlogon.exe"]);
        var allow = Rules("allow", ProfileMode.Allowlist, ["C:\\Tools\\a.exe"]);

        Assert.True(Windows.EvaluateApplicationStart("C:\\Windows\\System32\\winlogon.exe", [allow, block], essentials).IsAllowed);
        Assert.False(Windows.EvaluateApplicationStart("C:\\Windows\\System32\\winlogon.exe", [allow, block]).IsAllowed);
        Assert.False(Windows.EvaluateApplicationStart("C:\\Windows\\System32\\other.exe", [allow], essentials).IsAllowed);
    }

    [Fact]
    public void EmptyIdentity_IsDeniedByAnAllowlist_AndNotBlockedByABlocklist()
    {
        var allow = Rules("allow", ProfileMode.Allowlist, ["C:\\Tools\\a.exe"]);
        var block = Rules("block", ProfileMode.Blocklist, ["C:\\Tools\\a.exe"]);

        Assert.False(Windows.EvaluateApplicationStart("", [allow]).IsAllowed);
        Assert.True(Windows.EvaluateApplicationStart("", [block]).IsAllowed);
    }

    [Fact]
    public void RestrictsWebsites_IsFalseWithoutProfilesAndTrueForAnyNonemptyWebsiteList()
    {
        Assert.False(ProfileCompositionEvaluator.RestrictsWebsites([]));
        Assert.False(ProfileCompositionEvaluator.RestrictsWebsites([Rules("a", ProfileMode.Allowlist, ["C:\\a.exe"])]));
        Assert.True(ProfileCompositionEvaluator.RestrictsWebsites([Rules("a", ProfileMode.Allowlist, sites: ["docs.example.com"])]));
        Assert.True(ProfileCompositionEvaluator.RestrictsWebsites([Rules("a", ProfileMode.Blocklist, sites: ["video.example.com"])]));
    }

    [Fact]
    public void UnixStyle_HasNoImplicitRootException()
    {
        var unix = new ProfileCompositionEvaluator(PathRules.Unix);
        var profile = Rules("p", ProfileMode.Allowlist, folders: [new ProfileFolderRule("/home/s/study", true)]);

        Assert.False(unix.EvaluateFolderOpen("/", [profile]).IsAllowed);
        Assert.True(unix.EvaluateFolderOpen("/home/s/study/x", [profile]).IsAllowed);
    }
}
