using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using Xunit;

namespace FocusManager.Core.Tests;

public sealed class RuleEvaluatorTests
{
    private readonly RuleEvaluator _sut = new(PathRules.Windows);

    public static TheoryData<string> Styles => PathStyleFixture.Names;

    private static WhitelistConfig Apps(params AllowedApp[] apps) => new() { AllowedApps = [.. apps] };

    private static WhitelistConfig Folders(params AllowedFolder[] folders) => new() { AllowedFolders = [.. folders] };

    [Fact]
    public void Constructor_Throws_WhenPathRulesAreMissing()
    {
        Assert.Throws<ArgumentNullException>(() => new RuleEvaluator(null!));
    }

    // ---- Applications: run for both Windows and Unix path styles --------------------------------

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateApplicationStart_Allows_WhenWhitelistIsEmpty(string style)
    {
        var fx = PathStyleFixture.For(style);

        var decision = fx.CreateEvaluator().EvaluateApplicationStart(fx.AbsolutePath("Apps", "Code.exe"), new WhitelistConfig());

        Assert.True(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateApplicationStart_Allows_ExactExecutablePathMatch(string style)
    {
        var fx = PathStyleFixture.For(style);
        var path = fx.AbsolutePath("Program Files", "Microsoft VS Code", "Code.exe");

        var decision = fx.CreateEvaluator().EvaluateApplicationStart(path, Apps(new AllowedApp("Code", path)));

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateApplicationStart_Allows_ExactExecutablePathMatch_IgnoringCase_OnWindows()
    {
        var config = Apps(new AllowedApp("Code", @"C:\Program Files\Microsoft VS Code\Code.exe"));

        var decision = _sut.EvaluateApplicationStart(@"c:\program files\microsoft vs code\CODE.exe", config);

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateApplicationStart_Denies_CaseDifference_OnUnix()
    {
        var fx = PathStyleFixture.For(PathStyleFixture.UnixName);
        var config = Apps(new AllowedApp("Code", "/opt/code/Code"));

        // Neither the full path nor the file name matches on a case-sensitive style.
        var decision = fx.CreateEvaluator().EvaluateApplicationStart("/OPT/code/CODE", config);

        Assert.False(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateApplicationStart_Denies_FileNameOnly_WhenFullPathUnavailable(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Apps(new AllowedApp("Notepad", fx.AbsolutePath("Windows", "System32", "notepad.exe")));

        var decision = fx.CreateEvaluator().EvaluateApplicationStart("notepad.exe", config);

        Assert.False(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateApplicationStart_Denies_SameFileNameInDifferentDirectory(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Apps(new AllowedApp("Notepad", fx.AbsolutePath("Windows", "System32", "notepad.exe")));

        var decision = fx.CreateEvaluator().EvaluateApplicationStart(fx.AbsolutePath("Other", "notepad.exe"), config);

        Assert.False(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateApplicationStart_Denies_WhenApplicationIsNotWhitelisted(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Apps(new AllowedApp("Code", fx.AbsolutePath("Program Files", "Microsoft VS Code", "Code.exe")));

        var decision = fx.CreateEvaluator().EvaluateApplicationStart(fx.AbsolutePath("Apps", "Discord.exe"), config);

        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateApplicationStart_NormalizesQuotesForwardSlashesAndDotSegments_OnWindows()
    {
        var config = Apps(new AllowedApp("Code", @"C:\Apps\Code.exe"));

        var decision = _sut.EvaluateApplicationStart("\"C:/Apps/./Tools/../Code.exe\"", config);

        Assert.True(decision.IsAllowed);
    }

    // ---- Folders: run for both Windows and Unix path styles -------------------------------------

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateFolderOpen_Allows_WhenWhitelistIsEmpty(string style)
    {
        var fx = PathStyleFixture.For(style);

        var decision = fx.CreateEvaluator().EvaluateFolderOpen(fx.AbsolutePath("Study"), new WhitelistConfig());

        Assert.True(decision.IsAllowed);
    }

    [Theory]
    [InlineData(PathStyleFixture.WindowsName, @"C:\Study", @"c:\study\")]
    [InlineData(PathStyleFixture.UnixName, "/home/user/Study", "/home/user/Study/")]
    public void AreFolderPathsEquivalent_UsesConfiguredPathSemantics(string style, string leftPath, string rightPath)
    {
        var evaluator = PathStyleFixture.For(style).CreateEvaluator();

        Assert.True(evaluator.AreFolderPathsEquivalent(leftPath, rightPath));
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateFolderOpen_Allows_SameFolderPath_IgnoringTrailingSeparator(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Folders(new AllowedFolder("Study", fx.AbsolutePath("Study")));

        var decision = fx.CreateEvaluator().EvaluateFolderOpen(fx.AbsolutePath("Study") + fx.Separator, config);

        Assert.True(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateFolderOpen_Denies_ChildFolder_WhenSubfoldersNotAllowed(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Folders(new AllowedFolder("Study", fx.AbsolutePath("Study")));

        var decision = fx.CreateEvaluator().EvaluateFolderOpen(fx.AbsolutePath("Study", "Math", "Algebra"), config);

        Assert.False(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateFolderOpen_Allows_ChildFolder_WhenSubfoldersAllowed(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Folders(new AllowedFolder("Study", fx.AbsolutePath("Study"), AllowSubfolders: true));

        var decision = fx.CreateEvaluator().EvaluateFolderOpen(fx.AbsolutePath("Study", "Math", "Algebra"), config);

        Assert.True(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateFolderOpen_Denies_SiblingFolder(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Folders(new AllowedFolder("Study", fx.AbsolutePath("Study"), AllowSubfolders: true));

        var decision = fx.CreateEvaluator().EvaluateFolderOpen(fx.AbsolutePath("StudyOther"), config);

        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_AllowsOnlyTheRootItself_WhenUnixRootEntryHasNoSubfolders()
    {
        var fx = PathStyleFixture.For(PathStyleFixture.UnixName);
        var config = Folders(new AllowedFolder("Root", fx.Root, AllowSubfolders: false));
        var sut = fx.CreateEvaluator();

        Assert.True(sut.EvaluateFolderOpen(fx.Root, config).IsAllowed);
        Assert.False(sut.EvaluateFolderOpen(fx.AbsolutePath("Study"), config).IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_AllowsAllFoldersIncludingOtherDrives_WhenOnlyImplicitWindowsRootIsPresent()
    {
        var config = new WhitelistConfig
        {
            AllowedFolders = [new AllowedFolder("System Root (C:)", @"C:\", AllowSubfolders: false)],
            AllowedSites = [new AllowedSite("Wikipedia", "wikipedia.org")]
        };

        Assert.True(_sut.EvaluateFolderOpen(@"C:\", config).IsAllowed);
        Assert.True(_sut.EvaluateFolderOpen(@"C:\Study", config).IsAllowed);
        Assert.True(_sut.EvaluateFolderOpen(@"D:\Games\Sub", config).IsAllowed);

        var normalizedVariantConfig = Folders(
            new AllowedFolder("System Root", "c:/", AllowSubfolders: false),
            new AllowedFolder("Duplicate Root", @"C:\\", AllowSubfolders: false));
        Assert.True(_sut.EvaluateFolderOpen(@"D:\Other", normalizedVariantConfig).IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_KeepsImplicitRootAllowedAndRestrictsOtherFolders_WhenUserFolderRuleIsPresent()
    {
        var config = Folders(
            new AllowedFolder("System Root (C:)", @"C:\", AllowSubfolders: false),
            new AllowedFolder("Study", @"C:\Study", AllowSubfolders: false));

        Assert.True(_sut.EvaluateFolderOpen(@"C:\", config).IsAllowed);
        Assert.True(_sut.EvaluateFolderOpen(@"C:\Study", config).IsAllowed);
        Assert.False(_sut.EvaluateFolderOpen(@"C:\Study\Math", config).IsAllowed);
        Assert.False(_sut.EvaluateFolderOpen(@"C:\Games", config).IsAllowed);
        Assert.False(_sut.EvaluateFolderOpen(@"D:\Work", config).IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_RespectsExplicitRecursionOnSystemRoot_AndRestrictsOtherDrives()
    {
        var config = Folders(new AllowedFolder("System Root (C:)", @"C:\", AllowSubfolders: true));

        Assert.True(_sut.EvaluateFolderOpen(@"C:\", config).IsAllowed);
        Assert.True(_sut.EvaluateFolderOpen(@"C:\Study\Math", config).IsAllowed);
        Assert.False(_sut.EvaluateFolderOpen(@"D:\Work", config).IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_AllowsOnlyTheDriveRootItself_WhenNonSystemDriveRootHasNoSubfolders()
    {
        var config = Folders(new AllowedFolder("Work Drive", @"D:\", AllowSubfolders: false));

        Assert.True(_sut.EvaluateFolderOpen(@"D:\", config).IsAllowed);
        Assert.False(_sut.EvaluateFolderOpen(@"D:\Study", config).IsAllowed);
        Assert.False(_sut.EvaluateFolderOpen(@"C:\Study", config).IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateFolderOpen_Allows_ChildOfRoot_WhenSubfoldersAllowed(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Folders(new AllowedFolder("Root", fx.Root, AllowSubfolders: true));

        var decision = fx.CreateEvaluator().EvaluateFolderOpen(fx.AbsolutePath("Study"), config);

        Assert.True(decision.IsAllowed);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void EvaluateFolderOpen_Denies_DotDotEscapeFromAllowedFolder(string style)
    {
        var fx = PathStyleFixture.For(style);
        var config = Folders(new AllowedFolder("Study", fx.AbsolutePath("Study"), AllowSubfolders: true));

        var decision = fx.CreateEvaluator().EvaluateFolderOpen(fx.AbsolutePath("Study", "..", "Games"), config);

        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_Allows_IgnoringCaseAndSlashStyle_OnWindows()
    {
        var config = Folders(new AllowedFolder("Study", @"C:\Study", AllowSubfolders: true));

        Assert.True(_sut.EvaluateFolderOpen("c:/STUDY/", config).IsAllowed);
        Assert.True(_sut.EvaluateFolderOpen(@"C:\study\Math", config).IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_IsCaseSensitive_OnUnix()
    {
        var fx = PathStyleFixture.For(PathStyleFixture.UnixName);
        var config = Folders(new AllowedFolder("Study", "/home/user/Study", AllowSubfolders: true));
        var sut = fx.CreateEvaluator();

        Assert.False(sut.EvaluateFolderOpen("/home/user/study", config).IsAllowed);
        Assert.False(sut.EvaluateFolderOpen("/home/user/study/Math", config).IsAllowed);
        Assert.True(sut.EvaluateFolderOpen("/home/user/Study/Math", config).IsAllowed);
    }

    [Fact]
    public void EvaluateFolderOpen_TreatsBackslashAsOrdinaryCharacter_OnUnix()
    {
        var fx = PathStyleFixture.For(PathStyleFixture.UnixName);
        var config = Folders(new AllowedFolder("Study", "/home/user/Study", AllowSubfolders: true));

        // On Unix a backslash is part of a file name, so this is a sibling entry, not a child.
        Assert.False(fx.CreateEvaluator().EvaluateFolderOpen(@"/home/user/Study\Math", config).IsAllowed);
    }

    // ---- Sites: independent of the path style ----------------------------------------------------

    [Fact]
    public void EvaluateSiteOpen_Allows_WhenWhitelistIsEmpty()
    {
        var decision = _sut.EvaluateSiteOpen("wikipedia.org", new WhitelistConfig());

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateSiteOpen_Allows_ExactHost_FromUrlInput()
    {
        var config = new WhitelistConfig
        {
            AllowedSites =
            [
                new AllowedSite("Wikipedia", "wikipedia.org")
            ]
        };

        var decision = _sut.EvaluateSiteOpen("https://wikipedia.org/wiki/Focus", config);

        Assert.True(decision.IsAllowed);
    }

    [Theory]
    [InlineData("example.com", "example.com")]
    [InlineData("example.com", "sub.example.com")]
    [InlineData("example.com", "a.b.example.com")]
    [InlineData("Example.Com", "https://SUB.EXAMPLE.COM:8443/path?q=1")]
    [InlineData("*.example.com", "example.com")]
    [InlineData("*.example.com", "docs.example.com")]
    [InlineData("*.example.com", "a.b.example.com")]
    [InlineData("*.Example.Com", "SUB.EXAMPLE.COM")]
    [InlineData("*", "anything.org")]
    public void EvaluateSiteOpen_Allows_DomainAndSubdomains_CaseInsensitively(string pattern, string input)
    {
        var config = new WhitelistConfig
        {
            AllowedSites = [new AllowedSite("Site", pattern)]
        };

        var decision = _sut.EvaluateSiteOpen(input, config);

        Assert.True(decision.IsAllowed);
    }

    [Theory]
    [InlineData("example.com", "notexample.com")]
    [InlineData("example.com", "myexample.com")]
    [InlineData("example.com", "example.com.evil.org")]
    [InlineData("*.example.com", "notexample.com")]
    [InlineData("*.example.com", "example.com.evil.org")]
    [InlineData("*.", "example.com")]
    public void EvaluateSiteOpen_Denies_NonSubdomainSuffixAndInvalidWildcard(string pattern, string input)
    {
        var config = new WhitelistConfig
        {
            AllowedSites = [new AllowedSite("Site", pattern)]
        };

        var decision = _sut.EvaluateSiteOpen(input, config);

        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateSiteOpen_Denies_InvalidHost()
    {
        var config = new WhitelistConfig
        {
            AllowedSites =
            [
                new AllowedSite("Wikipedia", "wikipedia.org")
            ]
        };

        var decision = _sut.EvaluateSiteOpen("invalid host value", config);

        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateSiteOpen_Denies_NotWhitelistedHost()
    {
        var config = new WhitelistConfig
        {
            AllowedSites =
            [
                new AllowedSite("Wikipedia", "wikipedia.org")
            ]
        };

        var decision = _sut.EvaluateSiteOpen("github.com", config);

        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public void EvaluateSiteOpen_MatchesFqdnWithTrailingDot_AndStripsPatternSchemePathPort()
    {
        var config = new WhitelistConfig
        {
            AllowedSites =
            [
                new AllowedSite("Example", "https://example.com:8443/path/to/page")
            ]
        };

        Assert.True(_sut.EvaluateSiteOpen("https://example.com./article", config).IsAllowed);
        Assert.True(_sut.EvaluateSiteOpen("sub.example.com.", config).IsAllowed);
        Assert.False(_sut.EvaluateSiteOpen("notexample.com.", config).IsAllowed);
    }

    [Fact]
    public void EvaluateApplicationStart_Denies_EmptyPath_EvenWhenConfigContainsBlankEntry()
    {
        var config = new WhitelistConfig
        {
            AllowedApps =
            [
                new AllowedApp("Blank", "   ")
            ]
        };

        Assert.False(_sut.EvaluateApplicationStart("", config).IsAllowed);
        Assert.False(_sut.EvaluateApplicationStart("   ", config).IsAllowed);
    }
}
