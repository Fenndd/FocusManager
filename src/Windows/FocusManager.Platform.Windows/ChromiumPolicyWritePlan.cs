namespace FocusManager.Platform.Windows;

/// <summary>Raw Chromium policies. These values are not proof that a browser applies the rules.</summary>
internal sealed record ChromiumPolicyWritePlan(IReadOnlyList<string> Block, IReadOnlyList<string> Allow)
{
    internal const string BlockListKey = "URLBlocklist";
    internal const string AllowListKey = "URLAllowlist";

    public static ChromiumPolicyWritePlan ForWhitelist(IReadOnlyCollection<string> allowedHosts)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);

        return new ChromiumPolicyWritePlan(
            ["*"],
            allowedHosts
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(NormalizeAllowRule)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray());
    }

    /// <summary>
    /// Preserve the production replacement order: once clearing starts, finish
    /// writing the replacement before observing cancellation. In particular, a cancelled
    /// whitelist reapply with an existing N1 backup must not leave the "*" sentinel absent.
    /// </summary>
    internal void ReplaceLists<TList>(
        TList blockList,
        TList allowList,
        Action<TList> clear,
        Action<TList, int, string> write,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        clear(blockList);
        clear(allowList);
        for (var i = 0; i < Block.Count; i++)
        {
            write(blockList, i + 1, Block[i]);
        }

        for (var i = 0; i < Allow.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            write(allowList, i + 1, Allow[i]);
        }
    }

    private static string NormalizeAllowRule(string value)
    {
        var trimmed = value.Trim();

        // SITE-002 / I3: native plain hosts also match their subdomains. T013 found
        // "[*.]host" is rejected by Chromium, so both wildcard spellings become plain hosts.
        if (trimmed.StartsWith("*.", StringComparison.Ordinal))
        {
            return trimmed[2..];
        }

        return trimmed.StartsWith("[*.]", StringComparison.Ordinal) ? trimmed[4..] : trimmed;
    }
}

/// <summary>
/// One browser's policy tree and corresponding N1 backup. Injection allows testing the same
/// apply/rollback sequencing without opening HKCU.
/// </summary>
internal interface IChromiumPolicyStore
{
    string BackupKeyPath { get; }

    bool HasCommittedBackup();

    bool EnsureCommittedBackup(IReadOnlyList<string> managedSubKeys, CancellationToken cancellationToken);

    void ReplaceLists(ChromiumPolicyWritePlan plan, CancellationToken cancellationToken);

    void RestoreAndDeleteBackup(IReadOnlyList<string> managedSubKeys, CancellationToken cancellationToken);
}
