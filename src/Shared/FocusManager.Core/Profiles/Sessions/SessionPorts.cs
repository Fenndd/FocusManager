namespace FocusManager.Core.Profiles.Sessions;

public enum StoredSessionAddStatus
{
    /// <summary>The session was stored.</summary>
    Added,

    /// <summary>The profile already has a stored session; nothing was written.</summary>
    ProfileAlreadyActive
}

/// <summary>
/// Result of <see cref="IActiveSessionStore.TryAddAsync"/>. <see cref="Existing"/> is the profile's earlier
/// session when it is readable.
/// </summary>
public sealed record StoredSessionAddResult(StoredSessionAddStatus Status, ActiveLocalSession? Existing);

/// <summary>Device-local storage of active sessions (SM-002, PRF-005). Nothing here is synchronized.</summary>
public interface IActiveSessionStore
{
    /// <summary>All stored rows, ordered by start time and then session ID, including unreadable ones.</summary>
    Task<IReadOnlyList<ActiveSessionRecord>> LoadAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores <paramref name="session"/> unless its profile already has a stored row, deciding atomically
    /// so two callers cannot both add a session for the same profile.
    /// </summary>
    Task<StoredSessionAddResult> TryAddAsync(ActiveLocalSession session, CancellationToken cancellationToken = default);

    /// <summary>Removes the row with the ID, readable or not; returns whether one existed.</summary>
    Task<bool> RemoveAsync(string sessionId, CancellationToken cancellationToken = default);
}

/// <summary>
/// The state of one ordinary Default Exceptions entry that the user changed (APP-007): <see cref="Enabled"/>
/// false means the user removed it, true means the user turned it on again.
/// </summary>
public sealed record DefaultExceptionOverride(string EntryKey, bool Enabled);

/// <summary>
/// Stored overrides. <see cref="UnreadableEntryKeys"/> lists rows that could not be read; they are left
/// unchanged and count as no override.
/// </summary>
public sealed record DefaultExceptionOverrideState(
    IReadOnlyList<DefaultExceptionOverride> Overrides,
    IReadOnlyList<string> UnreadableEntryKeys)
{
    public static DefaultExceptionOverrideState Empty { get; } = new([], []);

    /// <summary>Whether the entry is enabled: an entry without a readable override is enabled (APP-007).</summary>
    public bool IsEnabled(string entryKey)
    {
        ArgumentNullException.ThrowIfNull(entryKey);
        if (DefaultExceptionEntryKeys.IsFixed(entryKey))
        {
            return true;
        }

        var match = Overrides.FirstOrDefault(x => string.Equals(x.EntryKey, entryKey, StringComparison.Ordinal));
        return match?.Enabled ?? true;
    }

    /// <summary>
    /// The keys from <paramref name="resolvedEntryKeys"/> that are enabled, in the same order; the platform
    /// then maps them to the identities it passes to the composition evaluator.
    /// </summary>
    public IReadOnlyList<string> EnabledKeys(IEnumerable<string> resolvedEntryKeys)
    {
        ArgumentNullException.ThrowIfNull(resolvedEntryKeys);
        return [.. resolvedEntryKeys.Where(IsEnabled)];
    }
}

/// <summary>
/// Device-local storage of ordinary Default Exceptions overrides, keyed by the stable entry key that a
/// platform resolver supplies (T131). Not part of a synchronized document.
/// </summary>
public interface IDefaultExceptionOverrideStore
{
    Task<DefaultExceptionOverrideState> LoadOverridesAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores an ordinary entry as removed (<paramref name="enabled"/> false) or turned on again.</summary>
    /// <exception cref="ArgumentException">The entry key is invalid or identifies a fixed default.</exception>
    Task SetEnabledAsync(string entryKey, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Forgets the override so the entry has its default (enabled) state; returns whether one existed.</summary>
    Task<bool> ClearAsync(string entryKey, CancellationToken cancellationToken = default);
}

public static class DefaultExceptionEntryKeys
{
    public const int MaxLength = 128;

    /// <summary>The canonical Windows File Explorer key (Q4). It is never a mutable override.</summary>
    public const string WindowsFileExplorer = "file-explorer";

    public static bool IsFixed(string entryKey) =>
        string.Equals(entryKey, WindowsFileExplorer, StringComparison.Ordinal);

    /// <summary>A key is 1 to 128 characters without control characters or surrounding whitespace.</summary>
    public static bool IsValid(string? key) =>
        !string.IsNullOrEmpty(key)
        && key.Length <= MaxLength
        && !char.IsWhiteSpace(key[0])
        && !char.IsWhiteSpace(key[^1])
        && !key.Any(char.IsControl);
}

public enum StartupSelectionMode
{
    /// <summary>The profiles with a current manual session (the default, PRF-007, Q4).</summary>
    LastUsed,

    /// <summary>The profiles the user configured.</summary>
    Explicit
}

/// <summary>
/// The PRF-007 startup profile selection (<c>StartupProfileSelection</c>). The default is off, last-used
/// mode and empty lists.
/// </summary>
public sealed record StartupProfileSelection
{
    public static StartupProfileSelection Default { get; } = new();

    public bool AutoStartBlockingOnLaunch { get; init; }

    public StartupSelectionMode SelectionMode { get; init; } = StartupSelectionMode.LastUsed;

    public IReadOnlyList<string> ExplicitProfileIds { get; init; } = [];

    public IReadOnlyList<string> LastUsedProfileIds { get; init; } = [];

    /// <summary>Whether both ID lists hold unique, schema-valid profile IDs.</summary>
    public bool IsValid() => ValidList(ExplicitProfileIds) && ValidList(LastUsedProfileIds)
        && Enum.IsDefined(SelectionMode);

    private static bool ValidList(IReadOnlyList<string> ids) =>
        ids is not null && ids.All(StateIdRules.IsValid) && ids.Distinct(StringComparer.Ordinal).Count() == ids.Count;

    public bool Equals(StartupProfileSelection? other) =>
        other is not null
        && AutoStartBlockingOnLaunch == other.AutoStartBlockingOnLaunch
        && SelectionMode == other.SelectionMode
        && ExplicitProfileIds.SequenceEqual(other.ExplicitProfileIds, StringComparer.Ordinal)
        && LastUsedProfileIds.SequenceEqual(other.LastUsedProfileIds, StringComparer.Ordinal);

    public override int GetHashCode() => HashCode.Combine(AutoStartBlockingOnLaunch, SelectionMode, ExplicitProfileIds.Count, LastUsedProfileIds.Count);
}

public enum StartupSelectionStatus
{
    /// <summary>Nothing is stored; the selection is the default.</summary>
    Default,

    Valid,

    /// <summary>The stored row was written by a newer build; the default is used and the row is left unchanged.</summary>
    UnsupportedVersion,

    /// <summary>The stored row is unreadable; the default is used and the row is left unchanged until <see cref="IStartupSelectionStore.SaveAsync"/> replaces it.</summary>
    Corrupt
}

public sealed record StartupSelectionRecord(StartupSelectionStatus Status, StartupProfileSelection Selection);

/// <summary>Device-local storage of the startup profile selection (PRF-007).</summary>
public interface IStartupSelectionStore
{
    Task<StartupSelectionRecord> LoadSelectionAsync(CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentException">The selection is not valid.</exception>
    Task SaveAsync(StartupProfileSelection selection, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces only the last-used profile IDs, keeping the other fields; a missing row is written with the
    /// default settings. A row that cannot be read (corrupt, or written by a newer build) is left unchanged;
    /// only <see cref="SaveAsync"/> replaces it.
    /// </summary>
    Task SetLastUsedAsync(IReadOnlyList<string> profileIds, CancellationToken cancellationToken = default);
}

/// <summary>
/// A single device-local store that refreshes last-used within the same transaction as a manual session
/// insertion or removal (including removal of an unreadable session). For a readable selection, the
/// effective last-used list is the current readable manual-session projection, including the empty set.
/// Pass the same instance for both ports when constructing <see cref="ActiveSessionService"/>.
/// </summary>
public interface ISessionStoreWithStartupSelection : IActiveSessionStore, IStartupSelectionStore
{
}
