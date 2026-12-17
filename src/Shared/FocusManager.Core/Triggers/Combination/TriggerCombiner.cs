using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Combination;

/// <summary>
/// Combines the activation reasons of each profile into one session (TRG-006; C5, C6, C11, B1).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>A profile has at most one session. It starts when the first reason becomes active and ends when no
/// reason remains; it keeps its identity while reasons join and leave. The kind recorded on it is the kind of
/// the reason that started it; reasons that start it together are ranked by <see cref="TriggerKindOrder"/>.</item>
/// <item>Reports are applied as a batch, so the result does not depend on the order in which sources report
/// within a batch. A batch holds at most one report per source.</item>
/// <item>Unobserved network reasons may retain an existing non-normal session they previously supported;
/// they never start a session, change its kind or propose a new deadline (Q1).</item>
/// <item><see cref="EndByUserAsync"/> ends the session after the caller has passed the protection level's early-exit
/// check, and suppresses the current occurrence of every automatic reason until that source reports inactive or a
/// different occurrence.</item>
/// <item>Settings of a profile with a session cannot change (B1).</item>
/// <item>The session activator runs under the combiner's lock, one call at a time, and must not call back into the
/// combiner. If it throws, the combiner keeps the new reasons and the next report or
/// <see cref="ReconcileAsync"/> tries again.</item>
/// </list>
/// Profile composition (PRF-005) is not part of this type.
/// </remarks>
public sealed class TriggerCombiner
{
    private readonly ISessionActivator _activator;
    private readonly Func<string> _newSessionId;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, ProfileState> _profiles = new(StringComparer.Ordinal);

    public TriggerCombiner(ISessionActivator activator, Func<string>? newSessionId = null)
    {
        _activator = activator ?? throw new ArgumentNullException(nameof(activator));
        _newSessionId = newSessionId ?? (() => Guid.NewGuid().ToString("N"));
    }

    /// <summary>Sets the triggers of a profile. A profile that has a session is read-only (B1).</summary>
    public async Task<ConfigurationResult> ConfigureProfileAsync(
        ProfileTriggerConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrEmpty(configuration.ProfileId);
        if (!Enum.IsDefined(configuration.Protection))
        {
            throw new ArgumentOutOfRangeException(nameof(configuration), "Unknown protection level.");
        }

        if (configuration.Sources.Select(s => s.SourceId).Distinct(StringComparer.Ordinal).Count() != configuration.Sources.Count)
        {
            throw new ArgumentException("Source identifiers must be unique within a profile.", nameof(configuration));
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profiles.TryGetValue(configuration.ProfileId, out var profile))
            {
                _profiles[configuration.ProfileId] = new ProfileState(configuration);
                return ConfigurationResult.Applied;
            }

            if (SameConfiguration(profile.Configuration, configuration))
            {
                return ConfigurationResult.Unchanged;
            }

            if (profile.SessionId is not null)
            {
                return ConfigurationResult.RejectedActiveProfile;
            }

            profile.Replace(configuration);
            return ConfigurationResult.Applied;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Forgets a profile that has no session. A profile with a session is read-only (B1).</summary>
    public async Task<ConfigurationResult> RemoveProfileAsync(string profileId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(profileId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profiles.TryGetValue(profileId, out var profile))
            {
                return ConfigurationResult.Unchanged;
            }

            if (profile.SessionId is not null)
            {
                return ConfigurationResult.RejectedActiveProfile;
            }

            _profiles.Remove(profileId);
            return ConfigurationResult.Applied;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ReportBatchResult> ReportAsync(ActivationReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        return await ReportBatchAsync([report], cancellationToken);
    }

    /// <summary>
    /// Applies several reports together and then decides each touched profile once, so the order of
    /// <paramref name="reports"/> does not matter.
    /// </summary>
    /// <exception cref="ArgumentException">Two reports in the batch come from the same source.</exception>
    public async Task<ReportBatchResult> ReportBatchAsync(
        IReadOnlyList<ActivationReport> reports,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reports);
        if (reports.Select(r => (r.ProfileId, r.SourceId)).Distinct().Count() != reports.Count)
        {
            throw new ArgumentException("A batch must not hold two reports from one source.", nameof(reports));
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var ignored = 0;
            var touched = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var report in reports)
            {
                // Q1: limits never contribute to profile sessions, including legacy/incorrect Active reports.
                if (report.Effect == ActivationEffect.ProfileSession
                    && report.Kind is not (TriggerKind.TimeLimit or TriggerKind.LaunchLimit)
                    && _profiles.TryGetValue(report.ProfileId, out var profile) && profile.Apply(report))
                {
                    touched.Add(report.ProfileId);
                }
                else
                {
                    ignored++;
                }
            }

            var states = new List<ProfileActivationState>();
            foreach (var profileId in touched)
            {
                var profile = _profiles[profileId];
                await DecideAsync(profile, cancellationToken);
                states.Add(profile.Snapshot());
            }

            return new ReportBatchResult(states, ignored);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Ends the profile's session on the user's request (C5). Call it only after the applicable early-exit check
    /// or emergency exit succeeded; the combiner does not check protection.
    /// </summary>
    public async Task<EndByUserResult> EndByUserAsync(string profileId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(profileId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profiles.TryGetValue(profileId, out var profile))
            {
                return EndByUserResult.UnknownProfile;
            }

            if (profile.SessionId is not { } sessionId)
            {
                return EndByUserResult.NoActiveSession;
            }

            await _activator.EndAsync(new SessionEndRequest(profileId, sessionId, SessionEndReason.EndedByUser), cancellationToken);
            profile.EndByUser();
            return EndByUserResult.Ended;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Adopts a session that exists already, for example one recovered after a restart (SM-002). No start is
    /// requested. The session ends at the next <see cref="ReportBatchAsync"/> or <see cref="ReconcileAsync"/>
    /// that finds no active reason, which is how a missed end is recovered (C4).
    /// </summary>
    public async Task<bool> RestoreSessionAsync(
        string profileId,
        string sessionId,
        TriggerKind kind,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(profileId);
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profiles.TryGetValue(profileId, out var profile) || profile.SessionId is not null)
            {
                return false;
            }

            profile.SessionId = sessionId;
            profile.SessionKind = kind;
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Decides a profile again from the reports already received, for example to retry after a failure.</summary>
    public async Task<ProfileActivationState?> ReconcileAsync(string profileId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(profileId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profiles.TryGetValue(profileId, out var profile))
            {
                return null;
            }

            await DecideAsync(profile, cancellationToken);
            return profile.Snapshot();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProfileActivationState?> GetStateAsync(string profileId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(profileId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return _profiles.TryGetValue(profileId, out var profile) ? profile.Snapshot() : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task DecideAsync(ProfileState profile, CancellationToken cancellationToken)
    {
        var reasons = profile.ContributingReasons();

        if (profile.SessionId is null && reasons.Count > 0)
        {
            var request = new SessionStartRequest(
                profile.Configuration.ProfileId,
                _newSessionId(),
                reasons[0].Kind,
                reasons,
                ProfileState.LongestRemaining(reasons));
            await _activator.StartAsync(request, cancellationToken);
            profile.SessionId = request.SessionId;
            profile.SessionKind = request.TriggerKind;
            profile.MarkDefinitiveNetworkContributors();
        }
        else if (profile.SessionId is { } sessionId && reasons.Count == 0)
        {
            await _activator.EndAsync(
                new SessionEndRequest(profile.Configuration.ProfileId, sessionId, SessionEndReason.AllReasonsCleared),
                cancellationToken);
            profile.CloseSession();
        }
        else if (profile.SessionId is not null)
        {
            profile.MarkDefinitiveNetworkContributors();
        }
    }

    private static bool SameConfiguration(ProfileTriggerConfiguration a, ProfileTriggerConfiguration b)
    {
        return string.Equals(a.Revision, b.Revision, StringComparison.Ordinal)
            && a.Protection == b.Protection
            && a.Sources.Count == b.Sources.Count
            && a.Sources.OrderBy(s => s.SourceId, StringComparer.Ordinal)
                .SequenceEqual(b.Sources.OrderBy(s => s.SourceId, StringComparer.Ordinal));
    }

    private sealed class SourceState
    {
        public SourceState(SourceDescriptor descriptor)
        {
            Descriptor = descriptor;
        }

        public SourceDescriptor Descriptor { get; }

        public ActivationState State { get; set; } = ActivationState.Inactive;

        /// <summary>A definitive match is still known for this occurrence, including during grace.</summary>
        public bool LastDefinitiveActive { get; set; }

        public bool OwnsNetworkReasonInCurrentSession { get; set; }

        public bool IsGraceHold { get; set; }

        public string? Occurrence { get; set; }

        public TimeSpan? Remaining { get; set; }

        public bool Suppressed { get; set; }

        public string? SuppressedOccurrence { get; set; }
    }

    private sealed class ProfileState
    {
        private readonly Dictionary<string, SourceState> _sources = new(StringComparer.Ordinal);

        public ProfileState(ProfileTriggerConfiguration configuration)
        {
            Configuration = configuration;
            foreach (var descriptor in configuration.Sources)
            {
                _sources[descriptor.SourceId] = new SourceState(descriptor);
            }
        }

        public ProfileTriggerConfiguration Configuration { get; private set; }

        public string? SessionId { get; set; }

        public TriggerKind? SessionKind { get; set; }

        /// <summary>Applies the new settings: sources that remain keep their state, others are dropped or added.</summary>
        public void Replace(ProfileTriggerConfiguration configuration)
        {
            Configuration = configuration;
            var kept = new Dictionary<string, SourceState>(StringComparer.Ordinal);
            foreach (var descriptor in configuration.Sources)
            {
                kept[descriptor.SourceId] = _sources.TryGetValue(descriptor.SourceId, out var old) && old.Descriptor == descriptor
                    ? old
                    : new SourceState(descriptor);
            }

            _sources.Clear();
            foreach (var pair in kept)
            {
                _sources[pair.Key] = pair.Value;
            }
        }

        /// <returns><see langword="false"/> when the report names an unknown source or the wrong kind.</returns>
        public bool Apply(ActivationReport report)
        {
            if (!_sources.TryGetValue(report.SourceId, out var source) || source.Descriptor.Kind != report.Kind)
            {
                return false;
            }

            if (report.State == ActivationState.Active && report.Reason == ActivationReasonCode.NetworkGraceHold
                && report.Kind == TriggerKind.NetworkOrLocation)
            {
                // Grace is a bounded hold for a known occurrence, not evidence of a match.
                if (!source.LastDefinitiveActive || !string.Equals(source.Occurrence, report.OccurrenceId, StringComparison.Ordinal))
                {
                    return false;
                }

                source.State = ActivationState.Active;
                // Only a new definitive match can reset a grace interval. A lower
                // protected reading or missing duration must not widen one in progress.
                if (source.IsGraceHold)
                {
                    TightenGrace(source, report);
                }
                else
                {
                    source.IsGraceHold = true;
                    source.Remaining = report.ProtectedRemaining;
                }
                return true;
            }

            switch (report.State)
            {
                case ActivationState.Inactive:
                case ActivationState.Unavailable when report.Kind == TriggerKind.NetworkOrLocation
                    && report.Reason == ActivationReasonCode.NetworkGraceExpired:
                    // The current network is unreadable, but a prior confirmed loss's
                    // finite hold has expired. Clear its ownership without claiming new evidence.
                    source.Remaining = null;
                    source.IsGraceHold = false;
                    source.OwnsNetworkReasonInCurrentSession = false;
                    source.State = report.State;
                    source.LastDefinitiveActive = false;
                    source.Occurrence = null;
                    source.Suppressed = false;
                    source.SuppressedOccurrence = null;
                    break;

                case ActivationState.Active:
                    if (source.Suppressed && !string.Equals(report.OccurrenceId, source.SuppressedOccurrence, StringComparison.Ordinal))
                    {
                        source.Suppressed = false;
                        source.SuppressedOccurrence = null;
                    }

                    source.Remaining = report.ProtectedRemaining;
                    source.IsGraceHold = false;
                    source.State = ActivationState.Active;
                    source.LastDefinitiveActive = true;
                    source.Occurrence = report.OccurrenceId;
                    break;

                default:
                    source.State = ActivationState.Unavailable;
                    if (source.Descriptor.Kind == TriggerKind.NetworkOrLocation)
                    {
                        // A missing identifier is not new evidence (e.g. location sources).
                        // A different explicit identifier cannot retain the previously owned occurrence.
                        if (source.Occurrence is { } known && report.OccurrenceId is { } seen
                            && !string.Equals(known, seen, StringComparison.Ordinal))
                        {
                            source.OwnsNetworkReasonInCurrentSession = false;
                            source.LastDefinitiveActive = false;
                            source.IsGraceHold = false;
                            source.Remaining = null;
                        }
                        else if (source.IsGraceHold && string.Equals(source.Occurrence, report.OccurrenceId, StringComparison.Ordinal))
                        {
                            TightenGrace(source, report);
                        }
                    }
                    break;
            }

            return true;
        }

        private static void TightenGrace(SourceState source, ActivationReport report)
        {
            if (source.Remaining is { } current && report.ProtectedRemaining is { } reported
                && reported > TimeSpan.Zero && reported < current)
            {
                source.Remaining = reported;
            }
        }

        public void EndByUser()
        {
            foreach (var source in _sources.Values)
            {
                if (source.Descriptor.Kind == TriggerKind.Manual)
                {
                    // The manual session is over; a new manual start reports active again.
                    source.State = ActivationState.Inactive;
                    source.LastDefinitiveActive = false;
                    source.Occurrence = null;
                    source.Suppressed = false;
                    source.SuppressedOccurrence = null;
                }
                else if (source.State == ActivationState.Active
                    || (source.State == ActivationState.Unavailable && source.LastDefinitiveActive))
                {
                    source.Suppressed = true;
                    source.SuppressedOccurrence = source.Occurrence;
                }
            }

            CloseSession();
        }

        public void CloseSession()
        {
            SessionId = null;
            SessionKind = null;
            foreach (var source in _sources.Values)
            {
                source.OwnsNetworkReasonInCurrentSession = false;
            }
        }

        public void MarkDefinitiveNetworkContributors()
        {
            foreach (var source in _sources.Values)
            {
                if (source.Descriptor.Kind == TriggerKind.NetworkOrLocation && source.State == ActivationState.Active
                    && !source.Suppressed && !source.IsGraceHold)
                {
                    source.OwnsNetworkReasonInCurrentSession = true;
                }
            }
        }

        /// <summary>The reasons that start or keep the session, ordered by kind priority and source id.</summary>
        public List<SessionReason> ContributingReasons()
        {
            return _sources.Values
                .Where(Contributes)
                .OrderBy(s => TriggerKindOrder.Priority(s.Descriptor.Kind))
                .ThenBy(s => s.Descriptor.SourceId, StringComparer.Ordinal)
                .Select(s => new SessionReason(s.Descriptor.SourceId, s.Descriptor.Kind, s.Occurrence, s.Remaining))
                .ToList();
        }

        private bool Contributes(SourceState source)
        {
            if (source.Suppressed)
            {
                return false;
            }

            return source.State switch
            {
                ActivationState.Active => !source.IsGraceHold || SessionId is not null && source.OwnsNetworkReasonInCurrentSession,

                ActivationState.Unavailable => source.Descriptor.Kind == TriggerKind.NetworkOrLocation
                    && Configuration.Protection is ProtectionLevel.Friction or ProtectionLevel.Password or ProtectionLevel.Strict
                    && SessionId is not null && source.OwnsNetworkReasonInCurrentSession,

                _ => false
            };
        }

        public static TimeSpan? LongestRemaining(IReadOnlyList<SessionReason> reasons)
        {
            if (reasons.Count == 0 || reasons.Any(r => r.ProtectedRemaining is null))
            {
                return null;
            }

            return reasons.Max(r => r.ProtectedRemaining);
        }

        public ProfileActivationState Snapshot()
        {
            var reasons = ContributingReasons();
            return new ProfileActivationState(
                Configuration.ProfileId,
                SessionId,
                SessionKind,
                reasons,
                OrderedIds(_sources.Values.Where(s => s.Suppressed)),
                OrderedIds(_sources.Values.Where(s => s.State == ActivationState.Unavailable)),
                LongestRemaining(reasons));
        }

        private static List<string> OrderedIds(IEnumerable<SourceState> sources) =>
            sources
                .OrderBy(s => TriggerKindOrder.Priority(s.Descriptor.Kind))
                .ThenBy(s => s.Descriptor.SourceId, StringComparer.Ordinal)
                .Select(s => s.Descriptor.SourceId)
                .ToList();
    }
}
