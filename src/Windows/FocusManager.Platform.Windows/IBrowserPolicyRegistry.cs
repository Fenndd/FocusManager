namespace FocusManager.Platform.Windows;

/// <summary>
/// Applies and clears browser-specific website allowlist policies in Windows Registry.
/// </summary>
public interface IBrowserPolicyRegistry
{
    Task ApplyWhitelistAsync(IReadOnlyCollection<string> allowedHosts, CancellationToken cancellationToken = default);

    Task ClearWhitelistAsync(CancellationToken cancellationToken = default);
}

internal interface IStatefulBrowserPolicyRegistry : IBrowserPolicyRegistry
{
    bool HasCommittedBackup();
}
