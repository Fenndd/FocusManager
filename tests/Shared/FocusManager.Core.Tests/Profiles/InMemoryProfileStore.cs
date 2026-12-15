using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>An <see cref="IProfileStore"/> held in memory that counts the writes it receives.</summary>
internal sealed class InMemoryProfileStore : IProfileStore
{
    private readonly Dictionary<string, StoredProfile> _profiles = new(StringComparer.Ordinal);

    public int SaveCount { get; private set; }

    public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<IReadOnlyList<StoredProfile>> ListProfilesAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<StoredProfile> result = [.. _profiles.Values.OrderBy(x => x.SortOrder).ThenBy(x => x.ProfileId, StringComparer.Ordinal)];
        return Task.FromResult(result);
    }

    public Task<StoredProfile?> GetProfileAsync(string profileId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_profiles.GetValueOrDefault(profileId));
    }

    public Task SaveProfileAsync(StoredProfile profile, CancellationToken cancellationToken = default)
    {
        _profiles[profile.ProfileId] = profile;
        SaveCount++;
        return Task.CompletedTask;
    }

    public StoredProfile Get(string profileId) => _profiles[profileId];
}
