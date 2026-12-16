using Microsoft.Win32;
using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows;

[SupportedOSPlatform("windows")]
public sealed class ChromePolicyRegistry : IStatefulBrowserPolicyRegistry
{
    private const string DefaultChromePolicyPath = @"Software\Policies\Google\Chrome";
    private const string UrlAllowListKeyName = "URLAllowlist";
    private const string UrlBlockListKeyName = "URLBlocklist";
    private static readonly string[] ManagedSubKeyNames = [UrlBlockListKeyName, UrlAllowListKeyName];

    private readonly string _chromePolicyPath;
    private readonly RegistryPolicyBackup _backup;

    public ChromePolicyRegistry()
        : this(policyPath: null, backupRootPath: null)
    {
    }

    public ChromePolicyRegistry(string? policyPath)
        : this(policyPath, backupRootPath: null)
    {
    }

    public ChromePolicyRegistry(string? policyPath, string? backupRootPath)
    {
        var rawPath = string.IsNullOrWhiteSpace(policyPath)
            ? DefaultChromePolicyPath
            : policyPath;

        _chromePolicyPath = RegistryPolicyBackup.NormalizeRegistryPath(rawPath);
        _backup = new RegistryPolicyBackup(_chromePolicyPath, backupRootPath);
    }

    internal string BackupKeyPath => _backup.BackupKeyPath;

    bool IStatefulBrowserPolicyRegistry.HasCommittedBackup() => _backup.HasCommittedBackup();

    public Task ApplyWhitelistAsync(IReadOnlyCollection<string> allowedHosts, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);
        cancellationToken.ThrowIfCancellationRequested();

        var createdNewBackup = _backup.EnsureCommittedBackup(
            ManagedSubKeyNames,
            optionalParentPresenceRelativePath: null,
            cancellationToken);

        try
        {
            using var chromePolicyKey = Registry.CurrentUser.CreateSubKey(_chromePolicyPath, writable: true)
                ?? throw new InvalidOperationException($"Unable to open or create registry policy key '{_chromePolicyPath}'.");

            using var blockListKey = chromePolicyKey.CreateSubKey(UrlBlockListKeyName, writable: true)
                ?? throw new InvalidOperationException($@"Unable to open or create registry policy key '{_chromePolicyPath}\{UrlBlockListKeyName}'.");
            using var allowListKey = chromePolicyKey.CreateSubKey(UrlAllowListKeyName, writable: true)
                ?? throw new InvalidOperationException($@"Unable to open or create registry policy key '{_chromePolicyPath}\{UrlAllowListKeyName}'.");

            RegistryPolicyHelpers.ClearKeyContents(blockListKey);
            RegistryPolicyHelpers.ClearKeyContents(allowListKey);

            // Block everything, then explicitly allow whitelist entries.
            blockListKey.SetValue("1", "*", RegistryValueKind.String);

            var normalizedRules = allowedHosts
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(NormalizeAllowRule)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (var i = 0; i < normalizedRules.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = (i + 1).ToString();
                allowListKey.SetValue(name, normalizedRules[i], RegistryValueKind.String);
            }

            return Task.CompletedTask;
        }
        catch
        {
            if (createdNewBackup)
            {
                try
                {
                    _backup.RestoreAndDeleteBackup(
                        ManagedSubKeyNames,
                        optionalParentPresenceRelativePath: null,
                        CancellationToken.None);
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
        _backup.RestoreAndDeleteBackup(
            ManagedSubKeyNames,
            optionalParentPresenceRelativePath: null,
            cancellationToken);
        return Task.CompletedTask;
    }

    private static string NormalizeAllowRule(string value)
    {
        var trimmed = value.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return string.Empty;
        }

        // SITE-002 / decision I3: "host" and "*.host" both mean the host and all its subdomains. In Chromium's URL
        // filter format a plain host already matches its subdomains. The "[*.]host" form is rejected by URLAllowlist
        // ("Policy parsing error", T013 DEFECT-2), so both wildcard spellings are written as the plain host.
        if (trimmed.StartsWith("*.", StringComparison.Ordinal))
        {
            return trimmed[2..];
        }

        if (trimmed.StartsWith("[*.]", StringComparison.Ordinal))
        {
            return trimmed[4..];
        }

        // Preserve full scheme rules and chrome:// rules as-is.
        if (trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.StartsWith("chrome://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return trimmed;
    }
}
