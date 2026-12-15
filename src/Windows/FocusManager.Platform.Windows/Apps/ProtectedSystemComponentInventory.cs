namespace FocusManager.Platform.Windows.Apps;

/// <summary>Groups shown separately from ordinary Default Exceptions (APP-005, L1/L6).</summary>
public enum ProtectedComponentCategory
{
    CriticalOsProcess,
    Shell,
    Input,
    FocusManagerComponents,
    NonAppDefault,
}

/// <summary>
/// One Protected System Component. Components are not removable exceptions and FocusManager never terminates them.
/// <see cref="FullPath"/> is set for executables and for the system drive root; <see cref="Package"/> for packages.
/// The FocusManager placeholder has neither, because its verification is owned by T048.
/// </summary>
public sealed record ProtectedSystemComponent(
    string Key,
    ProtectedComponentCategory Category,
    string DisplayName,
    string Reason,
    string? FullPath,
    PackageIdentity? Package);

/// <summary>The inventory and the names of expected components that this host does not have.</summary>
public sealed record ProtectedComponentInventory(
    IReadOnlyList<ProtectedSystemComponent> Components,
    IReadOnlyList<string> Unresolved);

/// <summary>
/// Builds the Protected System Components inventory (L6, K1 Q12, FLD-004/I2). Executables resolve only inside the Windows
/// system directory or the Windows directory; packaged components resolve only to a Microsoft-published package identity.
/// No directory-wide exemption is produced.
/// </summary>
public sealed class ProtectedSystemComponentInventory
{
    private const string FocusManagerPlaceholderKey = "focusmanager-components";
    private const string SystemDriveRootKey = "system-drive-root";

    private static readonly ExecutableComponent[] Executables =
    [
        new("smss", "smss.exe", ProtectedComponentCategory.CriticalOsProcess, "Session Manager (smss.exe)",
            "Critical system process: creates user sessions; terminating it breaks the session.", ExecutableLocation.SystemDirectory),
        new("csrss", "csrss.exe", ProtectedComponentCategory.CriticalOsProcess, "Client/Server Runtime (csrss.exe)",
            "Critical system process: provides the Windows subsystem for every session.", ExecutableLocation.SystemDirectory),
        new("wininit", "wininit.exe", ProtectedComponentCategory.CriticalOsProcess, "Windows Start-up Application (wininit.exe)",
            "Critical system process: starts services and the session 0 environment.", ExecutableLocation.SystemDirectory),
        new("winlogon", "winlogon.exe", ProtectedComponentCategory.CriticalOsProcess, "Windows Logon (winlogon.exe)",
            "Critical system process: interactive logon and the secure attention sequence.", ExecutableLocation.SystemDirectory),
        new("services", "services.exe", ProtectedComponentCategory.CriticalOsProcess, "Service Control Manager (services.exe)",
            "Critical system process: runs and controls Windows services.", ExecutableLocation.SystemDirectory),
        new("lsass", "lsass.exe", ProtectedComponentCategory.CriticalOsProcess, "Local Security Authority (lsass.exe)",
            "Critical system process: authentication and security policy.", ExecutableLocation.SystemDirectory),
        new("ctfmon", "ctfmon.exe", ProtectedComponentCategory.Input, "Text Services Framework (ctfmon.exe)",
            "Input component: input methods and the language bar.", ExecutableLocation.SystemDirectory),
        new("explorer-shell", "explorer.exe", ProtectedComponentCategory.Shell, "Desktop shell (explorer.exe)",
            "Desktop shell: taskbar and desktop; never terminated (APP-005). Window behavior is a T032 Q4 question.", ExecutableLocation.WindowsDirectory),
    ];

    private static readonly PackageComponent[] Packages =
    [
        new("shell-experience-host", "Microsoft.Windows.ShellExperienceHost", ProtectedComponentCategory.Shell,
            "Shell Experience Host", "Windows shell package for taskbar and notification UI."),
        new("start-menu-experience-host", "Microsoft.Windows.StartMenuExperienceHost", ProtectedComponentCategory.Shell,
            "Start Menu Experience Host", "Windows shell package for the Start menu."),
        new("text-input-host", "MicrosoftWindows.Client.CBS", ProtectedComponentCategory.Input,
            "Text Input Host package", "Input component: touch keyboard and text-input UI package (identity only, no directory grant)."),
    ];

    private readonly IWindowsHostLocations _locations;
    private readonly IHostFileSystem _files;

    public ProtectedSystemComponentInventory(IWindowsHostLocations locations, IHostFileSystem files)
    {
        _locations = locations ?? throw new ArgumentNullException(nameof(locations));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    /// <param name="packages">Packages of the current user, as listed by <see cref="IPackageSource"/>.</param>
    public ProtectedComponentInventory Build(IReadOnlyList<PackageRecord> packages)
    {
        ArgumentNullException.ThrowIfNull(packages);

        var components = new List<ProtectedSystemComponent>();
        var unresolved = new List<string>();

        foreach (var executable in Executables)
        {
            var directory = executable.Location == ExecutableLocation.SystemDirectory
                ? _locations.SystemDirectory
                : _locations.WindowsDirectory;
            var path = Path.GetFullPath(Path.Combine(directory, executable.FileName));
            if (_files.FileExists(path))
            {
                components.Add(new ProtectedSystemComponent(executable.Key, executable.Category, executable.DisplayName, executable.Reason, path, Package: null));
            }
            else
            {
                unresolved.Add($"{executable.Key}: {executable.FileName} not found in {directory}");
            }
        }

        foreach (var package in Packages)
        {
            var match = packages.FirstOrDefault(candidate =>
                !candidate.IsFramework
                && candidate.IsMicrosoftPublished
                && string.Equals(candidate.Name, package.PackageName, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                unresolved.Add($"{package.Key}: package {package.PackageName} not installed for the current user");
                continue;
            }

            components.Add(new ProtectedSystemComponent(package.Key, package.Category, package.DisplayName, package.Reason, FullPath: null, match.ToIdentity()));
        }

        components.Add(new ProtectedSystemComponent(
            SystemDriveRootKey,
            ProtectedComponentCategory.NonAppDefault,
            "System drive root (without subfolders)",
            "Folder rule FLD-004 / I2: always allowed; it is not an application and does not grant its subfolders.",
            Path.GetFullPath(_locations.SystemDriveRoot),
            Package: null));

        components.Add(new ProtectedSystemComponent(
            FocusManagerPlaceholderKey,
            ProtectedComponentCategory.FocusManagerComponents,
            "FocusManager's own components",
            "Placeholder: verified installed FocusManager components are exempted only after T048 verification (K1 Q12). No exemption is granted here.",
            FullPath: null,
            Package: null));

        return new ProtectedComponentInventory(components, unresolved);
    }

    private enum ExecutableLocation
    {
        SystemDirectory,
        WindowsDirectory,
    }

    private sealed record ExecutableComponent(
        string Key,
        string FileName,
        ProtectedComponentCategory Category,
        string DisplayName,
        string Reason,
        ExecutableLocation Location);

    private sealed record PackageComponent(
        string Key,
        string PackageName,
        ProtectedComponentCategory Category,
        string DisplayName,
        string Reason);
}
