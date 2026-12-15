using FocusManager.Platform.Windows.Apps;
using Xunit;

namespace FocusManager.Platform.Windows.Tests.Apps;

public sealed class PowerShellPackageSourceParseTests
{
    [Fact]
    public void Parses_an_array_of_packages_and_skips_entries_without_identity()
    {
        const string json = """
            [
              {"Name":"Contoso.Notes","Publisher":"CN=Contoso","PackageFamilyName":"Contoso.Notes_abc","PackageFullName":"Contoso.Notes_1.0.0.0_x64__abc","InstallLocation":"C:\\Program Files\\WindowsApps\\Contoso","IsFramework":false,"IsResourcePackage":false},
              {"Name":"NoFullName","Publisher":"CN=X"}
            ]
            """;

        var packages = PowerShellPackageSource.ParseJson(json);

        var package = Assert.Single(packages);
        Assert.Equal("Contoso.Notes", package.Name);
        Assert.Equal("Contoso.Notes_1.0.0.0_x64__abc", package.FullName);
        Assert.Equal(@"C:\Program Files\WindowsApps\Contoso", package.InstallLocation);
        Assert.False(package.IsFramework);
    }

    [Fact]
    public void Parses_a_single_object_as_one_package_with_flags()
    {
        const string json = """
            {"Name":"Microsoft.VCLibs","Publisher":"CN=Microsoft Corporation","PackageFamilyName":"Microsoft.VCLibs_x","PackageFullName":"Microsoft.VCLibs_14_x64__x","InstallLocation":"C:\\x","IsFramework":true,"IsResourcePackage":false}
            """;

        var package = Assert.Single(PowerShellPackageSource.ParseJson(json));

        Assert.True(package.IsFramework);
        Assert.False(package.IsResourcePackage);
    }

    [Fact]
    public void Empty_output_means_no_packages()
    {
        Assert.Empty(PowerShellPackageSource.ParseJson(string.Empty));
        Assert.Empty(PowerShellPackageSource.ParseJson("  \r\n"));
    }
}
