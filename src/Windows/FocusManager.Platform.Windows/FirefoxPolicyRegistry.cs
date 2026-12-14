using Microsoft.Win32;
using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows;

/// <summary>
/// Manages Mozilla Firefox Enterprise <c>WebsiteFilter</c> policies under HKCU.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class FirefoxPolicyRegistry : IStatefulBrowserPolicyRegistry
{
    private const string DefaultFirefoxPolicyPath = @"Software\Policies\Mozilla\Firefox";
    private const string WebsiteFilterKeyName = "WebsiteFilter";
    private const string BlockKeyName = "Block";
    private const string ExceptionsKeyName = "Exceptions";
    private const string AllUrlsPattern = "<all_urls>";
    private const int MaxWebsiteFilterEntries = 1000;

    private static readonly string[] ManagedSubKeyPaths =
    [
        $@"{WebsiteFilterKeyName}\{BlockKeyName}",
        $@"{WebsiteFilterKeyName}\{ExceptionsKeyName}"
    ];

    private static readonly HashSet<string> SupportedMatchSchemes =
    [
        "*",
        "http",
        "https",
        "ws",
        "wss",
        "ftp"
    ];

    private readonly string _firefoxPolicyPath;
    private readonly RegistryPolicyBackup _backup;

    public FirefoxPolicyRegistry()
        : this(policyPath: null, backupRootPath: null)
    {
    }

    public FirefoxPolicyRegistry(string? policyPath)
        : this(policyPath, backupRootPath: null)
    {
    }

    public FirefoxPolicyRegistry(string? policyPath, string? backupRootPath)
    {
        var rawPath = string.IsNullOrWhiteSpace(policyPath)
            ? DefaultFirefoxPolicyPath
            : policyPath;

        _firefoxPolicyPath = RegistryPolicyBackup.NormalizeRegistryPath(rawPath);
        _backup = new RegistryPolicyBackup(_firefoxPolicyPath, backupRootPath);
    }

    internal string BackupKeyPath => _backup.BackupKeyPath;

    bool IStatefulBrowserPolicyRegistry.HasCommittedBackup() => _backup.HasCommittedBackup();

    public Task ApplyWhitelistAsync(IReadOnlyCollection<string> allowedHosts, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);
        cancellationToken.ThrowIfCancellationRequested();

        var createdNewBackup = _backup.EnsureCommittedBackup(
            ManagedSubKeyPaths,
            WebsiteFilterKeyName,
            cancellationToken);

        try
        {
            using var firefoxPolicyKey = Registry.CurrentUser.CreateSubKey(_firefoxPolicyPath, writable: true)
                ?? throw new InvalidOperationException($"Unable to open or create registry policy key '{_firefoxPolicyPath}'.");

            using var websiteFilterKey = firefoxPolicyKey.CreateSubKey(WebsiteFilterKeyName, writable: true)
                ?? throw new InvalidOperationException($@"Unable to open or create registry policy key '{_firefoxPolicyPath}\{WebsiteFilterKeyName}'.");

            using var blockKey = websiteFilterKey.CreateSubKey(BlockKeyName, writable: true)
                ?? throw new InvalidOperationException($@"Unable to open or create registry policy key '{_firefoxPolicyPath}\{WebsiteFilterKeyName}\{BlockKeyName}'.");
            using var exceptionsKey = websiteFilterKey.CreateSubKey(ExceptionsKeyName, writable: true)
                ?? throw new InvalidOperationException($@"Unable to open or create registry policy key '{_firefoxPolicyPath}\{WebsiteFilterKeyName}\{ExceptionsKeyName}'.");

            RegistryPolicyHelpers.ClearKeyContents(blockKey);
            RegistryPolicyHelpers.ClearKeyContents(exceptionsKey);

            // Firefox WebsiteFilter uses WebExtension match patterns; <all_urls> blocks all URLs,
            // and Exceptions carve out allowed hosts (matching apex + subdomains under SITE-002).
            blockKey.SetValue("1", AllUrlsPattern, RegistryValueKind.String);

            var normalizedExceptions = allowedHosts
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(NormalizeExceptionPattern)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxWebsiteFilterEntries)
                .ToList();

            for (var i = 0; i < normalizedExceptions.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                exceptionsKey.SetValue((i + 1).ToString(), normalizedExceptions[i], RegistryValueKind.String);
            }

            return Task.CompletedTask;
        }
        catch
        {
            if (createdNewBackup)
            {
                try
                {
                    _backup.RestoreAndDeleteBackup(ManagedSubKeyPaths, WebsiteFilterKeyName, CancellationToken.None);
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
        _backup.RestoreAndDeleteBackup(ManagedSubKeyPaths, WebsiteFilterKeyName, cancellationToken);
        return Task.CompletedTask;
    }

    internal static string NormalizeExceptionPattern(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        if (trimmed.Any(char.IsWhiteSpace))
        {
            return string.Empty;
        }

        if (trimmed == "*" ||
            string.Equals(trimmed, AllUrlsPattern, StringComparison.OrdinalIgnoreCase) ||
            trimmed == "*://*/*")
        {
            return AllUrlsPattern;
        }

        var candidate = trimmed;
        var schemeIndex = candidate.IndexOf("://", StringComparison.Ordinal);
        if (schemeIndex >= 0)
        {
            var scheme = candidate[..schemeIndex].ToLowerInvariant();
            if (!SupportedMatchSchemes.Contains(scheme))
            {
                // Ignore browser-internal schemes such as chrome:// or about: that are invalid in WebsiteFilter.
                return string.Empty;
            }

            candidate = candidate[(schemeIndex + 3)..];
        }

        candidate = candidate.Trim('/');
        if (string.IsNullOrEmpty(candidate))
        {
            return string.Empty;
        }

        var pathSeparatorIndex = candidate.IndexOf('/');
        if (pathSeparatorIndex >= 0)
        {
            candidate = candidate[..pathSeparatorIndex];
        }

        var portSeparatorIndex = candidate.IndexOf(':');
        if (portSeparatorIndex >= 0)
        {
            candidate = candidate[..portSeparatorIndex];
        }

        if (candidate.StartsWith("[*.]", StringComparison.Ordinal))
        {
            candidate = candidate[4..];
        }
        else if (candidate.StartsWith("*.", StringComparison.Ordinal))
        {
            candidate = candidate[2..];
        }

        candidate = candidate.TrimEnd('.');
        if (string.IsNullOrWhiteSpace(candidate) || candidate.Contains('*'))
        {
            return string.Empty;
        }

        // In WebExtension match patterns, *://*.example.com/* matches both example.com and all subdomains.
        return $"*://*.{candidate.ToLowerInvariant()}/*";
    }
}
