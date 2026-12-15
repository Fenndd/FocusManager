using FocusManager.Core.Models;
using FocusManager.Core.Profiles;
using FocusManager.Core.Profiles.Composition;
using Xunit;

namespace FocusManager.Core.Tests.Profiles;

public sealed class ProfileRulesReaderTests
{
    private static string ReadExample(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "profile-model", "valid", name));

    [Theory]
    [InlineData(ProfilePlatform.Windows, "C:\\Program Files\\Microsoft VS Code\\Code.exe")]
    [InlineData(ProfilePlatform.Android, "com.ichi2.anki")]
    public void ContractExample_ReadsTheEntriesOfOnePlatformKey(ProfilePlatform platform, string application)
    {
        var profile = ProfileDocumentMapper.FromJson(ReadExample("profile-study-allowlist.json"));

        var rules = ProfileRulesReader.Read(profile, platform);

        Assert.Equal("study", rules.ProfileId);
        Assert.Equal(ProfileMode.Allowlist, rules.Mode);
        Assert.Equal([application], rules.Applications);
        Assert.Equal(["docs.example.com", "wiki.example.com"], rules.Websites);
    }

    [Fact]
    public void ContractExample_ReadsDesktopFoldersButNotOnAndroid()
    {
        var profile = ProfileDocumentMapper.FromJson(ReadExample("profile-study-allowlist.json"));

        var windows = ProfileRulesReader.Read(profile, ProfilePlatform.Windows);
        var linux = ProfileRulesReader.Read(profile, ProfilePlatform.Linux);
        var android = ProfileRulesReader.Read(profile, ProfilePlatform.Android);

        Assert.Equal([new ProfileFolderRule("C:\\Users\\Student\\Documents\\Study", true)], windows.Folders);
        Assert.Empty(linux.Applications);
        Assert.Empty(linux.Folders);
        Assert.Empty(android.Folders);
    }

    [Fact]
    public void OmittedPlatformEntry_GivesEmptyApplicationAndFolderLists_ButKeepsSharedWebsites()
    {
        var profile = new VectorProfile("p", ProfileMode.Blocklist, Websites: ["video.example.com"], Applications: ["C:\\a.exe"])
            .Build(ProfilePlatform.Windows);

        var rules = ProfileRulesReader.Read(profile, ProfilePlatform.Android);

        Assert.Equal(ProfileMode.Blocklist, rules.Mode);
        Assert.Empty(rules.Applications);
        Assert.Equal(["video.example.com"], rules.Websites);
    }

    [Fact]
    public void TombstonedProfile_ContributesNothing()
    {
        var profile = ProfileDocumentMapper.FromJson(ReadExample("profile-tombstoned.json"));
        Assert.True(profile.Deleted);

        foreach (var platform in Enum.GetValues<ProfilePlatform>())
        {
            var rules = ProfileRulesReader.Read(profile, platform);
            Assert.Empty(rules.Applications);
            Assert.Empty(rules.Websites);
            Assert.Empty(rules.Folders);
        }

        var built = new VectorProfile("gone", ProfileMode.Blocklist, Websites: ["video.example.com"])
            .Build(ProfilePlatform.Windows, revision: 2, deleted: true);
        Assert.Empty(ProfileRulesReader.Read(built, ProfilePlatform.Windows).Websites);
    }

    [Theory]
    [InlineData("windows", ProfilePlatform.Windows)]
    [InlineData("linux", ProfilePlatform.Linux)]
    [InlineData("android", ProfilePlatform.Android)]
    public void PlatformKeys_RoundTrip(string key, ProfilePlatform platform)
    {
        Assert.True(ProfilePlatformKeys.TryParse(key, out var parsed));
        Assert.Equal(platform, parsed);
        Assert.Equal(key, platform.ToKey());
    }

    [Theory]
    [InlineData("Windows")]
    [InlineData("ios")]
    [InlineData("")]
    [InlineData(null)]
    public void UnknownPlatformKey_IsNotParsed(string? key)
    {
        Assert.False(ProfilePlatformKeys.TryParse(key, out _));
    }

    [Fact]
    public void MalformedRuleEntry_IsRejected()
    {
        var profile = new VectorProfile("p", ProfileMode.Allowlist, Websites: ["docs.example.com"]).Build(ProfilePlatform.Windows);
        var broken = profile with { DocumentJson = profile.DocumentJson.Replace("\"hostPattern\"", "\"host\"", StringComparison.Ordinal) };

        Assert.Throws<ProfileDocumentException>(() => ProfileRulesReader.Read(broken, ProfilePlatform.Windows));
    }
}
