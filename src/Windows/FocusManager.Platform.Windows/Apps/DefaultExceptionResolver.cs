using FocusManager.Core.Profiles.Sessions;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>The Windows default exceptions selected by decisions L6 and Q4.</summary>
public enum DefaultExceptionFunction
{
    FileExplorer,
    Clock,
    Calculator,
}

/// <summary>
/// One resolved Default Exception. <see cref="Key"/> is stable across runs; <see cref="ExecutablePath"/> is the
/// installed executable that currently fulfils the function. <see cref="Package"/> is set for packaged apps.
/// </summary>
public sealed record DefaultExceptionEntry(
    string Key,
    DefaultExceptionFunction Function,
    string Reason,
    string DisplayName,
    string ExecutablePath,
    PackageIdentity? Package)
{
    public bool IsPackaged => Package is not null;

    public bool IsRemovable => !DefaultExceptionEntryKeys.IsFixed(Key);
}

/// <summary>Resolved Default Exceptions and the functions with no installed application on this host.</summary>
public sealed record DefaultExceptionResolution(
    IReadOnlyList<DefaultExceptionEntry> Entries,
    IReadOnlyList<DefaultExceptionFunction> Absent);

/// <summary>
/// Resolves the L6 Windows defaults (File Explorer, Clock, Calculator) to installed identities. A missing utility is
/// reported as absent and never installed. Packaged candidates must be Microsoft-published (the publisher is part of
/// the manifest identity) and must declare an executable that exists. No directory is ever granted.
/// </summary>
public sealed class DefaultExceptionResolver
{
    public const string FileExplorerKey = DefaultExceptionEntryKeys.WindowsFileExplorer;
    public const string ClockKey = "clock";
    public const string CalculatorKey = "calculator";

    // Package names used only to recognize the Microsoft-published package that fulfils each function on this host;
    // a candidate is never installed or assumed present. The integration test reports what this host actually has.
    private static readonly string[] ClockPackageNames = ["Microsoft.WindowsAlarms"];
    private static readonly string[] CalculatorPackageNames = ["Microsoft.WindowsCalculator"];

    private readonly IWindowsHostLocations _locations;
    private readonly IHostFileSystem _files;

    public DefaultExceptionResolver(IWindowsHostLocations locations, IHostFileSystem files)
    {
        _locations = locations ?? throw new ArgumentNullException(nameof(locations));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    /// <param name="packages">Packages of the current user, as listed by <see cref="IPackageSource"/>.</param>
    public DefaultExceptionResolution Resolve(IReadOnlyList<PackageRecord> packages)
    {
        ArgumentNullException.ThrowIfNull(packages);

        var entries = new List<DefaultExceptionEntry>();
        var absent = new List<DefaultExceptionFunction>();

        var explorer = Path.Combine(_locations.WindowsDirectory, "explorer.exe");
        if (_files.FileExists(explorer))
        {
            entries.Add(new DefaultExceptionEntry(
                FileExplorerKey,
                DefaultExceptionFunction.FileExplorer,
                "Fixed default exception (Q4): File Explorer. Folder rules still apply. The desktop shell is also protected.",
                "File Explorer",
                Path.GetFullPath(explorer),
                Package: null));
        }
        else
        {
            absent.Add(DefaultExceptionFunction.FileExplorer);
        }

        AddPackaged(entries, absent, packages, DefaultExceptionFunction.Clock, ClockKey,
            "Default exception (L6): alarms and timers.", "Clock", ClockPackageNames);
        AddPackaged(entries, absent, packages, DefaultExceptionFunction.Calculator, CalculatorKey,
            "Default exception (L6): calculator.", "Calculator", CalculatorPackageNames);

        return new DefaultExceptionResolution(entries, absent);
    }

    private void AddPackaged(
        List<DefaultExceptionEntry> entries,
        List<DefaultExceptionFunction> absent,
        IReadOnlyList<PackageRecord> packages,
        DefaultExceptionFunction function,
        string key,
        string reason,
        string displayName,
        string[] packageNames)
    {
        var candidates = packages
            .Where(package => !package.IsFramework
                && package.IsMicrosoftPublished
                && packageNames.Contains(package.Name, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(package => package.FullName, StringComparer.OrdinalIgnoreCase);

        foreach (var package in candidates)
        {
            var manifest = AppxManifestReader.Read(package, _files);
            if (manifest?.ExecutablePath is null || !_files.FileExists(manifest.ExecutablePath))
            {
                continue;
            }

            entries.Add(new DefaultExceptionEntry(
                key,
                function,
                reason,
                displayName,
                manifest.ExecutablePath,
                package.ToIdentity()));
            return;
        }

        absent.Add(function);
    }
}
