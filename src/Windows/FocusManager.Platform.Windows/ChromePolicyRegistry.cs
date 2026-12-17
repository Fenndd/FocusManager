using Microsoft.Win32;
using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows;

[SupportedOSPlatform("windows")]
public sealed class ChromePolicyRegistry : IStatefulBrowserPolicyRegistry
{
    private const string DefaultChromePolicyPath = @"Software\Policies\Google\Chrome";
    private static readonly string[] ManagedSubKeyNames = [ChromiumPolicyWritePlan.BlockListKey, ChromiumPolicyWritePlan.AllowListKey];

    private readonly IChromiumPolicyStore _store;

    public ChromePolicyRegistry()
        : this(policyPath: null, backupRootPath: null)
    {
    }

    public ChromePolicyRegistry(string? policyPath)
        : this(policyPath, backupRootPath: null)
    {
    }

    public ChromePolicyRegistry(string? policyPath, string? backupRootPath)
        : this(new CurrentUserChromiumPolicyStore(
            string.IsNullOrWhiteSpace(policyPath) ? DefaultChromePolicyPath : policyPath,
            backupRootPath))
    {
    }

    internal ChromePolicyRegistry(IChromiumPolicyStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    internal string BackupKeyPath => _store.BackupKeyPath;

    bool IStatefulBrowserPolicyRegistry.HasCommittedBackup() => _store.HasCommittedBackup();

    public Task ApplyWhitelistAsync(IReadOnlyCollection<string> allowedHosts, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);
        cancellationToken.ThrowIfCancellationRequested();

        return ApplyPolicyAsync(ChromiumPolicyWritePlan.ForWhitelist(allowedHosts), cancellationToken);
    }

    /// <summary>
    /// Writes a prepared pair of lists. Production currently calls this only through the supported
    /// whitelist path; it does not register unverified policy candidates or infer browser support.
    /// </summary>
    internal Task ApplyPolicyAsync(ChromiumPolicyWritePlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        cancellationToken.ThrowIfCancellationRequested();

        var createdNewBackup = _store.EnsureCommittedBackup(ManagedSubKeyNames, cancellationToken);
        try
        {
            _store.ReplaceLists(plan, cancellationToken);
            return Task.CompletedTask;
        }
        catch
        {
            if (createdNewBackup)
            {
                try
                {
                    _store.RestoreAndDeleteBackup(ManagedSubKeyNames, CancellationToken.None);
                }
                catch
                {
                    // Best-effort rollback only; preserve the original failure.
                }
            }

            throw;
        }
    }

    public Task ClearWhitelistAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _store.RestoreAndDeleteBackup(ManagedSubKeyNames, cancellationToken);
        return Task.CompletedTask;
    }

    private sealed class CurrentUserChromiumPolicyStore : IChromiumPolicyStore
    {
        private readonly RegistryPolicyBackup _backup;
        private readonly string _policyPath;

        public CurrentUserChromiumPolicyStore(string policyPath, string? backupRootPath)
        {
            _backup = new RegistryPolicyBackup(policyPath, backupRootPath);
            _policyPath = _backup.NormalizedPolicyPath;
        }

        public string BackupKeyPath => _backup.BackupKeyPath;

        public bool HasCommittedBackup() => _backup.HasCommittedBackup();

        public bool EnsureCommittedBackup(IReadOnlyList<string> managedSubKeys, CancellationToken cancellationToken) =>
            _backup.EnsureCommittedBackup(managedSubKeys, optionalParentPresenceRelativePath: null, cancellationToken);

        public void RestoreAndDeleteBackup(IReadOnlyList<string> managedSubKeys, CancellationToken cancellationToken) =>
            _backup.RestoreAndDeleteBackup(managedSubKeys, optionalParentPresenceRelativePath: null, cancellationToken);

        public void ReplaceLists(ChromiumPolicyWritePlan plan, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var policyKey = Registry.CurrentUser.CreateSubKey(_policyPath, writable: true)
                ?? throw new InvalidOperationException($"Unable to open or create registry policy key '{_policyPath}'.");
            using var blockList = OpenList(policyKey, ChromiumPolicyWritePlan.BlockListKey);
            using var allowList = OpenList(policyKey, ChromiumPolicyWritePlan.AllowListKey);

            plan.ReplaceLists(
                blockList,
                allowList,
                RegistryPolicyHelpers.ClearKeyContents,
                static (list, number, value) => list.SetValue(number.ToString(), value, RegistryValueKind.String),
                cancellationToken);
        }

        private RegistryKey OpenList(RegistryKey parent, string leaf) =>
            parent.CreateSubKey(leaf, writable: true)
            ?? throw new InvalidOperationException($@"Unable to open or create registry policy key '{_policyPath}\{leaf}'.");
    }
}
