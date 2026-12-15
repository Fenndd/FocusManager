using FocusManager.Core.Protection.Levels;

namespace FocusManager.Core.Protection.Emergency;

/// <summary>
/// Defaults and limits for strict-level emergency exit (PROT-005, L1, B6).
/// </summary>
public static class EmergencyExitLimits
{
    public const bool DefaultEnabled = true;

    public const int DefaultMaxUsesPerPeriod = 1;

    public const int MinMaxUsesPerPeriod = 1;

    public const int MaxMaxUsesPerPeriod = 10;

    public const EmergencyExitPeriod DefaultPeriod = EmergencyExitPeriod.Day;

    public const int DefaultDelayMinutes = 5;

    public const int MinDelayMinutes = 1;

    public const int MaxDelayMinutes = 60;

    /// <summary>Weekly allowance resets at Monday 00:00 device local time (B6, C9).</summary>
    public const DayOfWeek WeeklyResetDay = DayOfWeek.Monday;

    public static EmergencyExitConfig CreateDefault() =>
        new(DefaultEnabled, DefaultMaxUsesPerPeriod, DefaultPeriod, DefaultDelayMinutes);
}

public enum EmergencyExitConfigIssue
{
    /// <summary>The protection level is strict, but no strict parameters exist.</summary>
    StrictMissing,

    /// <summary>Allowed uses per period is outside 1–10 (B6).</summary>
    MaxUsesOutOfRange,

    /// <summary>Wait delay is outside 1–60 minutes (B6).</summary>
    DelayMinutesOutOfRange,

    /// <summary>The period is not <see cref="EmergencyExitPeriod.Day"/> or <see cref="EmergencyExitPeriod.Week"/>.</summary>
    UnknownPeriod
}

/// <summary>Validates <see cref="EmergencyExitConfig"/> against owner decisions L1 and B6.</summary>
public static class EmergencyExitConfigValidator
{
    public static IReadOnlyList<EmergencyExitConfigIssue> Validate(EmergencyExitConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var issues = new List<EmergencyExitConfigIssue>();

        if (config.MaxUsesPerPeriod < EmergencyExitLimits.MinMaxUsesPerPeriod
            || config.MaxUsesPerPeriod > EmergencyExitLimits.MaxMaxUsesPerPeriod)
        {
            issues.Add(EmergencyExitConfigIssue.MaxUsesOutOfRange);
        }

        if (!Enum.IsDefined(config.Period))
        {
            issues.Add(EmergencyExitConfigIssue.UnknownPeriod);
        }

        if (config.DelayMinutes < EmergencyExitLimits.MinDelayMinutes
            || config.DelayMinutes > EmergencyExitLimits.MaxDelayMinutes)
        {
            issues.Add(EmergencyExitConfigIssue.DelayMinutesOutOfRange);
        }

        return issues;
    }

    public static IReadOnlyList<EmergencyExitConfigIssue> Validate(ProtectionConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (config.Level == ProtectionLevel.Strict && config.Strict is null)
        {
            return [EmergencyExitConfigIssue.StrictMissing];
        }

        return config.Strict is { } strict ? Validate(strict.EmergencyExit) : [];
    }
}
