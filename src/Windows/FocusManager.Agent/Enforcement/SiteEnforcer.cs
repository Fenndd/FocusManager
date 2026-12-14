using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Platform.Windows;

namespace FocusManager.Agent.Enforcement;

public sealed class SiteEnforcer : ISiteFilter
{
    private readonly IBrowserPolicyRegistry _policyRegistry;

    public SiteEnforcer(IBrowserPolicyRegistry policyRegistry)
    {
        _policyRegistry = policyRegistry ?? throw new ArgumentNullException(nameof(policyRegistry));
    }

    public Task ApplyAsync(string targetKey, WhitelistConfig config, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            throw new ArgumentException("Target key must not be empty or whitespace.", nameof(targetKey));
        }

        return ApplyAsync(config, cancellationToken);
    }

    public Task ApplyAsync(WhitelistConfig config, CancellationToken cancellationToken = default)
    {
        var allowedHosts = config.AllowedSites
            .Select(x => x.HostPattern)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

        if (allowedHosts.Count == 0)
        {
            // Empty whitelist means "do not enforce website restrictions".
            return _policyRegistry.ClearWhitelistAsync(cancellationToken);
        }

        return _policyRegistry.ApplyWhitelistAsync(allowedHosts, cancellationToken);
    }

    public Task ClearAsync(string targetKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            throw new ArgumentException("Target key must not be empty or whitespace.", nameof(targetKey));
        }

        return ClearAsync(cancellationToken);
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        return _policyRegistry.ClearWhitelistAsync(cancellationToken);
    }
}
