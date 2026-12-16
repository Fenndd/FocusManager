using System.Runtime.ExceptionServices;
using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows;

/// <summary>
/// Coordinates site-whitelist policy application and cleanup across all supported Windows browsers.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsBrowserPolicyRegistry : IBrowserPolicyRegistry
{
    private readonly IReadOnlyList<(SupportedBrowserDefinition Browser, IBrowserPolicyRegistry Writer)> _writers;

    public WindowsBrowserPolicyRegistry()
        : this(BrowserPolicyCatalog.SupportedBrowsers, backupRootPath: null)
    {
    }

    public WindowsBrowserPolicyRegistry(IEnumerable<SupportedBrowserDefinition> browsers)
        : this(browsers, backupRootPath: null)
    {
    }

    public WindowsBrowserPolicyRegistry(IEnumerable<SupportedBrowserDefinition> browsers, string? backupRootPath)
    {
        ArgumentNullException.ThrowIfNull(browsers);

        _writers = browsers
            .Select(browser => (browser, CreateWriter(browser, backupRootPath)))
            .ToList();
    }

    internal WindowsBrowserPolicyRegistry(IEnumerable<(SupportedBrowserDefinition Browser, IBrowserPolicyRegistry Writer)> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);

        _writers = writers.ToList();
    }

    /// <summary>The browsers whose policy this registry writes, in application order.</summary>
    public IReadOnlyList<SupportedBrowserDefinition> Browsers
        => _writers.Select(entry => entry.Browser).ToList();

    public static WindowsBrowserPolicyRegistry ForRegistryPrefix(string registryRootPrefix)
        => ForRegistryPrefix(registryRootPrefix, backupRootPath: null);

    public static WindowsBrowserPolicyRegistry ForRegistryPrefix(string registryRootPrefix, string? backupRootPath)
    {
        if (string.IsNullOrWhiteSpace(registryRootPrefix))
        {
            throw new ArgumentException("Registry root prefix must not be empty or whitespace.", nameof(registryRootPrefix));
        }

        var trimmedPrefix = RegistryPolicyBackup.NormalizeRegistryPath(registryRootPrefix);
        var resolvedBackupRoot = string.IsNullOrWhiteSpace(backupRootPath)
            ? $@"{trimmedPrefix}\FocusManagerPolicyBackups"
            : backupRootPath;

        var prefixedBrowsers = BrowserPolicyCatalog.SupportedBrowsers
            .Select(browser => browser with
            {
                PolicyRegistryPath = $@"{trimmedPrefix}\{browser.PolicyRegistryPath.TrimStart('\\')}"
            });

        return new WindowsBrowserPolicyRegistry(prefixedBrowsers, resolvedBackupRoot);
    }

    public async Task ApplyWhitelistAsync(IReadOnlyCollection<string> allowedHosts, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);
        cancellationToken.ThrowIfCancellationRequested();

        var newlyAppliedWriters = new List<IBrowserPolicyRegistry>(_writers.Count);

        try
        {
            foreach (var (_, writer) in _writers)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var hadCommittedBackupBeforeCall = writer is IStatefulBrowserPolicyRegistry stateful &&
                    stateful.HasCommittedBackup();

                await writer.ApplyWhitelistAsync(allowedHosts, cancellationToken);

                if (!hadCommittedBackupBeforeCall)
                {
                    newlyAppliedWriters.Add(writer);
                }
            }
        }
        catch
        {
            for (var i = newlyAppliedWriters.Count - 1; i >= 0; i--)
            {
                try
                {
                    await newlyAppliedWriters[i].ClearWhitelistAsync(CancellationToken.None);
                }
                catch
                {
                    // Best-effort rollback of newly applied writers; preserve original failure.
                }
            }

            throw;
        }
    }

    public async Task ClearWhitelistAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        List<Exception>? exceptions = null;
        foreach (var (_, writer) in _writers)
        {
            try
            {
                await writer.ClearWhitelistAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                exceptions ??= [];
                exceptions.Add(ex);
            }
        }

        if (exceptions is null)
        {
            return;
        }

        if (exceptions.Count == 1 || exceptions.All(static ex => ex is OperationCanceledException))
        {
            ExceptionDispatchInfo.Capture(exceptions[0]).Throw();
        }

        throw new AggregateException("Failed to clear one or more browser policies.", exceptions);
    }

    private static IBrowserPolicyRegistry CreateWriter(SupportedBrowserDefinition browser, string? backupRootPath)
    {
        return browser.PolicyKind switch
        {
            BrowserPolicyKind.Chromium => new ChromePolicyRegistry(browser.PolicyRegistryPath, backupRootPath),
            BrowserPolicyKind.Firefox => new FirefoxPolicyRegistry(browser.PolicyRegistryPath, backupRootPath),
            _ => throw new NotSupportedException($"Unsupported browser policy kind '{browser.PolicyKind}'.")
        };
    }
}
