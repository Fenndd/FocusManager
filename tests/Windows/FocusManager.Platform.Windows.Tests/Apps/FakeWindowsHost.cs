using FocusManager.Platform.Windows.Apps;

namespace FocusManager.Platform.Windows.Tests.Apps;

/// <summary>
/// Synthetic Windows host for unit tests: locations, files, manifests, shortcuts and packages. Implements every
/// discovery seam so tests need no OS calls. Paths are compared case-insensitively, as on Windows.
/// </summary>
internal sealed class FakeWindowsHost : IWindowsHostLocations, IHostFileSystem, IStartMenuShortcutSource, IPackageSource
{
    public const string WindowsDir = @"C:\Windows";
    public const string SystemDir = @"C:\Windows\System32";
    public const string SystemRoot = @"C:\";

    private readonly HashSet<string> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _manifests = new(StringComparer.OrdinalIgnoreCase);

    public List<StartMenuShortcut> Shortcuts { get; } = [];

    public List<PackageRecord> Packages { get; } = [];

    public Exception? ShortcutFailure { get; set; }

    public List<string> ShortcutWarnings { get; } = [];

    public Exception? PackageFailure { get; set; }

    public string SystemDirectory => SystemDir;

    public string WindowsDirectory => WindowsDir;

    public string SystemDriveRoot => SystemRoot;

    public IReadOnlyList<string> StartMenuProgramDirectories { get; } = [];

    public bool FileExists(string path) => _files.Contains(path);

    public bool DirectoryExists(string path) => _directories.Contains(path);

    public string? TryReadAllText(string path) => _manifests.TryGetValue(path, out var text) ? text : null;

    public ShortcutReadResult ReadShortcuts(CancellationToken cancellationToken = default)
    {
        if (ShortcutFailure is not null)
        {
            throw ShortcutFailure;
        }

        return new ShortcutReadResult(Shortcuts, ShortcutWarnings);
    }

    public Task<IReadOnlyList<PackageRecord>> GetPackagesAsync(CancellationToken cancellationToken = default)
    {
        if (PackageFailure is not null)
        {
            return Task.FromException<IReadOnlyList<PackageRecord>>(PackageFailure);
        }

        return Task.FromResult<IReadOnlyList<PackageRecord>>(Packages);
    }

    public FakeWindowsHost WithFile(string path)
    {
        _files.Add(path);
        return this;
    }

    public FakeWindowsHost WithDirectory(string path)
    {
        _directories.Add(path);
        return this;
    }

    public FakeWindowsHost WithShortcut(string displayName, string? targetPath)
    {
        Shortcuts.Add(new StartMenuShortcut($@"C:\Users\test\Start Menu\{displayName}.lnk", displayName, targetPath));
        return this;
    }

    /// <summary>Adds a package whose install folder holds an AppxManifest.xml and, optionally, its executable.</summary>
    public FakeWindowsHost WithPackage(
        string name,
        string publisher,
        string installLocation,
        string? executable,
        string? displayName = null,
        bool isFramework = false,
        bool isResourcePackage = false,
        bool executableInstalled = true,
        string? familyNameOverride = null)
    {
        // Family names end with the publisher ID: cw5n1h2txyewy for Microsoft Windows, 8wekyb3d8bbwe otherwise.
        var publisherId = publisher.StartsWith("CN=Microsoft Windows,", StringComparison.OrdinalIgnoreCase)
            ? "cw5n1h2txyewy"
            : "8wekyb3d8bbwe";
        var familyName = familyNameOverride ?? $"{name}_{publisherId}";
        var fullName = $"{name}_1.0.0.0_x64__{publisherId}";
        Packages.Add(new PackageRecord(name, publisher, familyName, fullName, installLocation, isFramework, isResourcePackage));

        var displayElement = displayName is null ? string.Empty : $"<DisplayName>{displayName}</DisplayName>";
        var executableAttribute = executable is null ? string.Empty : $@" Executable=""{executable}"" EntryPoint=""Windows.FullTrustApplication""";
        var xml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Properties>{displayElement}</Properties>
              <Applications>
                <Application Id="App"{executableAttribute} />
              </Applications>
            </Package>
            """;
        _manifests[Path.Combine(installLocation, "AppxManifest.xml")] = xml;

        if (executable is not null && executableInstalled)
        {
            _files.Add(Path.GetFullPath(Path.Combine(installLocation, executable)));
        }

        return this;
    }
}
