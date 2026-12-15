namespace FocusManager.Platform.Windows.Apps;

/// <summary>Identity of an installed packaged (MSIX / Store) application for the current user.</summary>
/// <param name="Name">Package name from the manifest identity.</param>
/// <param name="Publisher">Manifest publisher, for example <c>CN=Microsoft Corporation, ...</c>.</param>
/// <param name="FamilyName">Package family name; stable across versions of one package.</param>
/// <param name="FullName">Package full name; contains the version, so it changes on update (T032 Q2 is not decided here).</param>
/// <param name="InstallLocation">Installed package folder.</param>
public sealed record PackageIdentity(string Name, string Publisher, string FamilyName, string FullName, string InstallLocation);

/// <summary>A package reported by <see cref="IPackageSource"/>, before its executable is resolved.</summary>
public sealed record PackageRecord(
    string Name,
    string Publisher,
    string FamilyName,
    string FullName,
    string InstallLocation,
    bool IsFramework,
    bool IsResourcePackage)
{
    private const string MicrosoftCorporationPublisher = "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";
    private const string MicrosoftCorporationPublisherId = "8wekyb3d8bbwe";
    private const string MicrosoftWindowsPublisher = "CN=Microsoft Windows, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";
    private const string MicrosoftWindowsPublisherId = "cw5n1h2txyewy";

    /// <summary>
    /// True only for packages whose full publisher distinguished name is exactly a Microsoft publisher AND whose
    /// package family name carries that publisher's ID suffix (the part after the last underscore). Store apps use
    /// "CN=Microsoft Corporation, ..." with ID 8wekyb3d8bbwe; Windows shell packages use "CN=Microsoft Windows, ..."
    /// with ID cw5n1h2txyewy. Prefix or substring matches are not accepted, so a spoofed publisher fails.
    /// </summary>
    public bool IsMicrosoftPublished =>
        HasPublisherIdentity(MicrosoftCorporationPublisher, MicrosoftCorporationPublisherId)
        || HasPublisherIdentity(MicrosoftWindowsPublisher, MicrosoftWindowsPublisherId);

    private bool HasPublisherIdentity(string publisherDistinguishedName, string publisherId) =>
        string.Equals(Publisher, publisherDistinguishedName, StringComparison.OrdinalIgnoreCase)
        && FamilyName.EndsWith("_" + publisherId, StringComparison.OrdinalIgnoreCase);

    public PackageIdentity ToIdentity() => new(Name, Publisher, FamilyName, FullName, InstallLocation);
}

public enum InstalledApplicationSource
{
    StartMenuShortcut,
    PackagedApplication,
}

/// <summary>
/// An application offered by installed-application discovery. <see cref="ExecutablePath"/> is a normalized full path
/// that ends in <c>.exe</c> and refers to an existing file. Packaged entries carry <see cref="Package"/>.
/// </summary>
public sealed record InstalledApplication(
    string DisplayName,
    string ExecutablePath,
    InstalledApplicationSource Source,
    PackageIdentity? Package)
{
    public bool IsPackaged => Package is not null;
}

/// <summary>A Start menu shortcut as read from disk. <see cref="TargetPath"/> is null when the link cannot be read.</summary>
public sealed record StartMenuShortcut(string ShortcutPath, string DisplayName, string? TargetPath);

/// <summary>Shortcuts that could be read, plus one warning per folder or shortcut that could not be read.</summary>
public sealed record ShortcutReadResult(IReadOnlyList<StartMenuShortcut> Shortcuts, IReadOnlyList<string> Warnings);

/// <summary>Discovery output. <see cref="Warnings"/> names sources that could not be read; they do not abort discovery.</summary>
public sealed record DiscoveryResult(IReadOnlyList<InstalledApplication> Applications, IReadOnlyList<string> Warnings);
