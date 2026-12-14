using FocusManager.Core.Triggers.Timers;

namespace FocusManager.Core.Tests.Triggers.Timers;

/// <summary>
/// Shared backing data for <see cref="InMemorySessionTimerStore"/> instances; it outlives a simulated
/// process, like a database file.
/// </summary>
internal sealed class InMemoryTimerData : ITimerVectorHost
{
    public Dictionary<string, SessionTimerRecord> Rows { get; } = new(StringComparer.Ordinal);

    public ISessionTimerStore OpenStore() => new InMemorySessionTimerStore(this);

    public void CloseStore(ISessionTimerStore store)
    {
    }

    public void CorruptRow(string timerId) =>
        Rows[timerId] = new SessionTimerRecord(timerId, SessionTimerRecordStatus.Corrupt, null);

    public void MarkRowNewerVersion(string timerId) =>
        Rows[timerId] = new SessionTimerRecord(timerId, SessionTimerRecordStatus.UnsupportedVersion, null);

    public void DeleteRow(string timerId) => Rows.Remove(timerId);
}

internal sealed class InMemorySessionTimerStore(InMemoryTimerData data) : ISessionTimerStore
{
    public Task<IReadOnlyList<SessionTimerRecord>> LoadAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SessionTimerRecord>>(data.Rows.Values.OrderBy(x => x.TimerId, StringComparer.Ordinal).ToList());

    public Task<SessionTimerRecord?> LoadAsync(string timerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(data.Rows.GetValueOrDefault(timerId));

    public Task SaveAsync(SessionTimerState state, CancellationToken cancellationToken = default)
    {
        data.Rows[state.TimerId] = new SessionTimerRecord(state.TimerId, SessionTimerRecordStatus.Valid, state);
        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(string timerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(data.Rows.Remove(timerId));
}
