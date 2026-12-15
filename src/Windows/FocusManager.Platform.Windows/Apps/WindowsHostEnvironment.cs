using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>Real Windows locations, read from the operating system.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsHostLocations : IWindowsHostLocations
{
    public WindowsHostLocations()
    {
        SystemDirectory = Environment.SystemDirectory;
        WindowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        SystemDriveRoot = Path.GetPathRoot(WindowsDirectory)
            ?? throw new InvalidOperationException("The Windows directory has no drive root.");
        StartMenuProgramDirectories =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
        ];
    }

    public string SystemDirectory { get; }

    public string WindowsDirectory { get; }

    public string SystemDriveRoot { get; }

    public IReadOnlyList<string> StartMenuProgramDirectories { get; }
}

/// <summary>Real file-system probes. Only reads; never creates, changes or deletes anything.</summary>
public sealed class HostFileSystem : IHostFileSystem
{
    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public string? TryReadAllText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
