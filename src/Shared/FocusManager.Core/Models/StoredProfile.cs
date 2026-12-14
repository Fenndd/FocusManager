namespace FocusManager.Core.Models;

/// <summary>Restriction mode of a profile (PRF-001, PRF-002).</summary>
public enum ProfileMode
{
    Allowlist,
    Blocklist
}

/// <summary>
/// A locally stored profile: the complete <c>ProfileDocument</c> JSON from
/// <c>contracts/profile-data-model.schema.json</c> (T021), plus the fields that storage indexes.
/// </summary>
/// <remarks>
/// <see cref="DocumentJson"/> is the source of truth and is kept verbatim, so lists, triggers,
/// protection options and additive fields round-trip unchanged. The other properties are derived from
/// it; create instances with <see cref="Profiles.ProfileDocumentMapper.FromJson"/>, which keeps them
/// consistent.
/// </remarks>
public sealed record StoredProfile
{
    public required string ProfileId { get; init; }

    public required int SchemaVersion { get; init; }

    public required string Name { get; init; }

    public required ProfileMode Mode { get; init; }

    public required int SortOrder { get; init; }

    public required long Revision { get; init; }

    /// <summary>Whether the document is a synchronization tombstone (<c>sync.deleted</c>).</summary>
    public required bool Deleted { get; init; }

    public required string DocumentJson { get; init; }
}
