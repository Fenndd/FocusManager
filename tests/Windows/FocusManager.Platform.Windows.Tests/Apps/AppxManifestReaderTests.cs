using FocusManager.Platform.Windows.Apps;
using Xunit;

namespace FocusManager.Platform.Windows.Tests.Apps;

public sealed class AppxManifestReaderTests
{
    private const string Install = @"C:\Program Files\WindowsApps\Microsoft.WindowsAlarms_1_x64__8wekyb3d8bbwe";

    [Fact]
    public void Primary_application_is_the_first_declared_executable_not_a_secondary_helper()
    {
        const string xml = """
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Properties><DisplayName>ms-resource:AppStoreName</DisplayName></Properties>
              <Applications>
                <Application Id="App" Executable="Time.exe" EntryPoint="Time.App" />
                <Application Id="ClockWidgets" Executable="ClockWidgets\ClockWidgets.exe" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        var info = AppxManifestReader.Parse(xml, Install);

        Assert.Equal(Path.GetFullPath(Path.Combine(Install, "Time.exe")), info.ExecutablePath);
        Assert.Null(info.DisplayName);
    }

    [Fact]
    public void Manifest_without_an_executable_yields_no_executable_path()
    {
        const string xml = """
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Properties><DisplayName>Contoso Service</DisplayName></Properties>
              <Applications>
                <Application Id="App" EntryPoint="Contoso.Background" />
              </Applications>
            </Package>
            """;

        var info = AppxManifestReader.Parse(xml, Install);

        Assert.Null(info.ExecutablePath);
        Assert.Equal("Contoso Service", info.DisplayName);
    }

    [Fact]
    public void Executable_that_escapes_the_package_folder_is_rejected()
    {
        const string xml = """
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Applications>
                <Application Id="App" Executable="..\..\evil.exe" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        var info = AppxManifestReader.Parse(xml, Install);

        Assert.Null(info.ExecutablePath);
    }

    [Theory]
    [InlineData(@"sub\..\..\x.exe")]
    [InlineData(@"..\x.exe")]
    [InlineData(@"C:\Windows\System32\cmd.exe")]
    [InlineData(@"\Windows\System32\cmd.exe")]
    [InlineData(@"\\server\share\x.exe")]
    [InlineData(@"C:x.exe")]
    public void Executable_escaping_or_rooted_outside_the_package_folder_yields_no_executable(string relative)
    {
        var xml = $"""
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Applications>
                <Application Id="App" Executable="{relative}" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        var info = AppxManifestReader.Parse(xml, Install);

        Assert.Null(info.ExecutablePath);
    }

    [Fact]
    public void Executable_that_normalizes_to_a_path_inside_the_package_is_accepted()
    {
        const string xml = """
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Applications>
                <Application Id="App" Executable="sub\..\Tool.exe" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        var info = AppxManifestReader.Parse(xml, Install);

        Assert.Equal(Path.GetFullPath(Path.Combine(Install, "Tool.exe")), info.ExecutablePath);
    }

    [Fact]
    public void Manifest_with_a_DOCTYPE_is_rejected()
    {
        const string xml = """
            <?xml version="1.0"?>
            <!DOCTYPE Package [ <!ENTITY secret SYSTEM "file:///C:/Windows/win.ini"> ]>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Properties><DisplayName>&secret;</DisplayName></Properties>
            </Package>
            """;

        Assert.Throws<System.Xml.XmlException>(() => AppxManifestReader.Parse(xml, Install));
    }

    [Fact]
    public void Manifest_with_a_DOCTYPE_is_treated_as_unavailable_by_Read()
    {
        const string xml = """
            <!DOCTYPE Package [ <!ENTITY e "x"> ]>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Applications><Application Id="App" Executable="Tool.exe" /></Applications>
            </Package>
            """;
        var package = new PackageRecord("Contoso.Dtd", "CN=Contoso", "Contoso.Dtd_x", "Contoso.Dtd_1_x64__x", Install, false, false);
        var files = new BrokenManifestFiles(Path.Combine(Install, "AppxManifest.xml"), xml);

        Assert.Null(AppxManifestReader.Read(package, files));
    }

    [Fact]
    public void Malformed_manifest_is_treated_as_unavailable()
    {
        var package = new PackageRecord("Contoso.Broken", "CN=Contoso", "Contoso.Broken_x", "Contoso.Broken_1_x64__x", Install, false, false);
        var files = new BrokenManifestFiles(Path.Combine(Install, "AppxManifest.xml"));

        Assert.Null(AppxManifestReader.Read(package, files));
    }

    private sealed class BrokenManifestFiles(string manifestPath, string? text = null) : IHostFileSystem
    {
        public bool FileExists(string path) => false;

        public bool DirectoryExists(string path) => false;

        public string? TryReadAllText(string path) =>
            path == manifestPath ? text ?? "<Package><Applications>" : null;
    }
}
