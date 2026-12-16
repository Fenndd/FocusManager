using Microsoft.Win32;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace FocusManager.Platform.Windows;

/// <summary>
/// Manages two-phase committed HKCU backups of browser site policy keys so pre-existing
/// policies are preserved across repeated applies and restored on clear (WIN-005 / N1).
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class RegistryPolicyBackup
{
    internal const string DefaultBackupRootPath = @"Software\FocusManager\BrowserPolicyBackups";
    private const string ScopedBackupFolderName = "FocusManagerPolicyBackups";
    private const string PoliciesRootPrefix = @"Software\Policies";

    // Leaf names of the backup roots this product creates (DefaultBackupRootPath and the scoped folder).
    private static readonly HashSet<string> OwnedBackupRootNames =
        new(StringComparer.OrdinalIgnoreCase) { "BrowserPolicyBackups", ScopedBackupFolderName };

    private const string PolicyPathValueName = "PolicyPath";
    private const string SchemaVersionValueName = "SchemaVersion";
    private const string CommittedValueName = "Committed";
    private const string TrackedParentsKeyName = "TrackedParents";
    private const string ManagedSubKeysKeyName = "ManagedSubKeys";
    private const string RelativePathValueName = "RelativePath";
    private const string ExistedValueName = "Existed";
    private const string SnapshotKeyName = "Snapshot";
    private const string ValuesKeyName = "Values";
    private const string SubKeysKeyName = "SubKeys";

    public RegistryPolicyBackup(string policyPath, string? backupRootPath = null)
    {
        if (string.IsNullOrWhiteSpace(policyPath))
        {
            throw new ArgumentException("Policy path must not be empty or whitespace.", nameof(policyPath));
        }

        NormalizedPolicyPath = NormalizeRegistryPath(policyPath);
        BackupRootPath = ResolveBackupRootPath(NormalizedPolicyPath, backupRootPath);
        BackupKeyName = ComputeBackupKeyName(NormalizedPolicyPath);
        BackupKeyPath = $@"{BackupRootPath}\{BackupKeyName}";
    }

    public string NormalizedPolicyPath { get; }

    public string BackupRootPath { get; }

    public string BackupKeyName { get; }

    public string BackupKeyPath { get; }

    public bool HasCommittedBackup()
    {
        using var backupKey = Registry.CurrentUser.OpenSubKey(BackupKeyPath, writable: false);
        return IsCommitted(backupKey);
    }

    /// <summary>
    /// Ensures a committed backup of the untouched live keys exists before mutation.
    /// Returns <see langword="true"/> if a new backup was created; <see langword="false"/> if a
    /// committed backup already existed and was preserved.
    /// </summary>
    public bool EnsureCommittedBackup(
        IReadOnlyList<string> managedRelativeSubKeyPaths,
        string? optionalParentPresenceRelativePath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(managedRelativeSubKeyPaths);
        cancellationToken.ThrowIfCancellationRequested();

        using (var existingBackup = Registry.CurrentUser.OpenSubKey(BackupKeyPath, writable: false))
        {
            if (IsCommitted(existingBackup))
            {
                ValidateCommittedBackup(
                    existingBackup!,
                    managedRelativeSubKeyPaths,
                    optionalParentPresenceRelativePath,
                    cancellationToken);
                return false;
            }
        }

        // Discard any incomplete/uncommitted leftover backup before taking a fresh snapshot
        // from the untouched live keys.
        Registry.CurrentUser.DeleteSubKeyTree(BackupKeyPath, throwOnMissingSubKey: false);

        try
        {
            using var backupKey = Registry.CurrentUser.CreateSubKey(BackupKeyPath, writable: true)
                ?? throw new InvalidOperationException($"Unable to create registry backup key '{BackupKeyPath}'.");

            backupKey.SetValue(PolicyPathValueName, NormalizedPolicyPath, RegistryValueKind.String);
            backupKey.SetValue(SchemaVersionValueName, 1, RegistryValueKind.DWord);

            if (!string.IsNullOrWhiteSpace(optionalParentPresenceRelativePath))
            {
                var normalizedParentRel = NormalizeRegistryPath(optionalParentPresenceRelativePath);
                using var trackedParentsKey = backupKey.CreateSubKey(TrackedParentsKeyName, writable: true)
                    ?? throw new InvalidOperationException($"Unable to create tracked-parents key under '{BackupKeyPath}'.");

                using var liveParent = Registry.CurrentUser.OpenSubKey($@"{NormalizedPolicyPath}\{normalizedParentRel}", writable: false);
                trackedParentsKey.SetValue(normalizedParentRel, liveParent is not null ? 1 : 0, RegistryValueKind.DWord);
            }

            using var managedSubKeys = backupKey.CreateSubKey(ManagedSubKeysKeyName, writable: true)
                ?? throw new InvalidOperationException($"Unable to create managed-subkeys key under '{BackupKeyPath}'.");

            for (var i = 0; i < managedRelativeSubKeyPaths.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var normalizedRelative = NormalizeRegistryPath(managedRelativeSubKeyPaths[i]);
                using var entryKey = managedSubKeys.CreateSubKey(i.ToString(), writable: true)
                    ?? throw new InvalidOperationException($"Unable to create backup entry '{i}' under '{BackupKeyPath}'.");

                entryKey.SetValue(RelativePathValueName, normalizedRelative, RegistryValueKind.String);

                using var liveSubKey = Registry.CurrentUser.OpenSubKey($@"{NormalizedPolicyPath}\{normalizedRelative}", writable: false);
                entryKey.SetValue(ExistedValueName, liveSubKey is not null ? 1 : 0, RegistryValueKind.DWord);

                if (liveSubKey is not null)
                {
                    using var snapshotKey = entryKey.CreateSubKey(SnapshotKeyName, writable: true)
                        ?? throw new InvalidOperationException($"Unable to create snapshot key for '{normalizedRelative}'.");

                    CopyKeyToSnapshot(liveSubKey, snapshotKey, cancellationToken);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Two-phase commit: only mark Committed after every snapshot entry is persisted.
            backupKey.SetValue(CommittedValueName, 1, RegistryValueKind.DWord);
            return true;
        }
        catch
        {
            RegistryPolicyHelpers.TryDeleteSubKeyTree(Registry.CurrentUser, BackupKeyPath);
            throw;
        }
    }

    /// <summary>
    /// Restores backed-up policies and deletes the backup only after restoration succeeds.
    /// Returns <see langword="true"/> if a committed backup was restored; <see langword="false"/> if
    /// no committed backup existed (leaving live keys untouched).
    /// </summary>
    public bool RestoreAndDeleteBackup(
        IReadOnlyList<string> managedRelativeSubKeyPaths,
        string? optionalParentPresenceRelativePath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(managedRelativeSubKeyPaths);
        cancellationToken.ThrowIfCancellationRequested();

        using (var backupKey = Registry.CurrentUser.OpenSubKey(BackupKeyPath, writable: false))
        {
            if (backupKey is null)
            {
                return false;
            }

            if (!IsCommitted(backupKey))
            {
                backupKey.Dispose();
                RegistryPolicyHelpers.TryDeleteSubKeyTree(Registry.CurrentUser, BackupKeyPath);
                DeleteBackupRootIfEmpty();
                return false;
            }

            var validatedBackup = ValidateCommittedBackup(
                backupKey,
                managedRelativeSubKeyPaths,
                optionalParentPresenceRelativePath,
                cancellationToken);

            using var managedSubKeys = backupKey.OpenSubKey(ManagedSubKeysKeyName, writable: false)
                ?? throw new InvalidOperationException($"Committed backup '{BackupKeyPath}' is missing '{ManagedSubKeysKeyName}'.");

            foreach (var entry in validatedBackup.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!entry.Existed)
                {
                    DeleteLiveRelativeSubKeyTree(entry.RelativePath);
                }
                else
                {
                    using var entryKey = managedSubKeys.OpenSubKey(entry.EntryName, writable: false)
                        ?? throw new InvalidOperationException($"Committed backup '{BackupKeyPath}' is missing entry '{entry.EntryName}'.");
                    using var snapshotKey = entryKey.OpenSubKey(SnapshotKeyName, writable: false)
                        ?? throw new InvalidOperationException($"Committed backup entry '{entry.RelativePath}' is missing '{SnapshotKeyName}'.");

                    using var liveSubKey = Registry.CurrentUser.CreateSubKey($@"{NormalizedPolicyPath}\{entry.RelativePath}", writable: true)
                        ?? throw new InvalidOperationException($@"Unable to open or create live policy key '{NormalizedPolicyPath}\{entry.RelativePath}'.");

                    RestoreKeyFromSnapshot(snapshotKey, liveSubKey, cancellationToken);
                }
            }

            if (validatedBackup.ParentRelativePath is not null && !validatedBackup.ParentExisted)
            {
                DeleteLiveRelativeSubKeyIfEmpty(validatedBackup.ParentRelativePath);
            }
        }

        // Delete the backup only after the full restoration has succeeded.
        Registry.CurrentUser.DeleteSubKeyTree(BackupKeyPath, throwOnMissingSubKey: false);
        DeleteBackupRootIfEmpty();
        return true;
    }

    /// <summary>
    /// Removes the shared backup root (for example <c>HKCU\Software\FocusManager\BrowserPolicyBackups</c>) once its last
    /// backup has been restored. An empty key holds no policy data, so this is safe under N1. The root is removed only when
    /// it is empty (another browser's committed backup keeps it) and only when its name is one this product creates, so an
    /// unrelated key is never deleted. Best effort: a failure leaves an empty key, which is harmless.
    /// </summary>
    private void DeleteBackupRootIfEmpty()
    {
        var separatorIndex = BackupRootPath.LastIndexOf('\\');
        if (separatorIndex <= 0 ||
            !OwnedBackupRootNames.Contains(BackupRootPath[(separatorIndex + 1)..]))
        {
            return;
        }

        try
        {
            var parentPath = BackupRootPath[..separatorIndex];
            var leafName = BackupRootPath[(separatorIndex + 1)..];

            using var parentKey = Registry.CurrentUser.OpenSubKey(parentPath, writable: true);
            using var rootKey = parentKey?.OpenSubKey(leafName, writable: false);
            if (parentKey is null || rootKey is null || rootKey.ValueCount != 0 || rootKey.SubKeyCount != 0)
            {
                return;
            }

            parentKey.DeleteSubKey(leafName, throwOnMissingSubKey: false);
        }
        catch
        {
            // Best-effort cleanup only; a concurrent backup or a permission error leaves the key in place.
        }
    }

    private ValidatedBackup ValidateCommittedBackup(
        RegistryKey backupKey,
        IReadOnlyList<string> managedRelativeSubKeyPaths,
        string? optionalParentPresenceRelativePath,
        CancellationToken cancellationToken)
    {
        if (backupKey.GetValue(PolicyPathValueName) is not string storedPolicyPath ||
            !string.Equals(storedPolicyPath, NormalizedPolicyPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Committed backup '{BackupKeyPath}' has missing or mismatched '{PolicyPathValueName}'.");
        }

        if (backupKey.GetValue(SchemaVersionValueName) is not int schemaVersion || schemaVersion != 1)
        {
            throw new InvalidOperationException(
                $"Committed backup '{BackupKeyPath}' has missing or unsupported '{SchemaVersionValueName}'.");
        }

        var expectedPaths = managedRelativeSubKeyPaths
            .Select(NormalizeRegistryPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (expectedPaths.Count != managedRelativeSubKeyPaths.Count)
        {
            throw new ArgumentException("Managed relative subkey paths must be unique.", nameof(managedRelativeSubKeyPaths));
        }

        using var managedSubKeys = backupKey.OpenSubKey(ManagedSubKeysKeyName, writable: false)
            ?? throw new InvalidOperationException($"Committed backup '{BackupKeyPath}' is missing '{ManagedSubKeysKeyName}'.");

        var entryNames = managedSubKeys.GetSubKeyNames();
        if (entryNames.Length != expectedPaths.Count)
        {
            throw new InvalidOperationException(
                $"Committed backup '{BackupKeyPath}' has {entryNames.Length} managed subkey entries, expected {expectedPaths.Count}.");
        }

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<ValidatedBackupEntry>(entryNames.Length);

        foreach (var entryName in entryNames)
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var entryKey = managedSubKeys.OpenSubKey(entryName, writable: false)
                ?? throw new InvalidOperationException($"Committed backup '{BackupKeyPath}' could not read entry '{entryName}'.");

            if (entryKey.GetValue(RelativePathValueName) is not string relativePath ||
                string.IsNullOrWhiteSpace(relativePath) ||
                !string.Equals(NormalizeRegistryPath(relativePath), relativePath, StringComparison.OrdinalIgnoreCase) ||
                !expectedPaths.Contains(relativePath))
            {
                throw new InvalidOperationException(
                    $"Committed backup entry '{entryName}' in '{BackupKeyPath}' has missing or unexpected '{RelativePathValueName}'.");
            }

            if (!seenPaths.Add(relativePath))
            {
                throw new InvalidOperationException(
                    $"Committed backup '{BackupKeyPath}' contains duplicate entry for '{relativePath}'.");
            }

            if (entryKey.GetValue(ExistedValueName) is not int existedFlag || (existedFlag != 0 && existedFlag != 1))
            {
                throw new InvalidOperationException(
                    $"Committed backup entry '{relativePath}' in '{BackupKeyPath}' has missing or invalid '{ExistedValueName}' flag.");
            }

            var existed = existedFlag == 1;
            if (existed)
            {
                using var snapshotKey = entryKey.OpenSubKey(SnapshotKeyName, writable: false)
                    ?? throw new InvalidOperationException(
                        $"Committed backup entry '{relativePath}' in '{BackupKeyPath}' is missing '{SnapshotKeyName}'.");

                ValidateSnapshotKey(snapshotKey, relativePath, cancellationToken);
            }
            else
            {
                using var unexpectedSnapshot = entryKey.OpenSubKey(SnapshotKeyName, writable: false);
                if (unexpectedSnapshot is not null)
                {
                    throw new InvalidOperationException(
                        $"Committed backup entry '{relativePath}' in '{BackupKeyPath}' has '{ExistedValueName}' = 0 but still contains '{SnapshotKeyName}'.");
                }
            }

            entries.Add(new ValidatedBackupEntry(entryName, relativePath, existed));
        }

        if (seenPaths.Count != expectedPaths.Count)
        {
            throw new InvalidOperationException(
                $"Committed backup '{BackupKeyPath}' does not cover all expected managed subkeys.");
        }

        string? validatedParentPath = null;
        var parentExisted = false;
        if (!string.IsNullOrWhiteSpace(optionalParentPresenceRelativePath))
        {
            validatedParentPath = NormalizeRegistryPath(optionalParentPresenceRelativePath);
            using var trackedParentsKey = backupKey.OpenSubKey(TrackedParentsKeyName, writable: false)
                ?? throw new InvalidOperationException(
                    $"Committed backup '{BackupKeyPath}' is missing '{TrackedParentsKeyName}'.");

            if (trackedParentsKey.GetValue(validatedParentPath) is not int parentFlag ||
                (parentFlag != 0 && parentFlag != 1))
            {
                throw new InvalidOperationException(
                    $"Committed backup '{BackupKeyPath}' has missing or invalid parent flag for '{validatedParentPath}'.");
            }

            parentExisted = parentFlag == 1;
        }

        return new ValidatedBackup(entries, validatedParentPath, parentExisted);
    }

    private static void ValidateSnapshotKey(RegistryKey snapshotKey, string pathForDiagnostics, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var valuesKey = snapshotKey.OpenSubKey(ValuesKeyName, writable: false)
            ?? throw new InvalidOperationException(
                $"Snapshot for '{pathForDiagnostics}' is missing '{ValuesKeyName}'.");

        using var subKeysKey = snapshotKey.OpenSubKey(SubKeysKeyName, writable: false)
            ?? throw new InvalidOperationException(
                $"Snapshot for '{pathForDiagnostics}' is missing '{SubKeysKeyName}'.");

        foreach (var childName in subKeysKey.GetSubKeyNames())
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var childSnapshot = subKeysKey.OpenSubKey(childName, writable: false)
                ?? throw new InvalidOperationException(
                    $"Snapshot child '{childName}' under '{pathForDiagnostics}' could not be opened.");

            ValidateSnapshotKey(childSnapshot, $@"{pathForDiagnostics}\{childName}", cancellationToken);
        }
    }

    private sealed record ValidatedBackupEntry(string EntryName, string RelativePath, bool Existed);

    private sealed record ValidatedBackup(
        IReadOnlyList<ValidatedBackupEntry> Entries,
        string? ParentRelativePath,
        bool ParentExisted);

    internal static string NormalizeRegistryPath(string path)
    {
        var normalized = path.Trim().Replace('/', '\\').Trim('\\');
        while (normalized.Contains(@"\\", StringComparison.Ordinal))
        {
            normalized = normalized.Replace(@"\\", @"\", StringComparison.Ordinal);
        }

        return normalized;
    }

    internal static string ResolveBackupRootPath(string normalizedPolicyPath, string? explicitBackupRootPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitBackupRootPath))
        {
            return NormalizeRegistryPath(explicitBackupRootPath);
        }

        if (normalizedPolicyPath.Equals(PoliciesRootPrefix, StringComparison.OrdinalIgnoreCase) ||
            normalizedPolicyPath.StartsWith(PoliciesRootPrefix + @"\", StringComparison.OrdinalIgnoreCase))
        {
            return DefaultBackupRootPath;
        }

        var nestedPoliciesMarker = @"\" + PoliciesRootPrefix + @"\";
        var nestedIndex = normalizedPolicyPath.IndexOf(nestedPoliciesMarker, StringComparison.OrdinalIgnoreCase);
        if (nestedIndex > 0)
        {
            return $@"{normalizedPolicyPath[..nestedIndex]}\{ScopedBackupFolderName}";
        }

        var nestedSuffix = @"\" + PoliciesRootPrefix;
        if (normalizedPolicyPath.EndsWith(nestedSuffix, StringComparison.OrdinalIgnoreCase) &&
            normalizedPolicyPath.Length > nestedSuffix.Length)
        {
            return $@"{normalizedPolicyPath[..^nestedSuffix.Length]}\{ScopedBackupFolderName}";
        }

        var lastSeparator = normalizedPolicyPath.LastIndexOf('\\');
        if (lastSeparator > 0)
        {
            return $@"{normalizedPolicyPath[..lastSeparator]}\{ScopedBackupFolderName}";
        }

        return DefaultBackupRootPath;
    }

    private static string ComputeBackupKeyName(string normalizedPolicyPath)
    {
        var bytes = Encoding.UTF8.GetBytes(normalizedPolicyPath.ToUpperInvariant());
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static bool IsCommitted(RegistryKey? backupKey)
    {
        return backupKey?.GetValue(CommittedValueName) is int committed && committed == 1;
    }

    private static void CopyKeyToSnapshot(RegistryKey source, RegistryKey snapshotDestination, CancellationToken cancellationToken)
    {
        using var valuesKey = snapshotDestination.CreateSubKey(ValuesKeyName, writable: true)
            ?? throw new InvalidOperationException("Unable to create snapshot Values subkey.");

        foreach (var valueName in source.GetValueNames())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var kind = source.GetValueKind(valueName);
            var data = source.GetValue(valueName, defaultValue: null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (data is null)
            {
                continue;
            }

            if (kind == RegistryValueKind.Unknown)
            {
                valuesKey.SetValue(valueName, data);
            }
            else
            {
                valuesKey.SetValue(valueName, data, kind);
            }
        }

        using var subKeysKey = snapshotDestination.CreateSubKey(SubKeysKeyName, writable: true)
            ?? throw new InvalidOperationException("Unable to create snapshot SubKeys subkey.");

        foreach (var childName in source.GetSubKeyNames())
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var sourceChild = source.OpenSubKey(childName, writable: false);
            if (sourceChild is null)
            {
                continue;
            }

            using var destinationChild = subKeysKey.CreateSubKey(childName, writable: true)
                ?? throw new InvalidOperationException($"Unable to create snapshot child key '{childName}'.");

            CopyKeyToSnapshot(sourceChild, destinationChild, cancellationToken);
        }
    }

    private static void RestoreKeyFromSnapshot(RegistryKey snapshotSource, RegistryKey target, CancellationToken cancellationToken)
    {
        RegistryPolicyHelpers.ClearKeyContents(target);

        using var valuesKey = snapshotSource.OpenSubKey(ValuesKeyName, writable: false);
        if (valuesKey is not null)
        {
            foreach (var valueName in valuesKey.GetValueNames())
            {
                cancellationToken.ThrowIfCancellationRequested();

                var kind = valuesKey.GetValueKind(valueName);
                var data = valuesKey.GetValue(valueName, defaultValue: null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (data is null)
                {
                    continue;
                }

                if (kind == RegistryValueKind.Unknown)
                {
                    target.SetValue(valueName, data);
                }
                else
                {
                    target.SetValue(valueName, data, kind);
                }
            }
        }

        using var subKeysKey = snapshotSource.OpenSubKey(SubKeysKeyName, writable: false);
        if (subKeysKey is not null)
        {
            foreach (var childName in subKeysKey.GetSubKeyNames())
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var childSnapshot = subKeysKey.OpenSubKey(childName, writable: false);
                if (childSnapshot is null)
                {
                    continue;
                }

                using var targetChild = target.CreateSubKey(childName, writable: true)
                    ?? throw new InvalidOperationException($"Unable to restore child key '{childName}'.");

                RestoreKeyFromSnapshot(childSnapshot, targetChild, cancellationToken);
            }
        }
    }

    private void DeleteLiveRelativeSubKeyTree(string relativePath)
    {
        var (parentPath, leafName) = SplitParentAndLeaf(NormalizedPolicyPath, relativePath);
        using var parentKey = Registry.CurrentUser.OpenSubKey(parentPath, writable: true);
        parentKey?.DeleteSubKeyTree(leafName, throwOnMissingSubKey: false);
    }

    private void DeleteLiveRelativeSubKeyIfEmpty(string relativePath)
    {
        var fullPath = $@"{NormalizedPolicyPath}\{relativePath}";
        var isEmpty = false;
        using (var targetKey = Registry.CurrentUser.OpenSubKey(fullPath, writable: false))
        {
            if (targetKey is null)
            {
                return;
            }

            isEmpty = targetKey.ValueCount == 0 && targetKey.SubKeyCount == 0;
        }

        if (!isEmpty)
        {
            return;
        }

        var (parentPath, leafName) = SplitParentAndLeaf(NormalizedPolicyPath, relativePath);
        using var parentKey = Registry.CurrentUser.OpenSubKey(parentPath, writable: true);
        parentKey?.DeleteSubKey(leafName, throwOnMissingSubKey: false);
    }

    private static (string ParentPath, string LeafName) SplitParentAndLeaf(string rootPath, string relativePath)
    {
        var normalizedRel = NormalizeRegistryPath(relativePath);
        var lastSeparator = normalizedRel.LastIndexOf('\\');
        if (lastSeparator < 0)
        {
            return (rootPath, normalizedRel);
        }

        var parentSegment = normalizedRel[..lastSeparator];
        var leafName = normalizedRel[(lastSeparator + 1)..];
        return ($@"{rootPath}\{parentSegment}", leafName);
    }
}
