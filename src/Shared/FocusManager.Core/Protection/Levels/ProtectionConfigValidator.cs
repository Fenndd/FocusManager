namespace FocusManager.Core.Protection.Levels;

/// <summary>Limits fixed by owner answers B2 and B4.1.</summary>
public static class ProtectionLimits
{
    public const int FrictionWaitMinSeconds = 5;

    public const int FrictionWaitMaxSeconds = 30 * 60;

    public const int FrictionWaitDefaultSeconds = 30;

    public const int PhraseMaxLength = 200;

    public const int RecoveryWaitMinMinutes = 1;

    public const int RecoveryWaitMaxMinutes = 30;

    public const int RecoveryWaitDefaultMinutes = 5;

    public const int TextPasswordMinLength = 4;

    public const int TextPasswordMaxLength = 64;

    public const int NumericCodeMinDigits = 4;

    public const int NumericCodeMaxDigits = 12;
}

public enum ProtectionConfigIssue
{
    /// <summary>The level is friction but no friction parameters exist.</summary>
    FrictionMissing,

    /// <summary>The level is password but no password parameters exist.</summary>
    PasswordMissing,

    /// <summary>The level is strict but no strict parameters exist.</summary>
    StrictMissing,

    /// <summary>The friction has neither a wait nor a phrase (B2).</summary>
    FrictionNoTask,

    /// <summary>The wait is neither 0 nor 5 seconds to 30 minutes (B2).</summary>
    FrictionWaitOutOfRange,

    /// <summary>The phrase is blank or longer than 200 characters (B2).</summary>
    FrictionPhraseInvalid,
    RecoveryWaitOutOfRange
}

public static class ProtectionConfigValidator
{
    /// <summary>
    /// Reports every problem of <paramref name="config"/> for the effective level. Friction parameters are checked
    /// whenever they are present, because they become active when the level is raised or lowered to friction.
    /// </summary>
    public static IReadOnlyList<ProtectionConfigIssue> Validate(ProtectionConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var issues = new List<ProtectionConfigIssue>();

        switch (config.Level)
        {
            case ProtectionLevel.Friction when config.Friction is null:
                issues.Add(ProtectionConfigIssue.FrictionMissing);
                break;
            case ProtectionLevel.Password when config.Password is null:
                issues.Add(ProtectionConfigIssue.PasswordMissing);
                break;
            case ProtectionLevel.Strict when config.Strict is null:
                issues.Add(ProtectionConfigIssue.StrictMissing);
                break;
        }

        if (config.Friction is { } friction)
        {
            issues.AddRange(ValidateFriction(friction));
        }

        if (config.Password is { RecoveryWaitMinutes: < ProtectionLimits.RecoveryWaitMinMinutes or > ProtectionLimits.RecoveryWaitMaxMinutes })
        {
            issues.Add(ProtectionConfigIssue.RecoveryWaitOutOfRange);
        }

        return issues;
    }

    public static IReadOnlyList<ProtectionConfigIssue> ValidateFriction(FrictionConfig friction)
    {
        ArgumentNullException.ThrowIfNull(friction);
        var issues = new List<ProtectionConfigIssue>();
        var hasWait = friction.WaitSeconds != 0;
        var hasPhrase = !string.IsNullOrWhiteSpace(friction.RequiredPhrase);

        if (hasWait && (friction.WaitSeconds < ProtectionLimits.FrictionWaitMinSeconds
                        || friction.WaitSeconds > ProtectionLimits.FrictionWaitMaxSeconds))
        {
            issues.Add(ProtectionConfigIssue.FrictionWaitOutOfRange);
        }

        if (friction.RequiredPhrase is not null && (!hasPhrase || PhraseLength(friction.RequiredPhrase) > ProtectionLimits.PhraseMaxLength))
        {
            issues.Add(ProtectionConfigIssue.FrictionPhraseInvalid);
        }
        else if (!hasWait && !hasPhrase)
        {
            issues.Add(ProtectionConfigIssue.FrictionNoTask);
        }

        return issues;
    }

    /// <summary>Length in characters (Unicode code points) after trimming, as JSON Schema <c>maxLength</c> counts.</summary>
    internal static int PhraseLength(string phrase) => phrase.Trim().EnumerateRunes().Count();
}
