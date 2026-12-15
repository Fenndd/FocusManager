using FocusManager.Platform.Windows.Apps;
using Xunit;
using Xunit.Abstractions;

namespace FocusManager.Platform.Windows.Tests.Apps;

/// <summary>
/// Read-only check on the real Windows host: real Start menu shortcuts, real Get-AppxPackage listing and real file
/// probes. Nothing is written, installed, started or terminated. Clock and Calculator are reported, not required:
/// their presence depends on the host. The observed state is written to the test output for the T131 Result.
/// </summary>
public sealed class WindowsAppHostIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public WindowsAppHostIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Host_discovery_resolves_explorer_and_reports_clock_and_calculator_state()
    {
        var locations = new WindowsHostLocations();
        var files = new HostFileSystem();
        var packageSource = new PowerShellPackageSource();
        var discovery = new InstalledApplicationDiscovery(
            new StartMenuShortcutReader(locations),
            packageSource,
            files);
        var packages = await packageSource.GetPackagesAsync();

        var result = await discovery.DiscoverAsync();
        var resolution = new DefaultExceptionResolver(locations, files).Resolve(packages);
        var inventory = new ProtectedSystemComponentInventory(locations, files).Build(packages);

        _output.WriteLine($"OS: {Environment.OSVersion.VersionString} (64-bit process: {Environment.Is64BitProcess})");
        _output.WriteLine($"Discovered applications: {result.Applications.Count} (packaged: {result.Applications.Count(application => application.IsPackaged)})");
        _output.WriteLine($"Discovery warnings: {result.Warnings.Count}");
        foreach (var warning in result.Warnings)
        {
            _output.WriteLine($"  warning: {warning}");
        }

        foreach (var entry in resolution.Entries)
        {
            _output.WriteLine($"Default exception present: {entry.Key} -> {entry.ExecutablePath} (packaged: {entry.IsPackaged})");
        }

        foreach (var function in resolution.Absent)
        {
            _output.WriteLine($"Default exception absent: {function}");
        }

        _output.WriteLine($"Protected components listed: {inventory.Components.Count}; unresolved: {inventory.Unresolved.Count}");
        foreach (var line in inventory.Unresolved)
        {
            _output.WriteLine($"  unresolved: {line}");
        }

        Assert.Contains(resolution.Entries, entry => entry.Key == DefaultExceptionResolver.FileExplorerKey);
        Assert.True(files.FileExists(Path.Combine(locations.WindowsDirectory, "explorer.exe")));
        Assert.Empty(result.Warnings);
        Assert.All(result.Applications, application => Assert.True(files.FileExists(application.ExecutablePath)));
    }
}
