using FocusManager.Platform.Windows.Apps;
using Xunit;

namespace FocusManager.Platform.Windows.Tests.Apps;

public sealed class DefaultExceptionResolverTests
{
    private const string MicrosoftPublisher = "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";
    private const string AlarmsInstall = @"C:\Program Files\WindowsApps\Microsoft.WindowsAlarms_11.0_x64__8wekyb3d8bbwe";
    private const string CalculatorInstall = @"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator_11.0_x64__8wekyb3d8bbwe";

    private static FakeWindowsHost InstalledExplorer() =>
        new FakeWindowsHost().WithFile(Path.Combine(FakeWindowsHost.WindowsDir, "explorer.exe"));

    private static DefaultExceptionResolution Resolve(FakeWindowsHost host) =>
        new DefaultExceptionResolver(host, host).Resolve(host.Packages);

    [Fact]
    public void Resolves_the_installed_subset_of_explorer_clock_and_calculator_with_stable_keys()
    {
        var host = InstalledExplorer()
            .WithPackage("Microsoft.WindowsAlarms", MicrosoftPublisher, AlarmsInstall, "Alarms.exe")
            .WithPackage("Microsoft.WindowsCalculator", MicrosoftPublisher, CalculatorInstall, "Calculator.exe");

        var resolution = Resolve(host);

        Assert.Empty(resolution.Absent);
        Assert.Equal(
            [DefaultExceptionResolver.FileExplorerKey, DefaultExceptionResolver.ClockKey, DefaultExceptionResolver.CalculatorKey],
            resolution.Entries.Select(entry => entry.Key));
        var explorer = resolution.Entries[0];
        Assert.Equal(Path.Combine(FakeWindowsHost.WindowsDir, "explorer.exe"), explorer.ExecutablePath);
        Assert.False(explorer.IsPackaged);
        Assert.False(explorer.IsRemovable);
        Assert.True(resolution.Entries[1].IsRemovable);
        Assert.True(resolution.Entries[2].IsRemovable);
        Assert.True(resolution.Entries[1].IsPackaged);
        Assert.Equal(Path.GetFullPath(Path.Combine(AlarmsInstall, "Alarms.exe")), resolution.Entries[1].ExecutablePath);
        Assert.Equal(Path.GetFullPath(Path.Combine(CalculatorInstall, "Calculator.exe")), resolution.Entries[2].ExecutablePath);
    }

    [Fact]
    public void Omits_an_absent_clock_and_reports_it_without_installing_anything()
    {
        var host = InstalledExplorer()
            .WithPackage("Microsoft.WindowsCalculator", MicrosoftPublisher, CalculatorInstall, "Calculator.exe");

        var resolution = Resolve(host);

        Assert.Equal(
            [DefaultExceptionResolver.FileExplorerKey, DefaultExceptionResolver.CalculatorKey],
            resolution.Entries.Select(entry => entry.Key));
        Assert.Equal([DefaultExceptionFunction.Clock], resolution.Absent);
    }

    [Fact]
    public void Omits_a_missing_explorer_executable()
    {
        var host = new FakeWindowsHost();

        var resolution = Resolve(host);

        Assert.Empty(resolution.Entries);
        Assert.Contains(DefaultExceptionFunction.FileExplorer, resolution.Absent);
        Assert.Contains(DefaultExceptionFunction.Clock, resolution.Absent);
        Assert.Contains(DefaultExceptionFunction.Calculator, resolution.Absent);
    }

    [Fact]
    public void Ignores_a_package_with_a_matching_name_that_is_not_microsoft_published()
    {
        var host = InstalledExplorer()
            .WithPackage("Microsoft.WindowsCalculator", "CN=Someone Else", CalculatorInstall, "Calculator.exe");

        var resolution = Resolve(host);

        Assert.DoesNotContain(resolution.Entries, entry => entry.Function == DefaultExceptionFunction.Calculator);
        Assert.Contains(DefaultExceptionFunction.Calculator, resolution.Absent);
    }

    [Theory]
    [InlineData("CN=Microsoft Corporation Evil, O=Evil")]
    [InlineData("CN=Evil CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US")]
    [InlineData("CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US, O=Evil")]
    public void Spoofed_publisher_names_do_not_match_a_Microsoft_default(string spoofedPublisher)
    {
        var host = InstalledExplorer()
            .WithPackage("Microsoft.WindowsCalculator", spoofedPublisher, CalculatorInstall, "Calculator.exe");

        var resolution = Resolve(host);

        Assert.DoesNotContain(resolution.Entries, entry => entry.Function == DefaultExceptionFunction.Calculator);
        Assert.Contains(DefaultExceptionFunction.Calculator, resolution.Absent);
    }

    [Fact]
    public void Exact_Microsoft_publisher_with_a_foreign_publisher_id_suffix_does_not_match()
    {
        var host = InstalledExplorer()
            .WithPackage(
                "Microsoft.WindowsCalculator",
                MicrosoftPublisher,
                CalculatorInstall,
                "Calculator.exe",
                familyNameOverride: "Microsoft.WindowsCalculator_abcdefghijklm");

        var resolution = Resolve(host);

        Assert.Contains(DefaultExceptionFunction.Calculator, resolution.Absent);
    }

    [Fact]
    public void Packaged_entry_without_an_installed_executable_is_treated_as_absent()
    {
        var host = InstalledExplorer()
            .WithPackage("Microsoft.WindowsAlarms", MicrosoftPublisher, AlarmsInstall, "Alarms.exe", executableInstalled: false);

        var resolution = Resolve(host);

        Assert.Contains(DefaultExceptionFunction.Clock, resolution.Absent);
    }

    [Fact]
    public void No_entry_grants_a_directory_such_as_Windows_or_WindowsApps()
    {
        var host = InstalledExplorer()
            .WithPackage("Microsoft.WindowsAlarms", MicrosoftPublisher, AlarmsInstall, "Alarms.exe")
            .WithPackage("Microsoft.WindowsCalculator", MicrosoftPublisher, CalculatorInstall, "Calculator.exe");

        var resolution = Resolve(host);

        Assert.NotEmpty(resolution.Entries);
        foreach (var entry in resolution.Entries)
        {
            Assert.EndsWith(".exe", entry.ExecutablePath, StringComparison.OrdinalIgnoreCase);
            Assert.True(host.FileExists(entry.ExecutablePath), entry.ExecutablePath);
            Assert.False(host.DirectoryExists(entry.ExecutablePath), entry.ExecutablePath);
            Assert.NotEqual(FakeWindowsHost.WindowsDir, entry.ExecutablePath, StringComparer.OrdinalIgnoreCase);
            Assert.NotEqual(
                @"C:\Program Files\WindowsApps",
                entry.ExecutablePath.TrimEnd('\\'),
                StringComparer.OrdinalIgnoreCase);
        }
    }
}
