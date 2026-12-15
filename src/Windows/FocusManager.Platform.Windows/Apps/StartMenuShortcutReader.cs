using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>
/// Enumerates <c>*.lnk</c> files under the Start menu program folders (recursively, skipping hidden, system and
/// reparse-point entries) and reads each target. Read-only.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class StartMenuShortcutReader : IStartMenuShortcutSource
{
    private readonly IWindowsHostLocations _locations;

    public StartMenuShortcutReader(IWindowsHostLocations locations)
    {
        _locations = locations ?? throw new ArgumentNullException(nameof(locations));
    }

    public IReadOnlyList<StartMenuShortcut> ReadShortcuts(CancellationToken cancellationToken = default)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MatchCasing = MatchCasing.CaseInsensitive,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
        };

        var shortcuts = new List<StartMenuShortcut>();
        foreach (var directory in _locations.StartMenuProgramDirectories)
        {
            if (!Directory.Exists(directory))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(directory, "*.lnk", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                shortcuts.Add(new StartMenuShortcut(
                    file,
                    Path.GetFileNameWithoutExtension(file),
                    ShellLinkNative.TryReadTargetPath(file)));
            }
        }

        return shortcuts;
    }
}
