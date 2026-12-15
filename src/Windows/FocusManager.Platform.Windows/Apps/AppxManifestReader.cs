using System.Xml;
using System.Xml.Linq;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>
/// Executable and display name read from a package's <c>AppxManifest.xml</c>. <see cref="ExecutablePath"/> is the
/// full path of the declared primary executable; it is not checked for existence here.
/// </summary>
internal sealed record AppxManifestInfo(string? DisplayName, string? ExecutablePath);

/// <summary>Reads the installed manifest of a package. Read-only.</summary>
internal static class AppxManifestReader
{
    /// <summary>
    /// Returns the manifest information for an application package, or null for framework and resource packages,
    /// packages without a readable manifest, and malformed manifests.
    /// </summary>
    public static AppxManifestInfo? Read(PackageRecord package, IHostFileSystem files)
    {
        if (package.IsFramework || package.IsResourcePackage || string.IsNullOrWhiteSpace(package.InstallLocation))
        {
            return null;
        }

        var xml = files.TryReadAllText(Path.Combine(package.InstallLocation, "AppxManifest.xml"));
        if (xml is null)
        {
            return null;
        }

        try
        {
            return Parse(xml, package.InstallLocation);
        }
        catch (XmlException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Parses manifest text; throws <see cref="XmlException"/> when the XML is malformed.</summary>
    internal static AppxManifestInfo Parse(string xml, string installLocation)
    {
        var document = XDocument.Parse(xml);
        var root = document.Root ?? throw new XmlException("The manifest has no root element.");

        var displayName = root.Descendants()
            .FirstOrDefault(element => element.Name.LocalName == "DisplayName")?.Value.Trim();
        if (string.IsNullOrEmpty(displayName) || displayName.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
        {
            // Localized names stored as resources cannot be resolved here; callers fall back to the package name.
            displayName = null;
        }

        // The primary application is the first declared Application with an executable. Secondary Application
        // elements (for example the ClockWidgets.exe helper in the Alarms package) are not the app.
        var primary = root.Descendants()
            .FirstOrDefault(element => element.Name.LocalName == "Application" && element.Attribute("Executable") is not null);

        string? executablePath = null;
        var relative = primary?.Attribute("Executable")?.Value.Trim();
        if (!string.IsNullOrEmpty(relative) && !Path.IsPathRooted(relative) && !relative.Contains(".."))
        {
            executablePath = Path.GetFullPath(Path.Combine(installLocation, relative));
        }

        return new AppxManifestInfo(displayName, executablePath);
    }
}
