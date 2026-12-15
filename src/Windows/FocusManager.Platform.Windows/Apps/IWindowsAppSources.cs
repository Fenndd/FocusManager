namespace FocusManager.Platform.Windows.Apps;

/// <summary>Reads Start menu shortcuts of the current user and of the machine-wide Start menu.</summary>
public interface IStartMenuShortcutSource
{
    IReadOnlyList<StartMenuShortcut> ReadShortcuts(CancellationToken cancellationToken = default);
}

/// <summary>Lists installed packaged applications for the current Windows user. Read-only.</summary>
public interface IPackageSource
{
    Task<IReadOnlyList<PackageRecord>> GetPackagesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Read-only file-system probes; replaceable by fakes in tests.</summary>
public interface IHostFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    /// <summary>Returns the text of an existing file, or null when it is missing or unreadable.</summary>
    string? TryReadAllText(string path);
}

/// <summary>Well-known locations of the Windows host.</summary>
public interface IWindowsHostLocations
{
    /// <summary>The Windows system directory, normally <c>C:\Windows\System32</c>.</summary>
    string SystemDirectory { get; }

    /// <summary>The Windows directory, normally <c>C:\Windows</c>.</summary>
    string WindowsDirectory { get; }

    /// <summary>The system drive root, normally <c>C:\</c>.</summary>
    string SystemDriveRoot { get; }

    /// <summary>Start menu program folders: the current user's first, then the machine-wide folder.</summary>
    IReadOnlyList<string> StartMenuProgramDirectories { get; }
}
