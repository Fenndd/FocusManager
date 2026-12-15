namespace FocusManager.Platform.Windows.Apps;

/// <summary>
/// Lists the installed applications offered by the desktop picker (APP-006): packaged applications with a declared
/// executable and Start menu shortcuts whose targets are existing <c>.exe</c> files. Entries are deduplicated by
/// normalized full path; packaged entries win over a shortcut to the same file. Discovery never installs, starts,
/// or changes anything.
/// </summary>
public sealed class InstalledApplicationDiscovery
{
    private readonly IStartMenuShortcutSource _shortcuts;
    private readonly IPackageSource _packages;
    private readonly IHostFileSystem _files;

    public InstalledApplicationDiscovery(
        IStartMenuShortcutSource shortcuts,
        IPackageSource packages,
        IHostFileSystem files)
    {
        _shortcuts = shortcuts ?? throw new ArgumentNullException(nameof(shortcuts));
        _packages = packages ?? throw new ArgumentNullException(nameof(packages));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public async Task<DiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        var candidates = new List<InstalledApplication>();

        IReadOnlyList<PackageRecord> packages;
        try
        {
            packages = await _packages.GetPackagesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            warnings.Add($"Packaged applications could not be listed: {exception.Message}");
            packages = [];
        }

        foreach (var package in packages)
        {
            var manifest = AppxManifestReader.Read(package, _files);
            if (manifest?.ExecutablePath is null)
            {
                continue;
            }

            candidates.Add(new InstalledApplication(
                manifest.DisplayName ?? package.Name,
                manifest.ExecutablePath,
                InstalledApplicationSource.PackagedApplication,
                package.ToIdentity()));
        }

        try
        {
            var shortcutResult = _shortcuts.ReadShortcuts(cancellationToken);
            warnings.AddRange(shortcutResult.Warnings);
            foreach (var shortcut in shortcutResult.Shortcuts)
            {
                if (string.IsNullOrWhiteSpace(shortcut.TargetPath))
                {
                    continue;
                }

                candidates.Add(new InstalledApplication(
                    shortcut.DisplayName,
                    Environment.ExpandEnvironmentVariables(shortcut.TargetPath.Trim().Trim('"')),
                    InstalledApplicationSource.StartMenuShortcut,
                    Package: null));
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            warnings.Add($"Start menu shortcuts could not be read: {exception.Message}");
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var applications = new List<InstalledApplication>();
        foreach (var candidate in candidates)
        {
            var path = NormalizeExecutablePath(candidate.ExecutablePath);
            if (path is null || !seen.Add(path))
            {
                continue;
            }

            applications.Add(candidate with { ExecutablePath = path });
        }

        var sorted = applications
            .OrderBy(application => application.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(application => application.ExecutablePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new DiscoveryResult(sorted, warnings);
    }

    /// <summary>
    /// Returns the normalized full path when the value is an absolute path to an existing file ending in <c>.exe</c>;
    /// otherwise null. A directory, a relative value and a non-executable target are rejected (APP-006).
    /// </summary>
    private string? NormalizeExecutablePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var cleaned = path.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(cleaned))
        {
            return null;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(cleaned);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }

        if (!fullPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (_files.DirectoryExists(fullPath) || !_files.FileExists(fullPath))
        {
            return null;
        }

        return fullPath;
    }
}
