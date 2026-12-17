using FocusManager.Platform.Windows;
using Xunit;

namespace FocusManager.Platform.Windows.Tests;

/// <summary>No Windows registry, process, policy or browser is opened by these tests.</summary>
public sealed class OperaPolicyCandidateTests
{
    private static BrowserPolicyCandidate Candidate => BrowserPolicyCatalog.OperaCandidate;
    private static string Allow => $@"{Candidate.PolicyRegistryPath}\URLAllowlist";
    private static string Block => $@"{Candidate.PolicyRegistryPath}\URLBlocklist";

    [Fact]
    public void Candidate_IsOneChromiumFamilyAndNotAnActivePolicyTarget()
    {
        Assert.Equal("opera", Candidate.Id);
        Assert.Equal("Opera / Opera GX", Candidate.DisplayName);
        Assert.Equal(BrowserPolicyKind.Chromium, Candidate.PolicyKind);
        Assert.Equal(@"Software\Policies\OperaSoftware\Opera", Candidate.PolicyRegistryPath);
        Assert.DoesNotContain(BrowserPolicyCatalog.SupportedBrowsers, item =>
            item.Id == Candidate.Id || item.PolicyRegistryPath.Equals(Candidate.PolicyRegistryPath, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(@"C:\Programs\Opera Stable\opera.exe", "opera")]
    [InlineData(@"C:\Programs\Opera GX\opera.exe", "opera")]
    [InlineData(@"C:\Programs\Opera Stable\launcher.exe", "opera-launcher")]
    [InlineData(@"C:\Programs\Opera GX\launcher.exe", "opera-launcher")]
    public void UnverifiedFamily_RetainsExistingUnsupportedFallback(string executable, string expected)
    {
        Assert.False(BrowserPolicyCatalog.IsSupportedBrowserExecutable(executable));
        Assert.True(BrowserPolicyCatalog.TryMatchUnsupportedBrowser(executable, out var match));
        Assert.Equal(expected, match?.Id);
    }

    [Fact]
    public void AnUnrelatedLauncher_IsNotClassifiedAsOpera()
    {
        Assert.False(BrowserPolicyCatalog.TryMatchUnsupportedBrowser(@"C:\Programs\Another App\launcher.exe", out _));
    }

    [Fact]
    public async Task WhitelistWritesWildcardAndKeepsPathExceptions()
    {
        var store = new TestPolicyStore(Candidate.PolicyRegistryPath);
        var writer = new ChromePolicyRegistry(store);

        await writer.ApplyWhitelistAsync(["*.permit.invalid", " Permit.Invalid ", "", "https://exempt.invalid/only-this-path"]);

        Assert.Equal(new[] { "*" }, store.Keys[Block]);
        Assert.Equal(new[] { "permit.invalid", "https://exempt.invalid/only-this-path" }, store.Keys[Allow]);
        Assert.Equal(new[] { "backup", "replace" }, store.Operations);
        Assert.True(((IStatefulBrowserPolicyRegistry)writer).HasCommittedBackup());
    }

    [Fact]
    public async Task NativeBlocklistPlan_KeepsSpecificBlockedPathsAndAllowExceptions()
    {
        var store = new TestPolicyStore(Candidate.PolicyRegistryPath);
        var writer = new ChromePolicyRegistry(store);

        // These are raw candidate Chromium values. This is not a browser matching test.
        await writer.ApplyPolicyAsync(new ChromiumPolicyWritePlan(
            ["blocked.invalid", "https://example.invalid/restricted"], ["https://example.invalid/restricted/exception"]));

        Assert.Equal(new[] { "blocked.invalid", "https://example.invalid/restricted" }, store.Keys[Block]);
        Assert.Equal(new[] { "https://example.invalid/restricted/exception" }, store.Keys[Allow]);
    }

    [Fact]
    public async Task ReapplyAndClear_RestoreOriginalListsAndDoNotTouchOtherPolicies()
    {
        var store = new TestPolicyStore(Candidate.PolicyRegistryPath);
        var writer = new ChromePolicyRegistry(store);
        var preference = $@"{Candidate.PolicyRegistryPath}\Unrelated";
        const string sibling = @"Software\Policies\Google\Chrome\URLAllowlist";
        store.Keys[Block] = ["original.invalid"];
        store.Keys[preference] = ["foreign-preference"];
        store.Keys[sibling] = ["unchanged.invalid"];

        await writer.ClearWhitelistAsync(); // Nothing captured yet: preserve all original state.
        Assert.Equal(new[] { "original.invalid" }, store.Keys[Block]);
        await writer.ApplyWhitelistAsync(["first.invalid"]);
        await writer.ApplyPolicyAsync(new ChromiumPolicyWritePlan(["second.invalid/path"], []));

        Assert.Equal(new[] { "second.invalid/path" }, store.Keys[Block]);
        Assert.Empty(store.Keys[Allow]);
        Assert.Equal(1, store.CreatedBackups);

        await writer.ClearWhitelistAsync();
        await writer.ClearWhitelistAsync();

        Assert.Equal(new[] { "original.invalid" }, store.Keys[Block]);
        Assert.False(store.Keys.ContainsKey(Allow)); // Originally absent, not an empty surviving list.
        Assert.Equal(new[] { "foreign-preference" }, store.Keys[preference]);
        Assert.Equal(new[] { "unchanged.invalid" }, store.Keys[sibling]);
        Assert.False(((IStatefulBrowserPolicyRegistry)writer).HasCommittedBackup());
    }

    [Fact]
    public async Task InterruptedFirstWrite_UsesCommittedBackupToUndoPartialMutation()
    {
        var store = new TestPolicyStore(Candidate.PolicyRegistryPath) { FailAfterBlockWrite = true };
        var writer = new ChromePolicyRegistry(store);
        store.Keys[Block] = ["original.invalid"];
        store.Keys[Allow] = ["original-exception.invalid"];

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => writer.ApplyWhitelistAsync(["new.invalid"]));

        Assert.Equal("Synthetic write failure.", error.Message);
        Assert.Equal(new[] { "backup", "replace", "restore" }, store.Operations);
        Assert.Equal(new[] { "original.invalid" }, store.Keys[Block]);
        Assert.Equal(new[] { "original-exception.invalid" }, store.Keys[Allow]);
        Assert.False(((IStatefulBrowserPolicyRegistry)writer).HasCommittedBackup());
    }

    [Fact]
    public async Task CancelledApply_DoesNotOpenABackupOrChangePolicies()
    {
        var store = new TestPolicyStore(Candidate.PolicyRegistryPath);
        var writer = new ChromePolicyRegistry(store);
        store.Keys[Block] = ["original.invalid"];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => writer.ApplyWhitelistAsync(["new.invalid"], cancellation.Token));

        Assert.Empty(store.Operations);
        Assert.Equal(new[] { "original.invalid" }, store.Keys[Block]);
        Assert.False(store.Keys.ContainsKey(Allow));
    }

    [Fact]
    public async Task CancellationDuringReapply_InstallsBlockBeforeAllowAndPreservesOriginalBackup()
    {
        var store = new TestPolicyStore(Candidate.PolicyRegistryPath);
        var writer = new ChromePolicyRegistry(store);
        store.Keys[Block] = ["original.invalid"];
        store.Keys[Allow] = ["original-exception.invalid"];
        await writer.ApplyWhitelistAsync(["active-exception.invalid"]);
        store.ListMutations.Clear();

        using var cancellation = new CancellationTokenSource();
        // Cancel exactly after clearing the blocklist, when a check before writing "*" would
        // leave no block rule. This uses the same replacement sequence as the registry adapter.
        store.AfterClearingBlock = cancellation.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => writer.ApplyWhitelistAsync(["replacement-exception.invalid"], cancellation.Token));

        Assert.Equal(new[] { "clear block", "clear allow", "write block 1" }, store.ListMutations);
        Assert.Equal(new[] { "*" }, store.Keys[Block]);
        Assert.Empty(store.Keys[Allow]);
        Assert.Equal(1, store.CreatedBackups);
        Assert.True(((IStatefulBrowserPolicyRegistry)writer).HasCommittedBackup());
        Assert.DoesNotContain("restore", store.Operations);

        await writer.ClearWhitelistAsync();

        Assert.Equal(new[] { "original.invalid" }, store.Keys[Block]);
        Assert.Equal(new[] { "original-exception.invalid" }, store.Keys[Allow]);
        Assert.False(((IStatefulBrowserPolicyRegistry)writer).HasCommittedBackup());
    }

    private sealed class TestPolicyStore(string policyPath) : IChromiumPolicyStore
    {
        private Dictionary<string, string[]?>? _backup;
        public Dictionary<string, string[]> Keys { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Operations { get; } = [];
        public List<string> ListMutations { get; } = [];
        public Action? AfterClearingBlock { get; set; }
        public int CreatedBackups { get; private set; }
        public bool FailAfterBlockWrite { get; init; }
        public string BackupKeyPath => "in-memory";
        public bool HasCommittedBackup() => _backup is not null;

        public bool EnsureCommittedBackup(IReadOnlyList<string> managedSubKeys, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(new[] { "URLBlocklist", "URLAllowlist" }, managedSubKeys);
            if (_backup is not null)
            {
                return false;
            }

            Operations.Add("backup");
            CreatedBackups++;
            _backup = managedSubKeys.Select(Absolute)
                .ToDictionary(key => key, key => Keys.GetValueOrDefault(key)?.ToArray(), StringComparer.OrdinalIgnoreCase);
            return true;
        }

        public void ReplaceLists(ChromiumPolicyWritePlan plan, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.True(HasCommittedBackup());
            Operations.Add("replace");
            plan.ReplaceLists(
                ChromiumPolicyWritePlan.BlockListKey,
                ChromiumPolicyWritePlan.AllowListKey,
                ClearList,
                WriteListValue,
                cancellationToken);
        }

        private void ClearList(string list)
        {
            var isBlock = list == ChromiumPolicyWritePlan.BlockListKey;

            Keys[Absolute(list)] = [];
            ListMutations.Add(isBlock ? "clear block" : "clear allow");
            if (isBlock)
            {
                AfterClearingBlock?.Invoke();
            }
        }

        private void WriteListValue(string list, int number, string value)
        {
            if (list == ChromiumPolicyWritePlan.AllowListKey && FailAfterBlockWrite)
            {
                throw new InvalidOperationException("Synthetic write failure.");
            }

            var path = Absolute(list);
            var prior = Keys[path];
            Assert.Equal(prior.Length + 1, number);
            Keys[path] = [.. prior, value];
            var kind = list == ChromiumPolicyWritePlan.BlockListKey ? "block" : "allow";
            ListMutations.Add($"write {kind} {number}");
        }

        public void RestoreAndDeleteBackup(IReadOnlyList<string> managedSubKeys, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(new[] { "URLBlocklist", "URLAllowlist" }, managedSubKeys);
            if (_backup is null)
            {
                return;
            }

            Operations.Add("restore");
            foreach (var (key, values) in _backup)
            {
                if (values is null)
                {
                    Keys.Remove(key);
                }
                else
                {
                    Keys[key] = values;
                }
            }

            _backup = null;
        }

        private string Absolute(string section) => $@"{policyPath}\{section}";
    }
}
