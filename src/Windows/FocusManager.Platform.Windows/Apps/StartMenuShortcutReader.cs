using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>
/// Reads Start menu shortcuts from the program folders of the current user and the machine. A folder or shortcut that
/// cannot be read (deleted mid-scan, access denied, unreadable link) is skipped with a warning; discovery continues.
/// Other exception types are not caught here, so programming errors are not hidden.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class StartMenuShortcutReader : IStartMenuShortcutSource
{
    private readonly IWindowsHostLocations _locations;
    private readonly IStartMenuFileSystem _files;

    public StartMenuShortcutReader(IWindowsHostLocations locations)
        : this(locations, new StartMenuFileSystem())
    {
    }

    public StartMenuShortcutReader(IWindowsHostLocations locations, IStartMenuFileSystem files)
    {
        _locations = locations ?? throw new ArgumentNullException(nameof(locations));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public ShortcutReadResult ReadShortcuts(CancellationToken cancellationToken = default)
    {
        var shortcuts = new List<StartMenuShortcut>();
        var warnings = new List<string>();

        foreach (var directory in _locations.StartMenuProgramDirectories)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<string> files;
            try
            {
                files = _files.EnumerateShortcutFiles(directory);
            }
            catch (Exception exception) when (IsExpectedFileAccessFailure(exception))
            {
                warnings.Add($"Start menu folder could not be read ({Path.GetFileName(directory)}): {exception.Message}");
                continue;
            }

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string? target;
                try
                {
                    target = _files.ReadTargetPath(file);
                }
                catch (Exception exception) when (IsExpectedFileAccessFailure(exception))
                {
                    warnings.Add($"Shortcut could not be read ({Path.GetFileName(file)}): {exception.Message}");
                    continue;
                }

                shortcuts.Add(new StartMenuShortcut(file, Path.GetFileNameWithoutExtension(file), target));
            }
        }

        return new ShortcutReadResult(shortcuts, warnings);
    }

    /// <summary>The failures that a single unreadable folder or shortcut can produce.</summary>
    private static bool IsExpectedFileAccessFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or COMException;

    /// <summary>Real folder enumeration and shortcut reads on the Windows file system.</summary>
    private sealed class StartMenuFileSystem : IStartMenuFileSystem
    {
        private static readonly EnumerationOptions ShortcutEnumeration = new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MatchCasing = MatchCasing.CaseInsensitive,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
        };

        public IReadOnlyList<string> EnumerateShortcutFiles(string directory)
        {
            if (!Directory.Exists(directory))
            {
                return [];
            }

            // Materialized here so a folder that disappears mid-scan fails inside the reader's per-folder guard.
            return Directory.EnumerateFiles(directory, "*.lnk", ShortcutEnumeration).ToList();
        }

        public string? ReadTargetPath(string shortcutPath) => ShellLinkNative.ReadTargetPath(shortcutPath);
    }
}
