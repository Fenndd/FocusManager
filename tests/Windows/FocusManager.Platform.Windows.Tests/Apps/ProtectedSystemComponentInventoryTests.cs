using FocusManager.Platform.Windows.Apps;
using Xunit;

namespace FocusManager.Platform.Windows.Tests.Apps;

public sealed class ProtectedSystemComponentInventoryTests
{
    private const string MicrosoftPublisher = "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";
    private const string ShellInstall = @"C:\Windows\SystemApps\Microsoft.Windows.ShellExperienceHost_cw5n1h2txyewy";

    private static FakeWindowsHost CriticalHost()
    {
        var host = new FakeWindowsHost();
        foreach (var file in new[] { "smss.exe", "csrss.exe", "wininit.exe", "winlogon.exe", "services.exe", "lsass.exe", "ctfmon.exe" })
        {
            host.WithFile(Path.Combine(FakeWindowsHost.SystemDir, file));
        }

        return host.WithFile(Path.Combine(FakeWindowsHost.WindowsDir, "explorer.exe"));
    }

    private static ProtectedComponentInventory Build(FakeWindowsHost host) =>
        new ProtectedSystemComponentInventory(host, host).Build(host.Packages);

    [Fact]
    public void Critical_processes_and_input_components_resolve_to_system_directory_paths_with_reasons()
    {
        var inventory = Build(CriticalHost());

        var processes = inventory.Components
            .Where(component => component.Category == ProtectedComponentCategory.CriticalOsProcess)
            .ToList();
        Assert.Equal(6, processes.Count);
        foreach (var process in processes)
        {
            Assert.False(string.IsNullOrWhiteSpace(process.Reason));
            Assert.StartsWith(FakeWindowsHost.SystemDir + @"\", process.FullPath, StringComparison.OrdinalIgnoreCase);
        }

        var input = Assert.Single(inventory.Components, component => component.Key == "ctfmon");
        Assert.Equal(ProtectedComponentCategory.Input, input.Category);
        Assert.Equal(Path.Combine(FakeWindowsHost.SystemDir, "ctfmon.exe"), input.FullPath);
    }

    [Fact]
    public void Desktop_shell_resolves_to_the_windows_directory()
    {
        var inventory = Build(CriticalHost());

        var shell = Assert.Single(inventory.Components, component => component.Key == "explorer-shell");
        Assert.Equal(ProtectedComponentCategory.Shell, shell.Category);
        Assert.Equal(Path.Combine(FakeWindowsHost.WindowsDir, "explorer.exe"), shell.FullPath);
    }

    [Fact]
    public void Missing_components_are_reported_as_unresolved_rather_than_listed()
    {
        var host = new FakeWindowsHost()
            .WithFile(Path.Combine(FakeWindowsHost.SystemDir, "lsass.exe"));

        var inventory = Build(host);

        Assert.Contains(inventory.Components, component => component.Key == "lsass");
        Assert.DoesNotContain(inventory.Components, component => component.Key == "smss");
        Assert.Contains(inventory.Unresolved, line => line.StartsWith("smss:", StringComparison.Ordinal));
        Assert.Contains(inventory.Unresolved, line => line.StartsWith("text-input-host:", StringComparison.Ordinal));
    }

    [Fact]
    public void Shell_packages_resolve_to_package_identity_without_a_path()
    {
        var host = CriticalHost()
            .WithPackage("Microsoft.Windows.ShellExperienceHost", MicrosoftPublisher, ShellInstall, executable: null);

        var inventory = Build(host);

        var component = Assert.Single(inventory.Components, component => component.Key == "shell-experience-host");
        Assert.Equal(ProtectedComponentCategory.Shell, component.Category);
        Assert.Null(component.FullPath);
        Assert.NotNull(component.Package);
        Assert.Equal("Microsoft.Windows.ShellExperienceHost", component.Package!.Name);
        Assert.False(string.IsNullOrWhiteSpace(component.Reason));
    }

    [Fact]
    public void Windows_shell_packages_signed_as_Microsoft_Windows_are_recognized()
    {
        var host = CriticalHost()
            .WithPackage("Microsoft.Windows.ShellExperienceHost", "CN=Microsoft Windows, O=Microsoft Corporation, L=Redmond, S=Washington, C=US", ShellInstall, executable: null);

        var inventory = Build(host);

        var component = Assert.Single(inventory.Components, component => component.Key == "shell-experience-host");
        Assert.Equal("CN=Microsoft Windows, O=Microsoft Corporation, L=Redmond, S=Washington, C=US", component.Package!.Publisher);
    }

    [Theory]
    [InlineData("CN=Microsoft Windows Evil, O=Evil")]
    [InlineData("CN=Microsoft Windows, O=Microsoft Corporation, L=Redmond, S=Washington, C=US, O=Evil")]
    [InlineData("CN=Evil, CN=Microsoft Windows, O=Microsoft Corporation, L=Redmond, S=Washington, C=US")]
    public void Spoofed_shell_publisher_names_are_not_protected_components(string spoofedPublisher)
    {
        var host = CriticalHost()
            .WithPackage("Microsoft.Windows.ShellExperienceHost", spoofedPublisher, ShellInstall, executable: null);

        var inventory = Build(host);

        Assert.DoesNotContain(inventory.Components, component => component.Key == "shell-experience-host");
        Assert.Contains(inventory.Unresolved, line => line.StartsWith("shell-experience-host:", StringComparison.Ordinal));
    }

    [Fact]
    public void Exact_shell_publisher_with_a_foreign_publisher_id_suffix_is_not_protected()
    {
        var host = CriticalHost()
            .WithPackage(
                "Microsoft.Windows.ShellExperienceHost",
                "CN=Microsoft Windows, O=Microsoft Corporation, L=Redmond, S=Washington, C=US",
                ShellInstall,
                executable: null,
                familyNameOverride: "Microsoft.Windows.ShellExperienceHost_8wekyb3d8bbwe");

        var inventory = Build(host);

        Assert.DoesNotContain(inventory.Components, component => component.Key == "shell-experience-host");
    }

    [Fact]
    public void Package_with_a_non_microsoft_publisher_is_not_treated_as_a_protected_component()
    {
        var host = CriticalHost()
            .WithPackage("Microsoft.Windows.ShellExperienceHost", "CN=Someone Else", ShellInstall, executable: null);

        var inventory = Build(host);

        Assert.DoesNotContain(inventory.Components, component => component.Key == "shell-experience-host");
    }

    [Fact]
    public void System_drive_root_is_listed_as_a_non_app_default()
    {
        var inventory = Build(CriticalHost());

        var root = Assert.Single(inventory.Components, component => component.Key == "system-drive-root");
        Assert.Equal(ProtectedComponentCategory.NonAppDefault, root.Category);
        Assert.Equal(@"C:\", root.FullPath);
        Assert.Contains("FLD-004", root.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void FocusManager_placeholder_is_listed_for_T048_verification()
    {
        var inventory = Build(CriticalHost());

        var placeholder = Assert.Single(
            inventory.Components,
            component => component.Category == ProtectedComponentCategory.FocusManagerComponents);
        Assert.Contains("T048", placeholder.Reason, StringComparison.Ordinal);
        Assert.Null(placeholder.FullPath);
        Assert.Null(placeholder.Package);
    }

    [Fact]
    public void Every_entry_has_a_reason_and_a_path_or_identity_except_the_placeholder()
    {
        var host = CriticalHost()
            .WithPackage("Microsoft.Windows.StartMenuExperienceHost", MicrosoftPublisher, ShellInstall, executable: null);

        var inventory = Build(host);

        Assert.NotEmpty(inventory.Components);
        foreach (var component in inventory.Components)
        {
            Assert.False(string.IsNullOrWhiteSpace(component.Reason), component.Key);
            if (component.Category == ProtectedComponentCategory.FocusManagerComponents)
            {
                continue;
            }

            Assert.True(component.FullPath is not null || component.Package is not null, component.Key);
        }
    }

    [Fact]
    public void No_entry_is_a_directory_grant_for_system_or_windowsapps_directories()
    {
        var inventory = Build(CriticalHost());

        foreach (var component in inventory.Components.Where(component => component.FullPath is not null))
        {
            var path = component.FullPath!.TrimEnd('\\');
            if (component.Category == ProtectedComponentCategory.NonAppDefault)
            {
                continue;
            }

            Assert.EndsWith(".exe", path, StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual(FakeWindowsHost.SystemDir, path, StringComparer.OrdinalIgnoreCase);
            Assert.NotEqual(FakeWindowsHost.WindowsDir, path, StringComparer.OrdinalIgnoreCase);
        }
    }
}
