using FocusManager.Platform.Windows;
using Microsoft.Win32;
using Xunit;

namespace FocusManager.Platform.Windows.Tests;

public sealed class ChromePolicyRegistryTests
{
    [Trait("Category", "Integration")]
    [Fact]
    public async Task ApplyWhitelistAsync_WritesBlockListAndNormalizedAllowList()
    {
        using var scope = new RegistryPolicyScope();
        var sut = new ChromePolicyRegistry(scope.PolicyPath);

        await sut.ApplyWhitelistAsync(
        [
            " example.com ",
            "*.wikipedia.org",
            "https://news.ycombinator.com",
            "chrome://settings",
            "example.com"
        ]);

        using var policyKey = Registry.CurrentUser.OpenSubKey(scope.PolicyPath);
        Assert.NotNull(policyKey);

        using var blockList = policyKey!.OpenSubKey("URLBlocklist");
        Assert.NotNull(blockList);
        Assert.Equal("*", blockList!.GetValue("1")?.ToString());

        using var allowList = policyKey.OpenSubKey("URLAllowlist");
        Assert.NotNull(allowList);

        var values = allowList!
            .GetValueNames()
            .Select(x => allowList.GetValue(x)?.ToString())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Cast<string>()
            .ToList();

        Assert.Equal(4, values.Count);
        Assert.Contains("example.com", values);
        Assert.Contains("wikipedia.org", values);
        Assert.Contains("https://news.ycombinator.com", values);
        Assert.Contains("chrome://settings", values);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ApplyWhitelistAsync_WritesEveryWildcardSpellingAsPlainHost_NeverBracketWildcard()
    {
        // T013 DEFECT-2: Chromium rejects "[*.]host" in URLAllowlist ("Policy parsing error"). SITE-002 / I3: "*.host",
        // "[*.]host" and "host" all mean the host and its subdomains, so each is written as the plain host.
        using var scope = new RegistryPolicyScope();
        var sut = new ChromePolicyRegistry(scope.PolicyPath);

        await sut.ApplyWhitelistAsync(["*.example.org", "[*.]example.net", "example.com", "*.example.com", "[*.]example.com"]);

        using var allowList = Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist");
        Assert.NotNull(allowList);

        var values = allowList!
            .GetValueNames()
            .Select(name => allowList.GetValue(name)?.ToString())
            .Cast<string>()
            .ToList();

        Assert.Equal(3, values.Count);
        Assert.Contains("example.org", values);
        Assert.Contains("example.net", values);
        Assert.Contains("example.com", values);
        Assert.DoesNotContain(values, v => v.Contains('*') || v.Contains('[') || v.Contains(']'));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ClearWhitelistAsync_RemovesAllowAndBlockSubkeys()
    {
        using var scope = new RegistryPolicyScope();
        var sut = new ChromePolicyRegistry(scope.PolicyPath);

        await sut.ApplyWhitelistAsync(["example.com"]);
        await sut.ClearWhitelistAsync();

        using var policyKey = Registry.CurrentUser.OpenSubKey(scope.PolicyPath);
        Assert.NotNull(policyKey);
        Assert.Null(policyKey!.OpenSubKey("URLAllowlist"));
        Assert.Null(policyKey.OpenSubKey("URLBlocklist"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ApplyAndClear_Throw_WhenCancellationAlreadyRequested()
    {
        using var scope = new RegistryPolicyScope();
        var sut = new ChromePolicyRegistry(scope.PolicyPath);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => sut.ApplyWhitelistAsync(["example.com"], cts.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => sut.ClearWhitelistAsync(cts.Token));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ApplyAndClear_RestorePreexistingPoliciesWithAllValueKindsAndNestedKeys_WhilePreservingSiblings()
    {
        using var scope = new RegistryPolicyScope();
        using (var policyKey = Registry.CurrentUser.CreateSubKey(scope.PolicyPath, writable: true)!)
        {
            policyKey.SetValue("HomepageLocation", "https://corp.example", RegistryValueKind.String);
            using var siblingSubKey = policyKey.CreateSubKey("ExtensionSettings", writable: true)!;
            siblingSubKey.SetValue("InstallForceList", "ext123", RegistryValueKind.String);

            using var blockList = policyKey.CreateSubKey("URLBlocklist", writable: true)!;
            blockList.SetValue("", "default-block", RegistryValueKind.String);
            blockList.SetValue("1", "social.example", RegistryValueKind.String);
            blockList.SetValue("Expanded", @"%SystemRoot%\system32", RegistryValueKind.ExpandString);
            blockList.SetValue("Count", 42, RegistryValueKind.DWord);
            blockList.SetValue("BigCount", 42_000_000_000L, RegistryValueKind.QWord);
            blockList.SetValue("Multi", new[] { "a.example", "b.example" }, RegistryValueKind.MultiString);
            blockList.SetValue("Raw", new byte[] { 1, 2, 3, 4 }, RegistryValueKind.Binary);

            using var nested = blockList.CreateSubKey("NestedMetadata", writable: true)!;
            nested.SetValue("Source", "Admin", RegistryValueKind.String);
        }

        var sut = new ChromePolicyRegistry(scope.PolicyPath);
        await sut.ApplyWhitelistAsync(["wikipedia.org"]);

        // Backup must live outside the browser policy key itself.
        Assert.DoesNotContain(scope.PolicyPath + @"\", sut.BackupKeyPath, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith($@"{scope.RootPath}\FocusManagerPolicyBackups\", sut.BackupKeyPath, StringComparison.OrdinalIgnoreCase);

        using (var activePolicyKey = Registry.CurrentUser.OpenSubKey(scope.PolicyPath)!)
        {
            Assert.Equal("https://corp.example", activePolicyKey.GetValue("HomepageLocation"));
            using var sibling = activePolicyKey.OpenSubKey("ExtensionSettings");
            Assert.Equal("ext123", sibling?.GetValue("InstallForceList"));

            using var activeBlockList = activePolicyKey.OpenSubKey("URLBlocklist")!;
            Assert.Equal("*", activeBlockList.GetValue("1"));
            Assert.Null(activeBlockList.GetValue("Count"));
            Assert.Null(activeBlockList.OpenSubKey("NestedMetadata"));
        }

        await sut.ClearWhitelistAsync();

        using var restoredPolicyKey = Registry.CurrentUser.OpenSubKey(scope.PolicyPath)!;
        Assert.Equal("https://corp.example", restoredPolicyKey.GetValue("HomepageLocation"));
        Assert.Equal("ext123", restoredPolicyKey.OpenSubKey("ExtensionSettings")?.GetValue("InstallForceList"));

        // URLAllowlist did not exist originally and must be deleted.
        Assert.Null(restoredPolicyKey.OpenSubKey("URLAllowlist"));

        using var restoredBlockList = restoredPolicyKey.OpenSubKey("URLBlocklist")!;
        Assert.NotNull(restoredBlockList);
        Assert.Equal("default-block", restoredBlockList.GetValue(""));
        Assert.Equal("social.example", restoredBlockList.GetValue("1"));
        Assert.Equal(RegistryValueKind.ExpandString, restoredBlockList.GetValueKind("Expanded"));
        Assert.Equal(@"%SystemRoot%\system32", restoredBlockList.GetValue("Expanded", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(RegistryValueKind.DWord, restoredBlockList.GetValueKind("Count"));
        Assert.Equal(42, restoredBlockList.GetValue("Count"));
        Assert.Equal(RegistryValueKind.QWord, restoredBlockList.GetValueKind("BigCount"));
        Assert.Equal(42_000_000_000L, restoredBlockList.GetValue("BigCount"));
        Assert.Equal(RegistryValueKind.MultiString, restoredBlockList.GetValueKind("Multi"));
        Assert.Equal(new[] { "a.example", "b.example" }, restoredBlockList.GetValue("Multi"));
        Assert.Equal(RegistryValueKind.Binary, restoredBlockList.GetValueKind("Raw"));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, (byte[]?)restoredBlockList.GetValue("Raw"));
        Assert.Equal("Admin", restoredBlockList.OpenSubKey("NestedMetadata")?.GetValue("Source"));

        // Backup key is deleted after restoration succeeds.
        Assert.Null(Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task RepeatedApplyAndInstanceRecreation_PreserveOriginalBackupAndRestoreOnClear()
    {
        using var scope = new RegistryPolicyScope();
        using (var allowList = Registry.CurrentUser.CreateSubKey($@"{scope.PolicyPath}\URLAllowlist", writable: true)!)
        {
            allowList.SetValue("1", "original.example", RegistryValueKind.String);
        }

        var firstInstance = new ChromePolicyRegistry(scope.PolicyPath);
        await firstInstance.ApplyWhitelistAsync(["first-focus.example"]);

        // Recreate instance between applies: original backup must not be overwritten by first-focus.example.
        var secondInstance = new ChromePolicyRegistry(scope.PolicyPath);
        await secondInstance.ApplyWhitelistAsync(["second-focus.example"]);

        using (var allowList = Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist")!)
        {
            Assert.Equal("second-focus.example", allowList.GetValue("1"));
        }

        // Recreate instance again for clear.
        var thirdInstance = new ChromePolicyRegistry(scope.PolicyPath);
        await thirdInstance.ClearWhitelistAsync();

        using var restoredAllowList = Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist")!;
        Assert.Equal("original.example", restoredAllowList.GetValue("1"));
        Assert.Null(Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLBlocklist"));

        // Repeated Clear after restore is harmless.
        await thirdInstance.ClearWhitelistAsync();
        using var stillRestored = Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist")!;
        Assert.Equal("original.example", stillRestored.GetValue("1"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task UncommittedBackup_DoesNotCauseDestructiveClear_AndIsReplacedOnNextApply()
    {
        using var scope = new RegistryPolicyScope();
        using (var blockList = Registry.CurrentUser.CreateSubKey($@"{scope.PolicyPath}\URLBlocklist", writable: true)!)
        {
            blockList.SetValue("1", "original-block.example", RegistryValueKind.String);
        }

        var sut = new ChromePolicyRegistry(scope.PolicyPath);

        // Simulate an interrupted backup without the Committed marker.
        using (var incompleteBackup = Registry.CurrentUser.CreateSubKey(sut.BackupKeyPath, writable: true)!)
        {
            incompleteBackup.SetValue("PolicyPath", scope.PolicyPath, RegistryValueKind.String);
            using var managed = incompleteBackup.CreateSubKey(@"ManagedSubKeys\0", writable: true)!;
            managed.SetValue("RelativePath", "URLBlocklist", RegistryValueKind.String);
            managed.SetValue("Existed", 0, RegistryValueKind.DWord);
        }

        // Clear must ignore the uncommitted backup and leave live policies untouched.
        await sut.ClearWhitelistAsync();
        Assert.Null(Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath));
        using (var blockListAfterClear = Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLBlocklist")!)
        {
            Assert.Equal("original-block.example", blockListAfterClear.GetValue("1"));
        }

        // Re-seed an uncommitted backup and verify Apply discards it and snapshots the live state.
        using (var incompleteBackup = Registry.CurrentUser.CreateSubKey(sut.BackupKeyPath, writable: true)!)
        {
            incompleteBackup.SetValue("Committed", 0, RegistryValueKind.DWord);
        }

        await sut.ApplyWhitelistAsync(["study.example"]);
        await sut.ClearWhitelistAsync();

        using var restoredBlockList = Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLBlocklist")!;
        Assert.Equal("original-block.example", restoredBlockList.GetValue("1"));
    }

    [Fact]
    public void ResolveBackupRootPath_UsesOutsidePoliciesRootForRealPolicies_AndScopedSiblingForTests()
    {
        var realBackupRoot = RegistryPolicyBackup.ResolveBackupRootPath(@"Software\Policies\Google\Chrome", explicitBackupRootPath: null);
        Assert.Equal(RegistryPolicyBackup.DefaultBackupRootPath, realBackupRoot);
        Assert.False(realBackupRoot.StartsWith(@"Software\Policies\", StringComparison.OrdinalIgnoreCase));

        var testBackupRoot = RegistryPolicyBackup.ResolveBackupRootPath(@"Software\FocusManager.Tests\abc\ChromePolicy", explicitBackupRootPath: null);
        Assert.Equal(@"Software\FocusManager.Tests\abc\FocusManagerPolicyBackups", testBackupRoot);

        var prefixedTestBackupRoot = RegistryPolicyBackup.ResolveBackupRootPath(@"Software\FocusManager.Tests\abc\Software\Policies\Google\Chrome", explicitBackupRootPath: null);
        Assert.Equal(@"Software\FocusManager.Tests\abc\FocusManagerPolicyBackups", prefixedTestBackupRoot);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ApplyWhitelistAsync_WhenBackupCreationFails_LeavesLivePoliciesUntouched()
    {
        using var scope = new RegistryPolicyScope();
        using (var blockList = Registry.CurrentUser.CreateSubKey($@"{scope.PolicyPath}\URLBlocklist", writable: true)!)
        {
            blockList.SetValue("1", "original.example", RegistryValueKind.String);
        }

        // Exceeds Windows Registry key path limit so backup creation throws without mutating live keys.
        var invalidBackupRoot = $@"{scope.RootPath}\{new string('a', 300)}";
        var sut = new ChromePolicyRegistry(scope.PolicyPath, invalidBackupRoot);

        await Assert.ThrowsAnyAsync<Exception>(() => sut.ApplyWhitelistAsync(["study.example"]));

        using var blockListAfterFailure = Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLBlocklist")!;
        Assert.Equal("original.example", blockListAfterFailure.GetValue("1"));
        Assert.Null(Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist"));
    }

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData("missing-existed")]
    [InlineData("invalid-existed-value")]
    [InlineData("invalid-existed-kind")]
    [InlineData("tampered-relative-path")]
    [InlineData("duplicate-relative-path")]
    [InlineData("wrong-entry-count-missing")]
    [InlineData("wrong-entry-count-extra")]
    [InlineData("missing-snapshot")]
    [InlineData("missing-snapshot-values")]
    public async Task ClearWhitelistAsync_WhenCommittedBackupIsMalformed_ThrowsAndRetainsLiveKeysAndBackup(string corruptionMode)
    {
        using var scope = new RegistryPolicyScope();
        using (var blockList = Registry.CurrentUser.CreateSubKey($@"{scope.PolicyPath}\URLBlocklist", writable: true)!)
        {
            blockList.SetValue("1", "live-block.example", RegistryValueKind.String);
        }

        var sut = new ChromePolicyRegistry(scope.PolicyPath);
        await sut.ApplyWhitelistAsync(["active.example"]);

        using (var backupKey = Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath, writable: true)!)
        {
            using var managedSubKeys = backupKey.OpenSubKey("ManagedSubKeys", writable: true)!;
            switch (corruptionMode)
            {
                case "missing-existed":
                    using (var entry0 = managedSubKeys.OpenSubKey("0", writable: true)!)
                    {
                        entry0.DeleteValue("Existed", throwOnMissingValue: true);
                    }
                    break;
                case "invalid-existed-value":
                    using (var entry0 = managedSubKeys.OpenSubKey("0", writable: true)!)
                    {
                        entry0.SetValue("Existed", 2, RegistryValueKind.DWord);
                    }
                    break;
                case "invalid-existed-kind":
                    using (var entry0 = managedSubKeys.OpenSubKey("0", writable: true)!)
                    {
                        entry0.SetValue("Existed", "1", RegistryValueKind.String);
                    }
                    break;
                case "tampered-relative-path":
                    using (var entry1 = managedSubKeys.OpenSubKey("1", writable: true)!)
                    {
                        entry1.SetValue("RelativePath", "ExtensionSettings", RegistryValueKind.String);
                    }
                    break;
                case "duplicate-relative-path":
                    using (var entry1 = managedSubKeys.OpenSubKey("1", writable: true)!)
                    {
                        entry1.SetValue("RelativePath", "URLBlocklist", RegistryValueKind.String);
                    }
                    break;
                case "wrong-entry-count-missing":
                    managedSubKeys.DeleteSubKeyTree("1", throwOnMissingSubKey: true);
                    break;
                case "wrong-entry-count-extra":
                    using (var extra = managedSubKeys.CreateSubKey("2", writable: true)!)
                    {
                        extra.SetValue("RelativePath", "ExtraKey", RegistryValueKind.String);
                        extra.SetValue("Existed", 0, RegistryValueKind.DWord);
                    }
                    break;
                case "missing-snapshot":
                    using (var entry0 = managedSubKeys.OpenSubKey("0", writable: true)!)
                    {
                        entry0.DeleteSubKeyTree("Snapshot", throwOnMissingSubKey: true);
                    }
                    break;
                case "missing-snapshot-values":
                    using (var snapshot0 = managedSubKeys.OpenSubKey(@"0\Snapshot", writable: true)!)
                    {
                        snapshot0.DeleteSubKeyTree("Values", throwOnMissingSubKey: true);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(corruptionMode));
            }
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.ClearWhitelistAsync());

        // Live keys must remain completely untouched (even entry 0 when entry 1 is corrupted),
        // and the malformed backup key must be retained for inspection/recovery.
        Assert.Equal("*", Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLBlocklist")?.GetValue("1"));
        Assert.Equal("active.example", Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist")?.GetValue("1"));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey(sut.BackupKeyPath));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ClearWhitelistAsync_WhenExistedIsZeroWithPresentSnapshot_ThrowsAndRetainsLiveKeysAndSnapshot()
    {
        using var scope = new RegistryPolicyScope();
        using (var blockList = Registry.CurrentUser.CreateSubKey($@"{scope.PolicyPath}\URLBlocklist", writable: true)!)
        {
            blockList.SetValue("1", "preexisting.example", RegistryValueKind.String);
        }

        var sut = new ChromePolicyRegistry(scope.PolicyPath);
        await sut.ApplyWhitelistAsync(["active.example"]);

        using (var entry0 = Registry.CurrentUser.OpenSubKey($@"{sut.BackupKeyPath}\ManagedSubKeys\0", writable: true)!)
        {
            entry0.SetValue("Existed", 0, RegistryValueKind.DWord);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.ClearWhitelistAsync());

        Assert.Equal("*", Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLBlocklist")?.GetValue("1"));
        Assert.Equal("active.example", Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist")?.GetValue("1"));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey($@"{sut.BackupKeyPath}\ManagedSubKeys\0\Snapshot"));
    }

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData("delete-schema-version")]
    [InlineData("tamper-relative-path")]
    public async Task ApplyWhitelistAsync_WhenExistingCommittedBackupIsMalformed_ThrowsBeforeMutatingAndRetainsBackup(string corruptionMode)
    {
        using var scope = new RegistryPolicyScope();
        var sut = new ChromePolicyRegistry(scope.PolicyPath);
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
                entry1.SetValue("RelativePath", "TamperedKey", RegistryValueKind.String);
            }
        }

        var recreated = new ChromePolicyRegistry(scope.PolicyPath);
        await Assert.ThrowsAsync<InvalidOperationException>(() => recreated.ApplyWhitelistAsync(["second.example"]));

        Assert.Equal("first.example", Registry.CurrentUser.OpenSubKey($@"{scope.PolicyPath}\URLAllowlist")?.GetValue("1"));
        Assert.NotNull(Registry.CurrentUser.OpenSubKey(recreated.BackupKeyPath));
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
