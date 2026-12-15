using FocusManager.Platform.Windows.Apps;
using Xunit;

namespace FocusManager.Platform.Windows.Tests.Apps;

public sealed class InstalledApplicationDiscoveryTests
{
    private const string PackageInstall = @"C:\Program Files\WindowsApps\Contoso.Notes_1.0.0.0_x64__abc";
    private const string Publisher = "CN=Contoso";

    private static InstalledApplicationDiscovery Create(FakeWindowsHost host) =>
        new(host, host, host);

    [Fact]
    public async Task Deduplicates_shortcuts_by_normalized_full_path()
    {
        var host = new FakeWindowsHost()
            .WithFile(@"C:\Apps\Tool\tool.exe")
            .WithShortcut("Tool", @"""C:\Apps\Tool\tool.exe""")
            .WithShortcut("Tool copy", @"c:\apps\tool\TOOL.exe")
            .WithShortcut("Tool via parent", @"C:\Apps\Tool\..\Tool\tool.exe");

        var result = await Create(host).DiscoverAsync();

        var application = Assert.Single(result.Applications);
        Assert.Equal(@"C:\Apps\Tool\tool.exe", application.ExecutablePath);
        Assert.Equal(InstalledApplicationSource.StartMenuShortcut, application.Source);
        Assert.False(application.IsPackaged);
    }

    [Fact]
    public async Task Removes_nonexistent_shortcut_targets()
    {
        var host = new FakeWindowsHost()
            .WithShortcut("Gone", @"C:\Apps\Gone\gone.exe")
            .WithFile(@"C:\Apps\Present\present.exe")
            .WithShortcut("Present", @"C:\Apps\Present\present.exe");

        var result = await Create(host).DiscoverAsync();

        var application = Assert.Single(result.Applications);
        Assert.Equal("Present", application.DisplayName);
    }

    [Fact]
    public async Task Packaged_entries_are_flagged_and_carry_their_identity()
    {
        var host = new FakeWindowsHost()
            .WithPackage("Contoso.Notes", Publisher, PackageInstall, "Notes\\Notes.exe", displayName: "Contoso Notes");

        var result = await Create(host).DiscoverAsync();

        var application = Assert.Single(result.Applications);
        Assert.True(application.IsPackaged);
        Assert.Equal(InstalledApplicationSource.PackagedApplication, application.Source);
        Assert.Equal("Contoso Notes", application.DisplayName);
        Assert.Equal(Path.GetFullPath(Path.Combine(PackageInstall, "Notes\\Notes.exe")), application.ExecutablePath);
        Assert.NotNull(application.Package);
        Assert.Equal("Contoso.Notes", application.Package!.Name);
        Assert.Equal("Contoso.Notes_8wekyb3d8bbwe", application.Package.FamilyName);
    }

    [Fact]
    public async Task Packaged_entry_keeps_its_identity_when_a_shortcut_points_to_the_same_file()
    {
        var executable = Path.GetFullPath(Path.Combine(PackageInstall, "Notes.exe"));
        var host = new FakeWindowsHost()
            .WithPackage("Contoso.Notes", Publisher, PackageInstall, "Notes.exe", displayName: "Contoso Notes")
            .WithShortcut("Notes", executable);

        var result = await Create(host).DiscoverAsync();

        var application = Assert.Single(result.Applications);
        Assert.True(application.IsPackaged);
    }

    [Fact]
    public async Task Excludes_directory_identities_and_targets_that_are_not_executables()
    {
        var host = new FakeWindowsHost()
            .WithDirectory(@"C:\Apps\Folder.exe")
            .WithFile(@"C:\Apps\Folder.exe\placeholder")
            .WithShortcut("Folder named exe", @"C:\Apps\Folder.exe")
            .WithShortcut("Plain folder", @"C:\Apps")
            .WithFile(@"C:\Windows\System32\control.msc")
            .WithShortcut("Console", @"C:\Windows\System32\control.msc")
            .WithFile(@"C:\Apps\Script.bat")
            .WithShortcut("Script", @"C:\Apps\Script.bat");

        var result = await Create(host).DiscoverAsync();

        Assert.Empty(result.Applications);
    }

    [Fact]
    public async Task Rejects_relative_shortcut_targets()
    {
        var relative = "tool.exe";
        var host = new FakeWindowsHost()
            .WithFile(Path.GetFullPath(relative))
            .WithShortcut("Relative", relative);

        var result = await Create(host).DiscoverAsync();

        Assert.Empty(result.Applications);
    }

    [Fact]
    public async Task Skips_framework_resource_and_packages_without_a_declared_executable()
    {
        var host = new FakeWindowsHost()
            .WithPackage("Contoso.Runtime", Publisher, @"C:\Program Files\WindowsApps\Runtime_1_x64__abc", "runtime.exe", isFramework: true)
            .WithPackage("Contoso.Resources", Publisher, @"C:\Program Files\WindowsApps\Resources_1_x64__abc", "res.exe", isResourcePackage: true)
            .WithPackage("Contoso.Uwp", Publisher, @"C:\Program Files\WindowsApps\Uwp_1_x64__abc", executable: null, displayName: "UWP");

        var result = await Create(host).DiscoverAsync();

        Assert.Empty(result.Applications);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public async Task Package_listing_failure_keeps_shortcuts_and_reports_a_warning()
    {
        var host = new FakeWindowsHost()
            .WithFile(@"C:\Apps\Tool\tool.exe")
            .WithShortcut("Tool", @"C:\Apps\Tool\tool.exe");
        host.PackageFailure = new InvalidOperationException("boom");

        var result = await Create(host).DiscoverAsync();

        Assert.Single(result.Applications);
        var warning = Assert.Single(result.Warnings);
        Assert.Contains("boom", warning, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Per_shortcut_warnings_from_the_reader_are_reported_in_the_discovery_result()
    {
        var host = new FakeWindowsHost()
            .WithFile(@"C:\Apps\Tool\tool.exe")
            .WithShortcut("Tool", @"C:\Apps\Tool\tool.exe");
        host.ShortcutWarnings.Add("Shortcut could not be read (broken.lnk): denied");

        var result = await Create(host).DiscoverAsync();

        Assert.Single(result.Applications);
        Assert.Contains(result.Warnings, warning => warning.Contains("broken.lnk", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Shortcut_read_failure_keeps_packaged_entries_and_reports_a_warning()
    {
        var host = new FakeWindowsHost()
            .WithPackage("Contoso.Notes", Publisher, PackageInstall, "Notes.exe");
        host.ShortcutFailure = new IOException("shortcut folder unavailable");

        var result = await Create(host).DiscoverAsync();

        Assert.Single(result.Applications);
        Assert.Contains(result.Warnings, warning => warning.Contains("shortcut folder unavailable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Result_is_sorted_by_display_name_then_path()
    {
        var host = new FakeWindowsHost()
            .WithFile(@"C:\Apps\b\beta.exe").WithShortcut("beta", @"C:\Apps\b\beta.exe")
            .WithFile(@"C:\Apps\a\Alpha.exe").WithShortcut("Alpha", @"C:\Apps\a\Alpha.exe");

        var result = await Create(host).DiscoverAsync();

        Assert.Equal(["Alpha", "beta"], result.Applications.Select(application => application.DisplayName));
    }
}
