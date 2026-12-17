using FocusManager.Core.Models;

namespace FocusManager.Core.Profiles.Sessions;

/// <summary>Why <see cref="StartupSelectionResolution"/> lists the profiles it does.</summary>
public enum StartupResolutionReason
{
    /// <summary>The automatic-blocking setting is off (the default): nothing is started.</summary>
    Disabled,

    /// <summary>The selection names profiles to start, possibly none.</summary>
    Selected
}

/// <summary>
/// Candidates from the startup selection. <see cref="ProfileIdsToStart"/> can request new sessions in
/// explicit mode; in last-used mode it lists candidate existing manual sessions to observe only.
/// <see cref="SkippedProfileIds"/> are selected IDs whose profile is missing or deleted.
/// </summary>
public sealed record StartupSelectionResolution(
    StartupResolutionReason Reason,
    IReadOnlyList<string> ProfileIdsToStart,
    IReadOnlyList<string> SkippedProfileIds);

/// <summary>
/// Resolves the PRF-007 startup selection to profile IDs. It is a pure decision: it never starts, ends or
/// replaces a session, so recovery of already-active sessions (SM-002) is unaffected.
/// </summary>
public static class StartupSelectionResolver
{
    /// <summary>Projects distinct manually started profiles from readable active sessions in store order.</summary>
    public static IReadOnlyList<string> LastUsedFromActiveSessions(IEnumerable<ActiveSessionRecord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return [.. rows
            .Where(x => x.Status == ActiveSessionRecordStatus.Valid && x.Session?.TriggerKind == SessionTriggerKind.Manual)
            .Select(x => x.Session!.ProfileId)
            .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// With the setting off the result is empty. Otherwise it is the explicit list (explicit mode) or the
    /// last-used list (last-used mode), in stored order, without profiles that are missing or deleted.
    /// </summary>
    public static StartupSelectionResolution Resolve(StartupProfileSelection selection, IEnumerable<StoredProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(profiles);

        if (!selection.AutoStartBlockingOnLaunch)
        {
            return new StartupSelectionResolution(StartupResolutionReason.Disabled, [], []);
        }

        var usable = profiles
            .Where(x => !x.Deleted)
            .Select(x => x.ProfileId)
            .ToHashSet(StringComparer.Ordinal);

        var wanted = selection.SelectionMode == StartupSelectionMode.Explicit
            ? selection.ExplicitProfileIds
            : selection.LastUsedProfileIds;

        var start = new List<string>();
        var skipped = new List<string>();
        foreach (var id in wanted.Distinct(StringComparer.Ordinal))
        {
            (usable.Contains(id) ? start : skipped).Add(id);
        }

        return new StartupSelectionResolution(StartupResolutionReason.Selected, start, skipped);
    }
}
