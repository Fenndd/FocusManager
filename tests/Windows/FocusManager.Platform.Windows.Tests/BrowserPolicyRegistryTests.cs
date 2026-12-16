using FocusManager.Platform.Windows;
using Microsoft.Win32;
using Xunit;

namespace FocusManager.Platform.Windows.Tests;

public sealed class BrowserPolicyRegistryTests
{
    [Fact]
    public void BrowserPolicyCatalog_SupportedBrowsers_ContainExpectedSixAndExcludeOpera()
    {
        var supported = BrowserPolicyCatalog.SupportedBrowsers;

        Assert.Equal(6, supported.Count);
        Assert.Equal(supported.Count, supported.Select(x => x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(supported.Count, supported.Select(x => x.PolicyRegistryPath).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        Assert.Contains(supported, b => b.Id == "chrome" && b.PolicyKind == BrowserPolicyKind.Chromium && b.PolicyRegistryPath == @"Software\Policies\Google\Chrome");
        Assert.Contains(supported, b => b.Id == "edge" && b.PolicyKind == BrowserPolicyKind.Chromium && b.PolicyRegistryPath == @"Software\Policies\Microsoft\Edge");
        Assert.Contains(supported, b => b.Id == "brave" && b.PolicyKind == BrowserPolicyKind.Chromium && b.PolicyRegistryPath == @"Software\Policies\BraveSoftware\Brave");
        Assert.Contains(supported, b => b.Id == "vivaldi" && b.PolicyKind == BrowserPolicyKind.Chromium && b.PolicyRegistryPath == @"Software\Policies\Vivaldi");
        Assert.Contains(supported, b => b.Id == "chromium" && b.PolicyKind == BrowserPolicyKind.Chromium && b.PolicyRegistryPath == @"Software\Policies\Chromium");
        Assert.Contains(supported, b => b.Id == "firefox" && b.PolicyKind == BrowserPolicyKind.Firefox && b.PolicyRegistryPath == @"Software\Policies\Mozilla\Firefox");

        Assert.DoesNotContain(supported, b => b.PolicyRegistryPath.Contains("Opera", StringComparison.OrdinalIgnoreCase));
        Assert.All(supported, b => Assert.NotEmpty(b.ExecutableNames));
    }

    [Fact]
    public void BrowserPolicyCatalog_UnsupportedBrowsers_DoNotOverlapWithSupportedExecutables()
    {
        var supportedExes = BrowserPolicyCatalog.SupportedBrowsers
            .SelectMany(b => b.ExecutableNames)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var unsupported in BrowserPolicyCatalog.UnsupportedBrowsers)
        {
            Assert.DoesNotContain(unsupported.ExecutableName, supportedExes);
        }
    }

    [Theory]
    [InlineData(@"C:\Users\u\AppData\Local\Programs\Opera GX\opera.exe", true)]
    [InlineData(@"C:\Users\u\AppData\Local\Programs\Opera\launcher.exe", true)]
    [InlineData(@"C:\Users\u\AppData\Local\Programs\Opera GX\launcher.exe", true)]
    [InlineData(@"C:\Program Files\Waterfox\waterfox.exe", true)]
    [InlineData(@"C:\Program Files\LibreWolf\librewolf.exe", true)]
    [InlineData(@"C:\Program Files\Ablaze Floorp\floorp.exe", true)]
    [InlineData(@"C:\Program Files\Pale Moon\palemoon.exe", true)]
    [InlineData(@"C:\Program Files\Thorium\Application\thorium.exe", true)]
    [InlineData(@"C:\Program Files\WindowsApps\Arc_1.0\Arc.exe", true)]
    [InlineData(@"C:\Program Files\Zen Browser\zen.exe", true)]
    [InlineData(@"C:\Program Files\WindowsApps\DuckDuckGo.DesktopBrowser\DuckDuckGo.exe", true)]
    [InlineData(@"C:\Program Files\Internet Explorer\iexplore.exe", true)]
    [InlineData(@"C:\Users\u\AppData\Local\Yandex\YandexBrowser\Application\browser.exe", true)]
    [InlineData("opera.exe", true)]
    [InlineData(@"C:\Program Files\Google\Chrome\Application\chrome.exe", false)]
    [InlineData(@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", false)]
    [InlineData(@"C:\Program Files\BraveSoftware\Brave-Browser\Application\brave.exe", false)]
    [InlineData(@"C:\Users\u\AppData\Local\Vivaldi\Application\vivaldi.exe", false)]
    [InlineData(@"C:\Program Files\Chromium\Application\chromium.exe", false)]
    [InlineData(@"C:\Program Files\Mozilla Firefox\firefox.exe", false)]
    [InlineData(@"C:\Games\SomeGame\launcher.exe", false)]
    [InlineData(@"C:\Tools\browser.exe", false)]
    [InlineData(@"C:\Apps\Code.exe", false)]
    public void BrowserPolicyCatalog_IsUnsupportedBrowserExecutable_MatchesExpectedPaths(string executablePath, bool expectedUnsupported)
    {
        Assert.Equal(expectedUnsupported, BrowserPolicyCatalog.IsUnsupportedBrowserExecutable(executablePath));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task FirefoxPolicyRegistry_ApplyWhitelistAsync_WritesWebsiteFilterBlockAndExceptions()
    {
        using var scope = new RegistryPolicyScope();
        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);

        await sut.ApplyWhitelistAsync(
        [
            " example.com ",
            "*.wikipedia.org",
            "[*.]docs.python.org",
            "https://news.ycombinator.com:8443/news",
            "chrome://settings",
            "invalid host",
            "example.com"
        ]);

        using var policyKey = Registry.CurrentUser.OpenSubKey(scope.FirefoxPolicyPath);
        Assert.NotNull(policyKey);

        using var websiteFilter = policyKey!.OpenSubKey("WebsiteFilter");
        Assert.NotNull(websiteFilter);

        using var blockKey = websiteFilter!.OpenSubKey("Block");
        Assert.NotNull(blockKey);
        Assert.Equal("<all_urls>", blockKey!.GetValue("1")?.ToString());

        using var exceptionsKey = websiteFilter.OpenSubKey("Exceptions");
        Assert.NotNull(exceptionsKey);

        var values = exceptionsKey!
            .GetValueNames()
            .Select(name => exceptionsKey.GetValue(name)?.ToString())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Cast<string>()
            .ToList();

        Assert.Equal(4, values.Count);
        Assert.Contains("*://*.example.com/*", values);
        Assert.Contains("*://*.wikipedia.org/*", values);
        Assert.Contains("*://*.docs.python.org/*", values);
        Assert.Contains("*://*.news.ycombinator.com/*", values);
        Assert.DoesNotContain(values, v => v.Contains("chrome://", StringComparison.OrdinalIgnoreCase));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task FirefoxPolicyRegistry_ApplyWhitelistAsync_WithWildcardStar_WritesAllUrlsException()
    {
        using var scope = new RegistryPolicyScope();
        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);

        await sut.ApplyWhitelistAsync(["*"]);

        using var exceptionsKey = Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Exceptions");
        Assert.NotNull(exceptionsKey);
        Assert.Equal("<all_urls>", exceptionsKey!.GetValue("1")?.ToString());
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task FirefoxPolicyRegistry_ClearWhitelistAsync_RemovesWebsiteFilterSubkey()
    {
        using var scope = new RegistryPolicyScope();
        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);

        await sut.ApplyWhitelistAsync(["example.com"]);
        await sut.ClearWhitelistAsync();

        using var policyKey = Registry.CurrentUser.OpenSubKey(scope.FirefoxPolicyPath);
        Assert.NotNull(policyKey);
        Assert.Null(policyKey!.OpenSubKey("WebsiteFilter"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task FirefoxPolicyRegistry_ApplyAndClear_Throw_WhenCancellationAlreadyRequested()
    {
        using var scope = new RegistryPolicyScope();
        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => sut.ApplyWhitelistAsync(["example.com"], cts.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => sut.ClearWhitelistAsync(cts.Token));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task WindowsBrowserPolicyRegistry_AppliesAndClearsAllSixSupportedBrowsers()
    {
        using var scope = new RegistryPolicyScope();
        var sut = WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath);

        await sut.ApplyWhitelistAsync(["wikipedia.org", "*.microsoft.com"]);
        Assert.NotNull(Registry.CurrentUser.OpenSubKey($@"{scope.RootPath}\FocusManagerPolicyBackups"));

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var scopedPath = $@"{scope.RootPath}\{browser.PolicyRegistryPath}";
            using var policyKey = Registry.CurrentUser.OpenSubKey(scopedPath);
            Assert.NotNull(policyKey);

            if (browser.PolicyKind == BrowserPolicyKind.Chromium)
            {
                using var blockList = policyKey!.OpenSubKey("URLBlocklist");
                using var allowList = policyKey.OpenSubKey("URLAllowlist");
                Assert.NotNull(blockList);
                Assert.NotNull(allowList);
                Assert.Equal("*", blockList!.GetValue("1")?.ToString());
                Assert.Equal("wikipedia.org", allowList!.GetValue("1")?.ToString());
                Assert.Equal("microsoft.com", allowList.GetValue("2")?.ToString());
            }
            else
            {
                using var blockList = policyKey!.OpenSubKey(@"WebsiteFilter\Block");
                using var exceptions = policyKey.OpenSubKey(@"WebsiteFilter\Exceptions");
                Assert.NotNull(blockList);
                Assert.NotNull(exceptions);
                Assert.Equal("<all_urls>", blockList!.GetValue("1")?.ToString());
                Assert.Equal("*://*.wikipedia.org/*", exceptions!.GetValue("1")?.ToString());
                Assert.Equal("*://*.microsoft.com/*", exceptions.GetValue("2")?.ToString());
            }
        }

        await sut.ClearWhitelistAsync();

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var scopedPath = $@"{scope.RootPath}\{browser.PolicyRegistryPath}";
            using var policyKey = Registry.CurrentUser.OpenSubKey(scopedPath);
            Assert.NotNull(policyKey);

            if (browser.PolicyKind == BrowserPolicyKind.Chromium)
            {
                Assert.Null(policyKey!.OpenSubKey("URLBlocklist"));
                Assert.Null(policyKey.OpenSubKey("URLAllowlist"));
            }
            else
            {
                Assert.Null(policyKey!.OpenSubKey("WebsiteFilter"));
            }
        }

        // T013 fix round 1: the empty shared backup root is removed after the last restoration.
        Assert.Null(Registry.CurrentUser.OpenSubKey($@"{scope.RootPath}\FocusManagerPolicyBackups"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task BackupRoot_IsKeptWhileAnotherBackupRemains_AndRemovedAfterTheLastRestore()
    {
        using var scope = new RegistryPolicyScope();
        var chromeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "chrome");
        var edgeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "edge");
        var backupRoot = $@"{scope.RootPath}\FocusManagerPolicyBackups";

        var chromeWriter = new ChromePolicyRegistry($@"{scope.RootPath}\{chromeBrowser.PolicyRegistryPath}", backupRoot);
        var edgeWriter = new ChromePolicyRegistry($@"{scope.RootPath}\{edgeBrowser.PolicyRegistryPath}", backupRoot);
        await chromeWriter.ApplyWhitelistAsync(["chrome.example"]);
        await edgeWriter.ApplyWhitelistAsync(["edge.example"]);

        await chromeWriter.ClearWhitelistAsync();
        Assert.Null(Registry.CurrentUser.OpenSubKey(chromeWriter.BackupKeyPath));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey(backupRoot));

        await edgeWriter.ClearWhitelistAsync();
        Assert.Null(Registry.CurrentUser.OpenSubKey(backupRoot));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task WindowsBrowserPolicyRegistry_ClearWhitelistWithoutPriorApply_PreservesPreexistingPolicies()
    {
        using var scope = new RegistryPolicyScope();
        var sut = WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath);

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var subKeyPath = browser.PolicyKind == BrowserPolicyKind.Chromium
                ? $@"{scope.RootPath}\{browser.PolicyRegistryPath}\URLBlocklist"
                : $@"{scope.RootPath}\{browser.PolicyRegistryPath}\WebsiteFilter\Block";
            using var seededKey = Registry.CurrentUser.CreateSubKey(subKeyPath, writable: true);
            Assert.NotNull(seededKey);
            seededKey!.SetValue("42", "other.example", RegistryValueKind.String);
        }

        await sut.ClearWhitelistAsync();

        var surviving = 0;
        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var scopedPath = $@"{scope.RootPath}\{browser.PolicyRegistryPath}";
            using var policyKey = Registry.CurrentUser.OpenSubKey(scopedPath);
            Assert.NotNull(policyKey);

            var targetName = browser.PolicyKind == BrowserPolicyKind.Chromium ? "URLBlocklist" : @"WebsiteFilter\Block";
            using var remaining = policyKey!.OpenSubKey(targetName);
            if (remaining?.GetValue("42")?.ToString() == "other.example")
            {
                surviving++;
            }
        }

        Assert.Equal(6, surviving);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task FirefoxPolicyRegistry_PreservesWebsiteFilterAndPolicySiblings_AndRestoresPartialOriginalState()
    {
        using var scope = new RegistryPolicyScope();
        using (var policyKey = Registry.CurrentUser.CreateSubKey(scope.FirefoxPolicyPath, writable: true)!)
        {
            policyKey.SetValue("DisableTelemetry", 1, RegistryValueKind.DWord);
            using var siblingKey = policyKey.CreateSubKey("Certificates", writable: true)!;
            siblingKey.SetValue("ImportEnterpriseRoots", 1, RegistryValueKind.DWord);

            using var websiteFilter = policyKey.CreateSubKey("WebsiteFilter", writable: true)!;
            websiteFilter.SetValue("CustomTag", "keep-me", RegistryValueKind.String);
            using var otherFilterSubKey = websiteFilter.CreateSubKey("CustomSub", writable: true)!;
            otherFilterSubKey.SetValue("Flag", 7, RegistryValueKind.DWord);

            using var block = websiteFilter.CreateSubKey("Block", writable: true)!;
            block.SetValue("1", "*://*.blocked.example/*", RegistryValueKind.String);
            // Exceptions intentionally absent originally.
        }

        var first = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        await first.ApplyWhitelistAsync(["study.example"]);

        var second = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        await second.ApplyWhitelistAsync(["research.example"]);

        using (var activeExceptions = Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Exceptions")!)
        {
            Assert.Equal("*://*.research.example/*", activeExceptions.GetValue("1"));
        }

        var third = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        await third.ClearWhitelistAsync();

        using var restoredPolicyKey = Registry.CurrentUser.OpenSubKey(scope.FirefoxPolicyPath)!;
        Assert.Equal(1, restoredPolicyKey.GetValue("DisableTelemetry"));
        Assert.Equal(1, restoredPolicyKey.OpenSubKey("Certificates")?.GetValue("ImportEnterpriseRoots"));

        using var restoredWebsiteFilter = restoredPolicyKey.OpenSubKey("WebsiteFilter")!;
        Assert.NotNull(restoredWebsiteFilter);
        Assert.Equal("keep-me", restoredWebsiteFilter.GetValue("CustomTag"));
        Assert.Equal(7, restoredWebsiteFilter.OpenSubKey("CustomSub")?.GetValue("Flag"));
        Assert.Equal("*://*.blocked.example/*", restoredWebsiteFilter.OpenSubKey("Block")?.GetValue("1"));
        Assert.Null(restoredWebsiteFilter.OpenSubKey("Exceptions"));
        Assert.Null(Registry.CurrentUser.OpenSubKey(third.BackupKeyPath));

        // Repeated clear after restore leaves WebsiteFilter and pre-existing Block intact.
        await third.ClearWhitelistAsync();
        Assert.Equal("*://*.blocked.example/*", Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Block")?.GetValue("1"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task FirefoxPolicyRegistry_UncommittedBackup_DoesNotDeleteLiveWebsiteFilterOnClear()
    {
        using var scope = new RegistryPolicyScope();
        using (var block = Registry.CurrentUser.CreateSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Block", writable: true)!)
        {
            block.SetValue("1", "*://*.keep.example/*", RegistryValueKind.String);
        }

        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        using (var incompleteBackup = Registry.CurrentUser.CreateSubKey(sut.BackupKeyPath, writable: true)!)
        {
            incompleteBackup.SetValue("PolicyPath", scope.FirefoxPolicyPath, RegistryValueKind.String);
        }

        await sut.ClearWhitelistAsync();

        Assert.Null(Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath));
        Assert.Equal("*://*.keep.example/*", Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Block")?.GetValue("1"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task WindowsBrowserPolicyRegistry_RepeatedApplyWithRecreatedInstances_RestoresPreexistingPoliciesAcrossAllSixBrowsers()
    {
        using var scope = new RegistryPolicyScope();

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var policyPath = $@"{scope.RootPath}\{browser.PolicyRegistryPath}";
            using var policyKey = Registry.CurrentUser.CreateSubKey(policyPath, writable: true)!;
            policyKey.SetValue("UnrelatedSibling", browser.Id, RegistryValueKind.String);

            if (browser.PolicyKind == BrowserPolicyKind.Chromium)
            {
                using var blockList = policyKey.CreateSubKey("URLBlocklist", writable: true)!;
                blockList.SetValue("1", $"blocked.{browser.Id}.example", RegistryValueKind.String);
            }
            else
            {
                using var exceptions = policyKey.CreateSubKey(@"WebsiteFilter\Exceptions", writable: true)!;
                exceptions.SetValue("1", $"*://*.allowed.{browser.Id}.example/*", RegistryValueKind.String);
            }
        }

        await WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath).ApplyWhitelistAsync(["first.example"]);
        await WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath).ApplyWhitelistAsync(["second.example"]);
        await WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath).ClearWhitelistAsync();

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var policyPath = $@"{scope.RootPath}\{browser.PolicyRegistryPath}";
            using var policyKey = Registry.CurrentUser.OpenSubKey(policyPath)!;
            Assert.Equal(browser.Id, policyKey.GetValue("UnrelatedSibling"));

            if (browser.PolicyKind == BrowserPolicyKind.Chromium)
            {
                Assert.Equal($"blocked.{browser.Id}.example", policyKey.OpenSubKey("URLBlocklist")?.GetValue("1"));
                Assert.Null(policyKey.OpenSubKey("URLAllowlist"));
            }
            else
            {
                using var websiteFilter = policyKey.OpenSubKey("WebsiteFilter")!;
                Assert.NotNull(websiteFilter);
                Assert.Null(websiteFilter.OpenSubKey("Block"));
                Assert.Equal($"*://*.allowed.{browser.Id}.example/*", websiteFilter.OpenSubKey("Exceptions")?.GetValue("1"));
            }
        }

        // Repeated clear is harmless.
        await WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath).ClearWhitelistAsync();
        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var policyPath = $@"{scope.RootPath}\{browser.PolicyRegistryPath}";
            using var policyKey = Registry.CurrentUser.OpenSubKey(policyPath)!;
            Assert.Equal(browser.Id, policyKey.GetValue("UnrelatedSibling"));
        }
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task WindowsBrowserPolicyRegistry_ApplyPartialFailure_RollsBackOnlyNewlyAppliedWriters()
    {
        using var scope = new RegistryPolicyScope();
        var chromeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "chrome");
        var edgeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "edge");
        var firefoxBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "firefox");

        var chromePath = $@"{scope.RootPath}\{chromeBrowser.PolicyRegistryPath}";
        var edgePath = $@"{scope.RootPath}\{edgeBrowser.PolicyRegistryPath}";
        var backupRoot = $@"{scope.RootPath}\FocusManagerPolicyBackups";

        using (var chromeBlock = Registry.CurrentUser.CreateSubKey($@"{chromePath}\URLBlocklist", writable: true)!)
        {
            chromeBlock.SetValue("1", "preexisting-chrome.example", RegistryValueKind.String);
        }
        using (var edgeBlock = Registry.CurrentUser.CreateSubKey($@"{edgePath}\URLBlocklist", writable: true)!)
        {
            edgeBlock.SetValue("1", "preexisting-edge.example", RegistryValueKind.String);
        }

        var chromeWriter = new ChromePolicyRegistry(chromePath, backupRoot);
        var edgeWriter = new ChromePolicyRegistry(edgePath, backupRoot);

        // Pre-apply Chrome so it already has an active committed backup before the multi-browser call.
        await chromeWriter.ApplyWhitelistAsync(["prior-session.example"]);

        var failingFirefox = new StubPolicyRegistry(
            applyAction: (_, _) => throw new InvalidOperationException("Simulated apply failure"));

        var coordinator = new WindowsBrowserPolicyRegistry(
        [
            (chromeBrowser, chromeWriter),
            (edgeBrowser, edgeWriter),
            (firefoxBrowser, failingFirefox)
        ]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.ApplyWhitelistAsync(["new-session.example"]));

        // Edge was newly applied in the failed call -> rolled back to preexisting policy and backup deleted.
        Assert.Equal("preexisting-edge.example", Registry.CurrentUser.OpenSubKey($@"{edgePath}\URLBlocklist")?.GetValue("1"));
        Assert.Null(Registry.CurrentUser.OpenSubKey(edgeWriter.BackupKeyPath));

        // Chrome already had a committed backup before the failed call -> its active replacement and original backup remain intact.
        Assert.Equal("new-session.example", Registry.CurrentUser.OpenSubKey($@"{chromePath}\URLAllowlist")?.GetValue("1"));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey(chromeWriter.BackupKeyPath));

        // Subsequent clear restores Chrome's original policy too.
        await chromeWriter.ClearWhitelistAsync();
        Assert.Equal("preexisting-chrome.example", Registry.CurrentUser.OpenSubKey($@"{chromePath}\URLBlocklist")?.GetValue("1"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task WindowsBrowserPolicyRegistry_ClearPartialFailure_StillClearsRemainingWritersAndSurfacesFailure()
    {
        using var scope = new RegistryPolicyScope();
        var chromeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "chrome");
        var edgeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "edge");
        var firefoxBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "firefox");

        var chromePath = $@"{scope.RootPath}\{chromeBrowser.PolicyRegistryPath}";
        var firefoxPath = $@"{scope.RootPath}\{firefoxBrowser.PolicyRegistryPath}";
        var backupRoot = $@"{scope.RootPath}\FocusManagerPolicyBackups";

        using (var chromeBlock = Registry.CurrentUser.CreateSubKey($@"{chromePath}\URLBlocklist", writable: true)!)
        {
            chromeBlock.SetValue("1", "preexisting-chrome.example", RegistryValueKind.String);
        }

        var chromeWriter = new ChromePolicyRegistry(chromePath, backupRoot);
        var firefoxWriter = new FirefoxPolicyRegistry(firefoxPath, backupRoot);
        await chromeWriter.ApplyWhitelistAsync(["study.example"]);
        await firefoxWriter.ApplyWhitelistAsync(["study.example"]);

        var failingEdge = new StubPolicyRegistry(
            clearAction: _ => throw new InvalidOperationException("Simulated clear failure"));

        var coordinator = new WindowsBrowserPolicyRegistry(
        [
            (chromeBrowser, chromeWriter),
            (edgeBrowser, failingEdge),
            (firefoxBrowser, firefoxWriter)
        ]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.ClearWhitelistAsync());
        Assert.Equal("Simulated clear failure", ex.Message);

        // Both Chrome and Firefox were still restored/cleared despite Edge throwing.
        Assert.Equal("preexisting-chrome.example", Registry.CurrentUser.OpenSubKey($@"{chromePath}\URLBlocklist")?.GetValue("1"));
        Assert.Null(Registry.CurrentUser.OpenSubKey($@"{firefoxPath}\WebsiteFilter"));

        // Multiple failures produce AggregateException.
        var multiCoordinator = new WindowsBrowserPolicyRegistry(
        [
            (chromeBrowser, new StubPolicyRegistry(clearAction: _ => throw new InvalidOperationException("Failure 1"))),
            (firefoxBrowser, new StubPolicyRegistry(clearAction: _ => throw new IOException("Failure 2")))
        ]);

        var agg = await Assert.ThrowsAsync<AggregateException>(() => multiCoordinator.ClearWhitelistAsync());
        Assert.Equal(2, agg.InnerExceptions.Count);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task WindowsBrowserPolicyRegistry_ApplyMidFlightCancellation_RollsBackNewlyAppliedWriters()
    {
        using var scope = new RegistryPolicyScope();
        var chromeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "chrome");
        var edgeBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "edge");

        var chromePath = $@"{scope.RootPath}\{chromeBrowser.PolicyRegistryPath}";
        var backupRoot = $@"{scope.RootPath}\FocusManagerPolicyBackups";

        using (var chromeBlock = Registry.CurrentUser.CreateSubKey($@"{chromePath}\URLBlocklist", writable: true)!)
        {
            chromeBlock.SetValue("1", "preexisting-chrome.example", RegistryValueKind.String);
        }

        var chromeWriter = new ChromePolicyRegistry(chromePath, backupRoot);
        using var cts = new CancellationTokenSource();
        var cancellingEdge = new StubPolicyRegistry(
            applyAction: (_, _) =>
            {
                cts.Cancel();
                return Task.CompletedTask;
            });
        var unreachedFirefox = new StubPolicyRegistry();
        var firefoxBrowser = BrowserPolicyCatalog.SupportedBrowsers.First(b => b.Id == "firefox");

        var coordinator = new WindowsBrowserPolicyRegistry(
        [
            (chromeBrowser, chromeWriter),
            (edgeBrowser, cancellingEdge),
            (firefoxBrowser, unreachedFirefox)
        ]);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            coordinator.ApplyWhitelistAsync(["study.example"], cts.Token));

        Assert.Equal("preexisting-chrome.example", Registry.CurrentUser.OpenSubKey($@"{chromePath}\URLBlocklist")?.GetValue("1"));
        Assert.Null(Registry.CurrentUser.OpenSubKey(chromeWriter.BackupKeyPath));
    }

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData("missing-tracked-parents-key")]
    [InlineData("missing-websitefilter-flag")]
    [InlineData("invalid-websitefilter-flag")]
    public async Task FirefoxPolicyRegistry_MalformedTrackedParentsInCommittedBackup_ThrowsBeforeMutatingAndRetainsBackup(string corruptionMode)
    {
        using var scope = new RegistryPolicyScope();
        using (var block = Registry.CurrentUser.CreateSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Block", writable: true)!)
        {
            block.SetValue("1", "*://*.preexisting.example/*", RegistryValueKind.String);
        }

        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        await sut.ApplyWhitelistAsync(["study.example"]);

        using (var backupKey = Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath, writable: true)!)
        {
            switch (corruptionMode)
            {
                case "missing-tracked-parents-key":
                    backupKey.DeleteSubKeyTree("TrackedParents", throwOnMissingSubKey: true);
                    break;
                case "missing-websitefilter-flag":
                    using (var tracked = backupKey.OpenSubKey("TrackedParents", writable: true)!)
                    {
                        tracked.DeleteValue("WebsiteFilter", throwOnMissingValue: true);
                    }
                    break;
                case "invalid-websitefilter-flag":
                    using (var tracked = backupKey.OpenSubKey("TrackedParents", writable: true)!)
                    {
                        tracked.SetValue("WebsiteFilter", 99, RegistryValueKind.DWord);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(corruptionMode));
            }
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.ClearWhitelistAsync());

        // Validation runs before ANY live mutation: both active keys and backup key stay intact.
        Assert.Equal("<all_urls>", Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Block")?.GetValue("1"));
        Assert.Equal("*://*.study.example/*", Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Exceptions")?.GetValue("1"));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task FirefoxPolicyRegistry_ClearWithExistedZeroAndPresentSnapshot_ThrowsAndRetainsLiveKeysAndSnapshot()
    {
        using var scope = new RegistryPolicyScope();
        using (var block = Registry.CurrentUser.CreateSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Block", writable: true)!)
        {
            block.SetValue("1", "*://*.preexisting.example/*", RegistryValueKind.String);
        }

        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        await sut.ApplyWhitelistAsync(["study.example"]);

        using (var entry0 = Registry.CurrentUser.OpenSubKey($@"{sut.BackupKeyPath}\ManagedSubKeys\0", writable: true)!)
        {
            entry0.SetValue("Existed", 0, RegistryValueKind.DWord);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.ClearWhitelistAsync());

        Assert.Equal("<all_urls>", Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Block")?.GetValue("1"));
        Assert.Equal("*://*.study.example/*", Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Exceptions")?.GetValue("1"));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey($@"{sut.BackupKeyPath}\ManagedSubKeys\0\Snapshot"));
    }

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData("delete-schema-version")]
    [InlineData("tamper-relative-path")]
    public async Task FirefoxPolicyRegistry_RepeatedApplyWithMalformedCommittedBackup_ThrowsBeforeMutatingAndRetainsBackup(string corruptionMode)
    {
        using var scope = new RegistryPolicyScope();
        var sut = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        await sut.ApplyWhitelistAsync(["first.example"]);

        using (var backupKey = Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath, writable: true)!)
        {
            if (corruptionMode == "delete-schema-version")
            {
                backupKey.DeleteValue("SchemaVersion", throwOnMissingValue: true);
            }
            else
            {
                using var entry1 = backupKey.OpenSubKey(@"ManagedSubKeys\1", writable: true)!;
                entry1.SetValue("RelativePath", @"WebsiteFilter\Tampered", RegistryValueKind.String);
            }
        }

        var recreated = new FirefoxPolicyRegistry(scope.FirefoxPolicyPath);
        await Assert.ThrowsAsync<InvalidOperationException>(() => recreated.ApplyWhitelistAsync(["second.example"]));

        Assert.Equal("*://*.first.example/*", Registry.CurrentUser.OpenSubKey($@"{scope.FirefoxPolicyPath}\WebsiteFilter\Exceptions")?.GetValue("1"));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey(recreated.BackupKeyPath));
    }

    private sealed class StubPolicyRegistry(
        Func<IReadOnlyCollection<string>, CancellationToken, Task>? applyAction = null,
        Func<CancellationToken, Task>? clearAction = null) : IBrowserPolicyRegistry
    {
        public Task ApplyWhitelistAsync(IReadOnlyCollection<string> allowedHosts, CancellationToken cancellationToken = default)
            => applyAction is not null ? applyAction(allowedHosts, cancellationToken) : Task.CompletedTask;

        public Task ClearWhitelistAsync(CancellationToken cancellationToken = default)
            => clearAction is not null ? clearAction(cancellationToken) : Task.CompletedTask;
    }

    private sealed class RegistryPolicyScope : IDisposable
    {
        private const string RootPrefix = @"Software\FocusManager.Tests";

        public RegistryPolicyScope()
        {
            RootPath = $@"{RootPrefix}\{Guid.NewGuid():N}";
            FirefoxPolicyPath = $@"{RootPath}\FirefoxPolicy";
        }

        public string RootPath { get; }

        public string FirefoxPolicyPath { get; }

        public void Dispose()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(RootPath, throwOnMissingSubKey: false);
            }
            catch
            {
                // Best-effort cleanup only.
            }
        }
    }
}
