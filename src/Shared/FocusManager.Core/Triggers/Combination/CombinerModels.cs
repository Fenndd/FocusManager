using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Combination;

/// <summary>One activation source of a profile.</summary>
public sealed record SourceDescriptor(string SourceId, TriggerKind Kind);

/// <summary>
/// The triggers of one profile as the combiner sees them (TRG-006).
/// </summary>
/// <param name="ProfileId">The profile.</param>
/// <param name="Revision">
/// Identifies the stored trigger settings (for example the profile revision or a hash). A different revision
/// is an edit, even when the sources are the same.
/// </param>
/// <param name="Sources">One entry per enabled trigger.</param>
/// <param name="Protection">
/// Current profile protection. At friction, password and strict, an unavailable network reason can only
/// retain the already-running session it contributed to. It never sets a new deadline (C11/Q1).
/// </param>
public sealed record ProfileTriggerConfiguration(
    string ProfileId,
    string Revision,
    IReadOnlyList<SourceDescriptor> Sources,
    ProtectionLevel Protection);

public enum ConfigurationResult
{
    /// <summary>The new settings are in effect.</summary>
    Applied,

    /// <summary>The settings are identical to the current ones.</summary>
    Unchanged,

    /// <summary>The profile has a session: it is read-only and nothing changed (B1, TRG-Q11).</summary>
    RejectedActiveProfile
}

public enum EndByUserResult
{
    Ended,
    NoActiveSession,
    UnknownProfile
}

/// <summary>What the combiner knows about one profile.</summary>
/// <param name="ProfileId">The profile.</param>
/// <param name="SessionId">The open session, or <see langword="null"/>.</param>
/// <param name="SessionKind">The kind recorded when the session started.</param>
/// <param name="Reasons">The reasons that currently keep the session (or would start it), in a fixed order.</param>
/// <param name="SuppressedSources">Sources whose current occurrence was ended by the user (C5).</param>
/// <param name="UnavailableSources">Sources that cannot be observed right now.</param>
/// <param name="ProtectedRemaining">The longest protected remaining duration of the reasons, or <see langword="null"/> when a reason has no end it controls.</param>
public sealed record ProfileActivationState(
    string ProfileId,
    string? SessionId,
    TriggerKind? SessionKind,
    IReadOnlyList<SessionReason> Reasons,
    IReadOnlyList<string> SuppressedSources,
    IReadOnlyList<string> UnavailableSources,
    TimeSpan? ProtectedRemaining)
{
    public bool HasSession => SessionId is not null;
}

/// <summary>The result of applying a batch of reports.</summary>
/// <param name="Profiles">The state of every profile the batch touched, ordered by profile identifier.</param>
/// <param name="Ignored">Reports for an unknown profile or source, or with a mismatching kind.</param>
public sealed record ReportBatchResult(IReadOnlyList<ProfileActivationState> Profiles, int Ignored);
