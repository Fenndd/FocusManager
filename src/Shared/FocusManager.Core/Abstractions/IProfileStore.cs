using FocusManager.Core.Models;

namespace FocusManager.Core.Abstractions;

/// <summary>
/// Versioned local storage of user profiles for the desktop agent (T029). A new store, and a store
/// opened on a database from the pre-profile test build, contain no profiles (N3): legacy test lists
/// and the legacy study mode flag are never read or imported.
/// </summary>
public interface IProfileStore
{
    /// <summary>
    /// Creates or upgrades the storage schema. Other methods do this on first use. Existing profiles
    /// are never reset.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>All stored profiles, tombstones included, by sort order and then profile ID.</summary>
    Task<IReadOnlyList<StoredProfile>> ListProfilesAsync(CancellationToken cancellationToken = default);

    Task<StoredProfile?> GetProfileAsync(string profileId, CancellationToken cancellationToken = default);

    /// <summary>Inserts the profile or replaces the stored profile with the same ID.</summary>
    Task SaveProfileAsync(StoredProfile profile, CancellationToken cancellationToken = default);
}
