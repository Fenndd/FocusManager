using FocusManager.Core.Models;

namespace FocusManager.Core.Profiles.Composition;

/// <summary>A desktop folder entry of a profile (FLD-002, FLD-003).</summary>
public sealed record ProfileFolderRule(string FolderPath, bool IncludeSubfolders);

/// <summary>
/// The restriction inputs of one profile for one platform: its mode (PRF-002) and the application,
/// website and folder entries (PRF-004: an empty list imposes no restriction).
/// </summary>
/// <remarks>
/// <see cref="Applications"/> holds executable paths on Windows and Linux and package names on Android.
/// <see cref="Folders"/> is always empty on Android (folders are desktop-only, PRF-003).
/// Create instances with <see cref="ProfileRulesReader.Read"/>; a tombstoned profile has empty lists.
/// </remarks>
public sealed record ProfileRules
{
    public required string ProfileId { get; init; }

    public required ProfileMode Mode { get; init; }

    public IReadOnlyList<string> Applications { get; init; } = [];

    /// <summary>Website host patterns (SITE-002); shared across platforms.</summary>
    public IReadOnlyList<string> Websites { get; init; } = [];

    public IReadOnlyList<ProfileFolderRule> Folders { get; init; } = [];
}
