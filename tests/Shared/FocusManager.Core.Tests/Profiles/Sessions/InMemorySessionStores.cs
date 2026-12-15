using FocusManager.Core.Profiles.Sessions;

namespace FocusManager.Core.Tests.Profiles.Sessions;

/// <summary>In-memory device-local stores for the session service tests; a "restart" keeps the instance.</summary>
internal sealed class InMemorySessionStore : IActiveSessionStore
{
    public List<ActiveLocalSession> Rows { get; } = [];

    public List<string> Unreadable { get; } = [];

    public Task<IReadOnlyList<ActiveSessionRecord>> LoadAllAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ActiveSessionRecord> result =
        [
            .. Rows.OrderBy(x => x.StartedAtUtc).ThenBy(x => x.SessionId, StringComparer.Ordinal)
                .Select(x => new ActiveSessionRecord(x.SessionId, ActiveSessionRecordStatus.Valid, x)),
            .. Unreadable.Select(x => new ActiveSessionRecord(x, ActiveSessionRecordStatus.Corrupt, null))
        ];
        return Task.FromResult(result);
    }

    public Task<StoredSessionAddResult> TryAddAsync(ActiveLocalSession session, CancellationToken cancellationToken = default)
    {
        var existing = Rows.FirstOrDefault(x => x.ProfileId == session.ProfileId);
        if (existing is not null)
        {
            return Task.FromResult(new StoredSessionAddResult(StoredSessionAddStatus.ProfileAlreadyActive, existing));
        }

        Rows.Add(session);
        return Task.FromResult(new StoredSessionAddResult(StoredSessionAddStatus.Added, null));
    }

    public Task<bool> RemoveAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        var removed = Rows.RemoveAll(x => x.SessionId == sessionId) + Unreadable.RemoveAll(x => x == sessionId);
        return Task.FromResult(removed > 0);
    }
}

internal sealed class InMemorySelectionStore : IStartupSelectionStore
{
    public StartupProfileSelection Selection { get; set; } = StartupProfileSelection.Default;

    public Task<StartupSelectionRecord> LoadSelectionAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new StartupSelectionRecord(StartupSelectionStatus.Valid, Selection));

    public Task SaveAsync(StartupProfileSelection selection, CancellationToken cancellationToken = default)
    {
        Selection = selection;
        return Task.CompletedTask;
    }

    public Task SetLastUsedAsync(IReadOnlyList<string> profileIds, CancellationToken cancellationToken = default)
    {
        Selection = Selection with { LastUsedProfileIds = [.. profileIds] };
        return Task.CompletedTask;
    }
}

internal sealed class FixedClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
