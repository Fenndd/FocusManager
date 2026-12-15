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
        // DTDs are prohibited outright (no entity expansion and no external resources), and no resolver is attached.
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        using var reader = XmlReader.Create(new StringReader(xml), settings);
        var document = XDocument.Load(reader);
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

        var executablePath = ResolveInsidePackage(installLocation, primary?.Attribute("Executable")?.Value.Trim());
        return new AppxManifestInfo(displayName, executablePath);
    }

    /// <summary>
    /// Resolves a manifest-relative executable to a full path, but only when it stays inside the package folder after
    /// normalization. Rooted values (<c>C:\...</c>, <c>\\server\...</c>) and escapes (<c>sub\..\..\x.exe</c>) yield null.
    /// </summary>
    private static string? ResolveInsidePackage(string installLocation, string? relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative))
        {
            return null;
        }

        try
        {
            var root = Path.GetFullPath(installLocation).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            var candidate = Path.GetFullPath(Path.Combine(root, relative));
            var contained = candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase) && candidate.Length > root.Length;
            return contained ? candidate : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }
}
