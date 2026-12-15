using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;

namespace FocusManager.Core.Profiles.Sessions;

public enum SessionStartStatus
{
    /// <summary>A new session was stored.</summary>
    Started,

    /// <summary>The profile already has an active session; nothing was added or changed.</summary>
    AlreadyActive,

    ProfileNotFound,

    /// <summary>The profile is a synchronization tombstone.</summary>
    ProfileDeleted,

    /// <summary>This build starts only manual and automatic-start sessions; other kinds belong to their trigger tasks.</summary>
    UnsupportedTrigger
}

/// <summary><see cref="Session"/> is the new session, or the profile's existing one for <see cref="SessionStartStatus.AlreadyActive"/> when readable.</summary>
public sealed record SessionStartResult(string ProfileId, SessionStartStatus Status, ActiveLocalSession? Session)
{
    /// <summary>Whether the profile has an active session after the request.</summary>
    public bool IsActive => Status is SessionStartStatus.Started or SessionStartStatus.AlreadyActive;
}

public enum SessionEndStatus
{
    Ended,
    NotFound
}

/// <summary><see cref="Session"/> is the ended session when its row was readable.</summary>
public sealed record SessionEndResult(string SessionId, SessionEndStatus Status, ActiveLocalSession? Session);

/// <summary>The result of resolving and applying the startup selection.</summary>
public sealed record StartupStartResult(StartupSelectionResolution Resolution, IReadOnlyList<SessionStartResult> Starts);

/// <summary>
/// Rules of the active profiles for the evaluator. <see cref="UnavailableProfileIds"/> are active profiles
/// whose rules could not be read (missing, deleted or unreadable); they are not in <see cref="Profiles"/>
/// and the caller must decide how to report that.
/// </summary>
public sealed record ActiveProfileRules(IReadOnlyList<ProfileRules> Profiles, IReadOnlyList<string> UnavailableProfileIds);

/// <summary>
/// The shared set of active local sessions (PRF-005, SM-001, SM-002, SM-004): starts and ends independent
/// sessions, and feeds the active profile set to <see cref="ProfileCompositionEvaluator"/> and
/// <see cref="ActiveProfileEditGuard"/>.
/// </summary>
/// <remarks>
/// Provisional T130 behavior (see the PRF-005 question in the specification): a profile with an active session
/// is not started again; the request reports the existing session, so the profile contributes once. The
/// storage itself allows several sessions per profile for the later activation reasons (C6). Ending a session
/// removes only that session; the other profiles' restrictions stay. Platform recovery sweeps, timers and other
/// trigger kinds are not part of this service. This class performs no protection checks for ending a session
/// (PROT tasks) and no OS calls.
/// <para>
/// Operations that change sessions or write profiles (start, end, save, startup start) are serialized per
/// instance, so within one instance a start cannot interleave with a profile write and a profile cannot become
/// active between the guard's check and its write. The service calls no listeners while holding the lock.
/// Other instances or processes over the same files are not covered: the session add itself is atomic in the
/// store, but the profile store and the session store share no transaction.
/// </para>
/// </remarks>
public sealed class ActiveSessionService
{
    private readonly IProfileStore _profiles;
    private readonly IActiveSessionStore _sessions;
    private readonly IStartupSelectionStore _selection;
    private readonly TimeProvider _clock;
    private readonly Func<string> _sessionIdFactory;
    private readonly SemaphoreSlim _mutations = new(1, 1);

    public ActiveSessionService(
        IProfileStore profiles,
        IActiveSessionStore sessions,
        IStartupSelectionStore selection,
        TimeProvider? clock = null,
        Func<string>? sessionIdFactory = null)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _selection = selection ?? throw new ArgumentNullException(nameof(selection));
        _clock = clock ?? TimeProvider.System;
        _sessionIdFactory = sessionIdFactory ?? (() => Guid.NewGuid().ToString("N"));
    }

    /// <summary>
    /// Starts a session for each listed profile, in order, with <paramref name="trigger"/>
    /// (<see cref="SessionTriggerKind.Manual"/> or <see cref="SessionTriggerKind.AutoStart"/>). One result per
    /// distinct profile ID; a rejected profile does not stop the others. A manual request that leaves at least
    /// one profile active records those profiles as the last used (PRF-007).
    /// </summary>
    public async Task<IReadOnlyList<SessionStartResult>> StartAsync(
        IReadOnlyList<string> profileIds,
        SessionTriggerKind trigger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profileIds);

        await _mutations.WaitAsync(cancellationToken);
        try
        {
            return await StartCoreAsync(profileIds, trigger, cancellationToken);
        }
        finally
        {
            _mutations.Release();
        }
    }

    // Must be called while holding _mutations.
    private async Task<IReadOnlyList<SessionStartResult>> StartCoreAsync(
        IReadOnlyList<string> profileIds,
        SessionTriggerKind trigger,
        CancellationToken cancellationToken)
    {
        var results = new List<SessionStartResult>();
        foreach (var profileId in profileIds.Distinct(StringComparer.Ordinal))
        {
            results.Add(await StartOneAsync(profileId, trigger, cancellationToken));
        }

        if (trigger == SessionTriggerKind.Manual)
        {
            var used = results.Where(x => x.IsActive).Select(x => x.ProfileId).ToList();
            if (used.Count > 0)
            {
                await _selection.SetLastUsedAsync(used, cancellationToken);
            }
        }

        return results;
    }

    public async Task<SessionStartResult> StartAsync(
        string profileId,
        SessionTriggerKind trigger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profileId);
        return (await StartAsync([profileId], trigger, cancellationToken))[0];
    }

    /// <summary>
    /// Ends the session with the ID and no other (SM-004). Whether the user may end it is decided by the
    /// caller under the profile's protection level, not here. An unreadable row is removed the same way.
    /// </summary>
    public async Task<SessionEndResult> EndSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sessionId);

        await _mutations.WaitAsync(cancellationToken);
        try
        {
            var rows = await _sessions.LoadAllAsync(cancellationToken);
            var session = rows.FirstOrDefault(x => string.Equals(x.SessionId, sessionId, StringComparison.Ordinal))?.Session;
            var removed = await _sessions.RemoveAsync(sessionId, cancellationToken);
            return new SessionEndResult(sessionId, removed ? SessionEndStatus.Ended : SessionEndStatus.NotFound, removed ? session : null);
        }
        finally
        {
            _mutations.Release();
        }
    }

    /// <summary>The stored sessions, with unreadable rows listed separately (SM-002).</summary>
    public async Task<ActiveSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _sessions.LoadAllAsync(cancellationToken);
        return new ActiveSessionSnapshot(
            [.. rows.Where(x => x.Status == ActiveSessionRecordStatus.Valid && x.Session is not null).Select(x => x.Session!)],
            [.. rows.Where(x => x.Status != ActiveSessionRecordStatus.Valid).Select(x => x.SessionId)]);
    }

    public async Task<IReadOnlyList<ActiveLocalSession>> ListSessionsAsync(CancellationToken cancellationToken = default) =>
        (await GetSnapshotAsync(cancellationToken)).Sessions;

    public async Task<IReadOnlyList<string>> GetActiveProfileIdsAsync(CancellationToken cancellationToken = default) =>
        (await GetSnapshotAsync(cancellationToken)).ActiveProfileIds;

    /// <summary>
    /// Reads the rules of every active profile for <paramref name="platform"/>, for
    /// <see cref="ProfileCompositionEvaluator"/>. With no active session the list is empty and nothing is restricted.
    /// </summary>
    public async Task<ActiveProfileRules> GetActiveProfileRulesAsync(
        ProfilePlatform platform,
        CancellationToken cancellationToken = default)
    {
        var rules = new List<ProfileRules>();
        var unavailable = new List<string>();

        foreach (var profileId in await GetActiveProfileIdsAsync(cancellationToken))
        {
            var profile = await _profiles.GetProfileAsync(profileId, cancellationToken);
            if (profile is null || profile.Deleted)
            {
                unavailable.Add(profileId);
                continue;
            }

            try
            {
                rules.Add(ProfileRulesReader.Read(profile, platform));
            }
            catch (ProfileDocumentException)
            {
                unavailable.Add(profileId);
            }
        }

        return new ActiveProfileRules(rules, unavailable);
    }

    /// <summary>
    /// Writes a profile through <see cref="ActiveProfileEditGuard"/> with the current active profile set:
    /// a profile with any active session is rejected and unchanged (SM-005, B1).
    /// </summary>
    public async Task<ProfileWriteResult> SaveProfileAsync(StoredProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        await _mutations.WaitAsync(cancellationToken);
        try
        {
            var activeIds = await GetActiveProfileIdsAsync(cancellationToken);
            return await new ActiveProfileEditGuard(_profiles).SaveProfileAsync(profile, activeIds, cancellationToken);
        }
        finally
        {
            _mutations.Release();
        }
    }

    /// <summary>
    /// Resolves the stored startup selection and starts its profiles with
    /// <see cref="SessionTriggerKind.AutoStart"/>. Call it when the platform's "launching FocusManager" event
    /// happens (T032 Q3). Sessions that are already active, such as recovered ones, are neither ended nor
    /// replaced, and the last-used profiles are not changed.
    /// </summary>
    public async Task<StartupStartResult> StartFromStartupSelectionAsync(CancellationToken cancellationToken = default)
    {
        await _mutations.WaitAsync(cancellationToken);
        try
        {
            var record = await _selection.LoadSelectionAsync(cancellationToken);
            var profiles = await _profiles.ListProfilesAsync(cancellationToken);
            var resolution = StartupSelectionResolver.Resolve(record.Selection, profiles);
            var starts = resolution.ProfileIdsToStart.Count == 0
                ? []
                : await StartCoreAsync(resolution.ProfileIdsToStart, SessionTriggerKind.AutoStart, cancellationToken);
            return new StartupStartResult(resolution, starts);
        }
        finally
        {
            _mutations.Release();
        }
    }

    private async Task<SessionStartResult> StartOneAsync(
        string profileId,
        SessionTriggerKind trigger,
        CancellationToken cancellationToken)
    {
        if (trigger is not (SessionTriggerKind.Manual or SessionTriggerKind.AutoStart))
        {
            return new SessionStartResult(profileId, SessionStartStatus.UnsupportedTrigger, null);
        }

        var profile = StateIdRules.IsValid(profileId) ? await _profiles.GetProfileAsync(profileId, cancellationToken) : null;
        if (profile is null)
        {
            return new SessionStartResult(profileId, SessionStartStatus.ProfileNotFound, null);
        }

        if (profile.Deleted)
        {
            return new SessionStartResult(profileId, SessionStartStatus.ProfileDeleted, null);
        }

        var candidate = new ActiveLocalSession
        {
            SessionId = _sessionIdFactory(),
            ProfileId = profileId,
            TriggerKind = trigger,
            StartedAtUtc = _clock.GetUtcNow().ToUniversalTime()
        };

        var added = await _sessions.TryAddAsync(candidate, cancellationToken);
        return added.Status == StoredSessionAddStatus.Added
            ? new SessionStartResult(profileId, SessionStartStatus.Started, candidate)
            : new SessionStartResult(profileId, SessionStartStatus.AlreadyActive, added.Existing);
    }
}
