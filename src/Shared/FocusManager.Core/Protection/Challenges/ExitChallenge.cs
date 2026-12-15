using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Time;

namespace FocusManager.Core.Protection.Challenges;

public enum ExitChallengeKind
{
    /// <summary>The profile's friction task (PROT-002).</summary>
    Friction,

    /// <summary>The deliberate offline recovery of the password level (PROT-003, B4.1).</summary>
    Recovery
}

/// <summary>How the phrase reached the input field (B2 disallows paste).</summary>
public enum PhraseInputMethod
{
    Typed,
    Pasted
}

public enum PhraseResult
{
    Accepted,

    /// <summary>The phrase is entered after the wait (B2); the wait is not complete yet.</summary>
    WaitNotComplete,

    PasteNotAllowed,

    /// <summary>Wrong phrase. There is no penalty: it may be retried at once (B4).</summary>
    Mismatch,

    /// <summary>This challenge has no phrase.</summary>
    NoPhraseRequired,

    Cancelled
}

/// <summary>The state of an <see cref="ExitChallenge"/>; it contains no phrase.</summary>
public sealed record ExitChallengeStatus(
    VisibleWaitProgress Wait,
    bool PhraseRequired,
    bool PhraseAccepted,
    bool IsCancelled)
{
    public bool WaitComplete => Wait.IsComplete;

    /// <summary>Every configured task is done and the challenge was not cancelled.</summary>
    public bool IsComplete => !IsCancelled && WaitComplete && (!PhraseRequired || PhraseAccepted);
}

/// <summary>
/// A friction or recovery exit challenge: a wait that advances only while the waiting screen is visible, and/or a
/// phrase typed after the wait (PROT-002, PROT-003, B2, B3, B4.1). Completion needs every configured task. It
/// consumes the T088 protected-time port and keeps no wrong-entry state.
/// </summary>
public sealed class ExitChallenge
{
    private readonly object _gate = new();
    private readonly VisibleWaitAccumulator _wait;
    private readonly string? _phrase;
    private bool _phraseAccepted;
    private bool _cancelled;

    private ExitChallenge(ExitChallengeKind kind, VisibleWaitAccumulator wait, string? phrase)
    {
        Kind = kind;
        _wait = wait;
        _phrase = phrase;
    }

    public ExitChallengeKind Kind { get; }

    /// <summary>The restored wait was unusable and restarted from zero (B7).</summary>
    public bool StateLost => _wait.StateLost;

    /// <summary>Time that could not be verified was not credited.</summary>
    public bool TimeUnverified => _wait.TimeUnverified;

    /// <summary>Creates the friction challenge of a profile; <paramref name="config"/> must satisfy B2.</summary>
    /// <param name="saved">The wait saved by <see cref="SaveProgress"/>, to continue after a restart.</param>
    public static ExitChallenge CreateFriction(
        FrictionConfig config,
        IProtectedClock clock,
        VisibleWaitSnapshot? saved = null,
        TimeSpan? freshness = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(clock);
        var issues = ProtectionConfigValidator.ValidateFriction(config);
        if (issues.Count > 0)
        {
            throw new ArgumentException($"The friction configuration is invalid: {string.Join(", ", issues)}.", nameof(config));
        }

        var phrase = string.IsNullOrWhiteSpace(config.RequiredPhrase) ? null : config.RequiredPhrase.Trim();
        var wait = VisibleWaitAccumulator.Restore(clock, TimeSpan.FromSeconds(config.WaitSeconds), saved, freshness);
        return new ExitChallenge(ExitChallengeKind.Friction, wait, phrase);
    }

    /// <summary>
    /// Creates the recovery challenge: a visible wait of 1 to 30 minutes (default five), then a manually typed
    /// phrase. Which phrase is open question T096 in <c>protection.md</c>, so the caller supplies it.
    /// </summary>
    public static ExitChallenge CreateRecovery(
        IProtectedClock clock,
        string requiredPhrase,
        TimeSpan? wait = null,
        VisibleWaitSnapshot? saved = null,
        TimeSpan? freshness = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(requiredPhrase);
        var length = TimeSpan.FromMinutes(ProtectionLimits.RecoveryWaitDefaultMinutes);
        if (wait is { } requested)
        {
            if (requested < TimeSpan.FromMinutes(ProtectionLimits.RecoveryWaitMinMinutes)
                || requested > TimeSpan.FromMinutes(ProtectionLimits.RecoveryWaitMaxMinutes))
            {
                throw new ArgumentOutOfRangeException(nameof(wait), "The recovery wait must be 1 to 30 minutes.");
            }

            length = requested;
        }

        if (string.IsNullOrWhiteSpace(requiredPhrase) || ProtectionConfigValidator.PhraseLength(requiredPhrase) > ProtectionLimits.PhraseMaxLength)
        {
            throw new ArgumentException("The recovery phrase must be 1 to 200 characters.", nameof(requiredPhrase));
        }

        return new ExitChallenge(
            ExitChallengeKind.Recovery,
            VisibleWaitAccumulator.Restore(clock, length, saved, freshness),
            requiredPhrase.Trim());
    }

    /// <summary>Reports the waiting screen state now and returns the status.</summary>
    public ExitChallengeStatus ReportScreen(WaitScreenState state)
    {
        lock (_gate)
        {
            return Status(_cancelled ? _wait.Evaluate() : _wait.Report(state));
        }
    }

    /// <summary>Credits what the last report still vouches for and returns the status.</summary>
    public ExitChallengeStatus GetStatus()
    {
        lock (_gate)
        {
            return Status(_wait.Evaluate());
        }
    }

    /// <summary>Checks the phrase typed after the wait: case-insensitive, surrounding spaces ignored, paste rejected.</summary>
    public PhraseResult SubmitPhrase(string entered, PhraseInputMethod method)
    {
        ArgumentNullException.ThrowIfNull(entered);
        if (!Enum.IsDefined(method))
        {
            // Fail closed: an undefined value must not pass the paste guard as typed input.
            throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown phrase input method.");
        }

        lock (_gate)
        {
            var progress = _wait.Evaluate();
            if (_cancelled)
            {
                return PhraseResult.Cancelled;
            }

            if (_phrase is null)
            {
                return PhraseResult.NoPhraseRequired;
            }

            if (!progress.IsComplete)
            {
                return PhraseResult.WaitNotComplete;
            }

            if (method == PhraseInputMethod.Pasted)
            {
                return PhraseResult.PasteNotAllowed;
            }

            if (!PhraseMatcher.Matches(_phrase, entered))
            {
                return PhraseResult.Mismatch;
            }

            _phraseAccepted = true;
            return PhraseResult.Accepted;
        }
    }

    /// <summary>The wait to persist so that it survives a restart until cancellation or session end (B3).</summary>
    public VisibleWaitSnapshot SaveProgress()
    {
        lock (_gate)
        {
            return _cancelled ? new VisibleWaitSnapshot(TimeSpan.Zero) : _wait.Snapshot();
        }
    }

    /// <summary>Explicit cancellation: the accrued wait is dropped and the challenge cannot complete.</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            _cancelled = true;
        }
    }

    private ExitChallengeStatus Status(VisibleWaitProgress progress) =>
        new(
            _cancelled ? new VisibleWaitProgress(TimeSpan.Zero, progress.Required, IsComplete: false) : progress,
            _phrase is not null,
            _phraseAccepted,
            _cancelled);
}

/// <summary>The phrase comparison of B2.</summary>
public static class PhraseMatcher
{
    /// <summary>Equal ignoring case and surrounding white space; the strings are never logged.</summary>
    public static bool Matches(string required, string entered)
    {
        ArgumentNullException.ThrowIfNull(required);
        ArgumentNullException.ThrowIfNull(entered);
        return string.Equals(required.Trim(), entered.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
