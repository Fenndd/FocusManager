using FocusManager.Agent.Enforcement;
using FocusManager.Agent.Monitoring;
using FocusManager.Core.Models;
using FocusManager.Platform.Windows;
using Microsoft.Win32;
using Xunit;

namespace FocusManager.Agent.Tests;

[Trait("Category", "Integration")]
public sealed class SitePolicyIntegrationTests
{
    [Fact]
    public async Task SiteEnforcer_ApplyAsync_WritesOnlyConfiguredHosts()
    {
        using var scope = new RegistryPolicyScope();
        var registry = new ChromePolicyRegistry(scope.PolicyPath);
        var sut = new SiteEnforcer(registry);

        var config = new WhitelistConfig
        {
            AllowedSites =
            [
                new AllowedSite("Wiki", "wikipedia.org"),
                new AllowedSite("Empty", " "),
                new AllowedSite("Docs", "*.microsoft.com")
            ]
        };

        await sut.ApplyAsync(config);

        var values = ReadAllowListValues(scope.PolicyPath);

        Assert.Equal(2, values.Count);
        Assert.Contains("wikipedia.org", values);
        Assert.Contains("[*.]microsoft.com", values);
    }

    [Fact]
    public async Task SiteEnforcer_ClearAsync_RemovesPolicySubkeys()
    {
        using var scope = new RegistryPolicyScope();
        var registry = new ChromePolicyRegistry(scope.PolicyPath);
        var sut = new SiteEnforcer(registry);

        await sut.ApplyAsync(new WhitelistConfig
        {
            AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
        });

        await sut.ClearAsync();

        using var policyKey = Registry.CurrentUser.OpenSubKey(scope.PolicyPath);
        Assert.NotNull(policyKey);
        Assert.Null(policyKey!.OpenSubKey("URLAllowlist"));
        Assert.Null(policyKey.OpenSubKey("URLBlocklist"));
    }

    [Fact]
    public async Task SiteEnforcer_ApplyAsync_WithEmptyWhitelist_RemovesPolicySubkeys()
    {
        using var scope = new RegistryPolicyScope();
        var registry = new ChromePolicyRegistry(scope.PolicyPath);
        var sut = new SiteEnforcer(registry);

        await sut.ApplyAsync(new WhitelistConfig
        {
            AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
        });

        await sut.ApplyAsync(new WhitelistConfig
        {
            AllowedSites = []
        });

        using var policyKey = Registry.CurrentUser.OpenSubKey(scope.PolicyPath);
        Assert.NotNull(policyKey);
        Assert.Null(policyKey!.OpenSubKey("URLAllowlist"));
        Assert.Null(policyKey.OpenSubKey("URLBlocklist"));
    }

    [Fact]
    public async Task ChromeMonitor_ApplyAndClear_ManagePolicyKeys()
    {
        using var scope = new RegistryPolicyScope();
        var monitor = new ChromeMonitor(new ChromePolicyRegistry(scope.PolicyPath));

        await monitor.ApplyAsync(["example.com", "https://news.ycombinator.com"]);

        var valuesAfterApply = ReadAllowListValues(scope.PolicyPath);
        Assert.Equal(2, valuesAfterApply.Count);
        Assert.Contains("example.com", valuesAfterApply);
        Assert.Contains("https://news.ycombinator.com", valuesAfterApply);

        await monitor.ClearAsync();

        using var policyKey = Registry.CurrentUser.OpenSubKey(scope.PolicyPath);
        Assert.NotNull(policyKey);
        Assert.Null(policyKey!.OpenSubKey("URLAllowlist"));
        Assert.Null(policyKey.OpenSubKey("URLBlocklist"));
    }

    [Fact]
    public async Task SiteEnforcer_WithWindowsBrowserPolicyRegistry_AppliesAndClearsAllSupportedBrowsers()
    {
        using var scope = new RegistryPolicyScope();
        var registry = WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath);
        var sut = new SiteEnforcer(registry);

        await sut.ApplyAsync(new WhitelistConfig
        {
            AllowedSites =
            [
                new AllowedSite("Wiki", "wikipedia.org"),
                new AllowedSite("Docs", "*.python.org")
            ]
        });

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var browserPath = $@"{scope.RootPath}\{browser.PolicyRegistryPath}";
            if (browser.PolicyKind == BrowserPolicyKind.Chromium)
            {
                var allowValues = ReadAllowListValues(browserPath);
                Assert.Equal(2, allowValues.Count);
                Assert.Contains("wikipedia.org", allowValues);
                Assert.Contains("[*.]python.org", allowValues);
            }
            else
            {
                using var exceptions = Registry.CurrentUser.OpenSubKey($@"{browserPath}\WebsiteFilter\Exceptions");
                Assert.NotNull(exceptions);
                Assert.Equal("*://*.wikipedia.org/*", exceptions!.GetValue("1")?.ToString());
                Assert.Equal("*://*.python.org/*", exceptions.GetValue("2")?.ToString());
            }
        }

        // Empty whitelist clears all browser policy entries (SITE-004).
        await sut.ApplyAsync(new WhitelistConfig { AllowedSites = [] });

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            using var policyKey = Registry.CurrentUser.OpenSubKey($@"{scope.RootPath}\{browser.PolicyRegistryPath}");
            Assert.NotNull(policyKey);
            Assert.Null(policyKey!.OpenSubKey("URLAllowlist"));
            Assert.Null(policyKey.OpenSubKey("URLBlocklist"));
            Assert.Null(policyKey.OpenSubKey("WebsiteFilter"));
        }
    }

    [Fact]
    public async Task SiteEnforcer_EmptyWhitelistApply_WithoutPriorApply_PreservesPreexistingPolicies()
    {
        using var scope = new RegistryPolicyScope();
        var registry = WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath);
        var sut = new SiteEnforcer(registry);

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var subKeyPath = browser.PolicyKind == BrowserPolicyKind.Chromium
                ? $@"{scope.RootPath}\{browser.PolicyRegistryPath}\URLAllowlist"
                : $@"{scope.RootPath}\{browser.PolicyRegistryPath}\WebsiteFilter\Exceptions";
            using var seededKey = Registry.CurrentUser.CreateSubKey(subKeyPath, writable: true);
            Assert.NotNull(seededKey);
            seededKey!.SetValue("42", "other.example", RegistryValueKind.String);
        }

        await sut.ApplyAsync(new WhitelistConfig { AllowedSites = [] });

        var surviving = 0;
        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var targetName = browser.PolicyKind == BrowserPolicyKind.Chromium ? "URLAllowlist" : @"WebsiteFilter\Exceptions";
            using var remaining = Registry.CurrentUser.OpenSubKey($@"{scope.RootPath}\{browser.PolicyRegistryPath}\{targetName}");
            if (remaining?.GetValue("42")?.ToString() == "other.example")
            {
                surviving++;
            }
        }

        Assert.Equal(6, surviving);
    }

    [Fact]
    public async Task SiteEnforcer_RepeatedApplyAndClearAcrossRecreatedRegistries_RestoresPreexistingPoliciesForAllSixBrowsers()
    {
        using var scope = new RegistryPolicyScope();

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var subKeyPath = browser.PolicyKind == BrowserPolicyKind.Chromium
                ? $@"{scope.RootPath}\{browser.PolicyRegistryPath}\URLAllowlist"
                : $@"{scope.RootPath}\{browser.PolicyRegistryPath}\WebsiteFilter\Exceptions";
            using var seededKey = Registry.CurrentUser.CreateSubKey(subKeyPath, writable: true)!;
            seededKey.SetValue("1", $"original-{browser.Id}.example", RegistryValueKind.String);
        }

        var firstEnforcer = new SiteEnforcer(WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath));
        await firstEnforcer.ApplyAsync(new WhitelistConfig
        {
            AllowedSites = [new AllowedSite("First", "first.example")]
        });

        var secondEnforcer = new SiteEnforcer(WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath));
        await secondEnforcer.ApplyAsync(new WhitelistConfig
        {
            AllowedSites = [new AllowedSite("Second", "second.example")]
        });

        var thirdEnforcer = new SiteEnforcer(WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath));
        await thirdEnforcer.ClearAsync();

        foreach (var browser in BrowserPolicyCatalog.SupportedBrowsers)
        {
            var targetName = browser.PolicyKind == BrowserPolicyKind.Chromium ? "URLAllowlist" : @"WebsiteFilter\Exceptions";
            using var restored = Registry.CurrentUser.OpenSubKey($@"{scope.RootPath}\{browser.PolicyRegistryPath}\{targetName}")!;
            Assert.NotNull(restored);
            Assert.Equal($"original-{browser.Id}.example", restored.GetValue("1")?.ToString());
        }
    }

    private static List<string> ReadAllowListValues(string policyPath)
    {
        using var policyKey = Registry.CurrentUser.OpenSubKey(policyPath);
        Assert.NotNull(policyKey);

        using var allowList = policyKey!.OpenSubKey("URLAllowlist");
        Assert.NotNull(allowList);

        return allowList!
            .GetValueNames()
            .Select(x => allowList.GetValue(x)?.ToString())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Cast<string>()
            .ToList();
    }

    private sealed class RegistryPolicyScope : IDisposable
    {
        private const string RootPrefix = "Software\\FocusManager.Tests";

        public RegistryPolicyScope()
        {
            RootPath = $"{RootPrefix}\\{Guid.NewGuid():N}";
            PolicyPath = $"{RootPath}\\ChromePolicy";
        }

        public string RootPath { get; }

        public string PolicyPath { get; }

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
