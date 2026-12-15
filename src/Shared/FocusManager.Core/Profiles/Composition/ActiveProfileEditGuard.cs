using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;

namespace FocusManager.Core.Profiles.Composition;

public enum ProfileWriteStatus
{
    /// <summary>The profile was written to the store.</summary>
    Saved,

    /// <summary>The profile is active: nothing was written (SM-005, B1).</summary>
    RejectedActiveProfile
}

public sealed record ProfileWriteResult(ProfileWriteStatus Status, string ProfileId)
{
    public bool IsSaved => Status == ProfileWriteStatus.Saved;
}

/// <summary>
/// The enforcement-boundary guard over <see cref="IProfileStore"/> writes (SM-005, owner decision B1):
/// every active profile is read-only at every protection level. Saving, replacing (including a remote
/// replacement) and tombstoning a profile whose ID is in the active set is rejected and leaves the
/// stored document and revision unchanged. Profiles outside the active set are written normally.
/// </summary>
/// <remarks>
/// The protection level plays no part: the rule is the same for <c>normal</c>, <c>friction</c>,
/// <c>password</c> and <c>strict</c>. Session actions (start, end, extend, early exit) are not profile
/// writes and do not pass through this guard. The caller supplies the active set it holds at the time
/// of the write; profile IDs are compared exactly (ordinal).
/// </remarks>
public sealed class ActiveProfileEditGuard
{
    private readonly IProfileStore _store;

    public ActiveProfileEditGuard(IProfileStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>
    /// Writes <paramref name="profile"/> (a save, a replacement, or a tombstone when
    /// <see cref="StoredProfile.Deleted"/> is set) unless its ID is in <paramref name="activeProfileIds"/>.
    /// </summary>
    public async Task<ProfileWriteResult> SaveProfileAsync(
        StoredProfile profile,
        IReadOnlyCollection<string> activeProfileIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(activeProfileIds);

        if (IsActive(profile.ProfileId, activeProfileIds))
        {
            return new ProfileWriteResult(ProfileWriteStatus.RejectedActiveProfile, profile.ProfileId);
        }

        await _store.SaveProfileAsync(profile, cancellationToken);
        return new ProfileWriteResult(ProfileWriteStatus.Saved, profile.ProfileId);
    }

    /// <summary>Whether a write to <paramref name="profileId"/> would be rejected.</summary>
    public static bool IsActive(string profileId, IReadOnlyCollection<string> activeProfileIds)
    {
        ArgumentNullException.ThrowIfNull(profileId);
        ArgumentNullException.ThrowIfNull(activeProfileIds);
        return activeProfileIds.Any(x => string.Equals(x, profileId, StringComparison.Ordinal));
    }
}
