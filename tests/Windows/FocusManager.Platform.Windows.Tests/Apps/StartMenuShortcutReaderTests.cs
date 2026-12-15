using System.Runtime.InteropServices;
using FocusManager.Platform.Windows.Apps;
using Xunit;

namespace FocusManager.Platform.Windows.Tests.Apps;

public sealed class StartMenuShortcutReaderTests
{
    private const string UserFolder = @"C:\Users\test\AppData\Roaming\Microsoft\Windows\Start Menu\Programs";
    private const string CommonFolder = @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs";

    private static StartMenuShortcutReader Create(FakeStartMenuFileSystem files) =>
        new(new FakeLocations(UserFolder, CommonFolder), files);

    [Fact]
    public void Unreadable_shortcuts_are_skipped_with_one_warning_each_and_the_others_are_kept()
    {
        var files = new FakeStartMenuFileSystem();
        files.Folders[UserFolder] = [UserFolder + @"\a.lnk", UserFolder + @"\b.lnk", UserFolder + @"\c.lnk"];
        files.TargetFailures[UserFolder + @"\a.lnk"] = new UnauthorizedAccessException("denied");
        files.TargetFailures[UserFolder + @"\b.lnk"] = new FileNotFoundException("gone");
        files.Targets[UserFolder + @"\c.lnk"] = @"C:\Apps\c\c.exe";

        var result = Create(files).ReadShortcuts();

        var shortcut = Assert.Single(result.Shortcuts);
        Assert.Equal("c", shortcut.DisplayName);
        Assert.Equal(@"C:\Apps\c\c.exe", shortcut.TargetPath);
        Assert.Equal(2, result.Warnings.Count);
        Assert.Contains(result.Warnings, warning => warning.Contains("a.lnk", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, warning => warning.Contains("b.lnk", StringComparison.Ordinal));
    }

    [Fact]
    public void Unparseable_link_with_a_COM_error_is_skipped_with_a_warning()
    {
        var files = new FakeStartMenuFileSystem();
        files.Folders[UserFolder] = [UserFolder + @"\broken.lnk"];
        files.TargetFailures[UserFolder + @"\broken.lnk"] = new COMException("The file cannot be loaded.", unchecked((int)0x80004005));

        var result = Create(files).ReadShortcuts();

        Assert.Empty(result.Shortcuts);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void Folder_deleted_mid_scan_is_skipped_and_the_other_folder_is_still_read()
    {
        var files = new FakeStartMenuFileSystem();
        files.FolderFailures[UserFolder] = new DirectoryNotFoundException("deleted during scan");
        files.Folders[CommonFolder] = [CommonFolder + @"\Tool.lnk"];
        files.Targets[CommonFolder + @"\Tool.lnk"] = @"C:\Apps\Tool\tool.exe";

        var result = Create(files).ReadShortcuts();

        Assert.Single(result.Shortcuts);
        var warning = Assert.Single(result.Warnings);
        Assert.Contains("deleted during scan", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void Shortcut_with_an_empty_target_is_kept_without_a_warning()
    {
        var files = new FakeStartMenuFileSystem();
        files.Folders[UserFolder] = [UserFolder + @"\Empty.lnk"];
        files.Targets[UserFolder + @"\Empty.lnk"] = null;

        var result = Create(files).ReadShortcuts();

        var shortcut = Assert.Single(result.Shortcuts);
        Assert.Null(shortcut.TargetPath);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Unexpected_exception_is_not_swallowed()
    {
        var files = new FakeStartMenuFileSystem();
        files.Folders[UserFolder] = [UserFolder + @"\x.lnk"];
        files.TargetFailures[UserFolder + @"\x.lnk"] = new InvalidOperationException("programming error");

        Assert.Throws<InvalidOperationException>(() => Create(files).ReadShortcuts());
    }

    [Fact]
    public void Missing_folder_yields_no_shortcuts_and_no_warning()
    {
        var files = new FakeStartMenuFileSystem();

        var result = Create(files).ReadShortcuts();

        Assert.Empty(result.Shortcuts);
        Assert.Empty(result.Warnings);
    }

    private sealed record FakeLocations(params string[] Directories) : IWindowsHostLocations
    {
        public string SystemDirectory => FakeWindowsHost.SystemDir;

        public string WindowsDirectory => FakeWindowsHost.WindowsDir;

        public string SystemDriveRoot => FakeWindowsHost.SystemRoot;

        public IReadOnlyList<string> StartMenuProgramDirectories => Directories;
    }

    private sealed class FakeStartMenuFileSystem : IStartMenuFileSystem
    {
        public Dictionary<string, IReadOnlyList<string>> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, Exception> FolderFailures { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string?> Targets { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, Exception> TargetFailures { get; } = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<string> EnumerateShortcutFiles(string directory)
        {
            if (FolderFailures.TryGetValue(directory, out var failure))
            {
                throw failure;
            }

            return Folders.TryGetValue(directory, out var files) ? files : [];
        }

        public string? ReadTargetPath(string shortcutPath)
        {
            if (TargetFailures.TryGetValue(shortcutPath, out var failure))
            {
                throw failure;
            }

            return Targets.TryGetValue(shortcutPath, out var target) ? target : null;
        }
    }
}
