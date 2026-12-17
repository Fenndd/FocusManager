using FocusManager.Core.Protection.Levels;

namespace FocusManager.Core.Protection.Emergency;

/// <summary>Serializable snapshot of consumed emergency exits keyed by device local calendar date (B6, C9).</summary>
public sealed record EmergencyExitLedgerSnapshot(IReadOnlyDictionary<DateOnly, int> UsesByDate)
{
    public static EmergencyExitLedgerSnapshot Empty { get; } = new(new Dictionary<DateOnly, int>());
}

/// <summary>Allowance availability for a given device date and <see cref="EmergencyExitConfig"/>.</summary>
public sealed record EmergencyExitAllowanceStatus(
    DateOnly DeviceDate,
    EmergencyExitPeriod Period,
    DateOnly PeriodStartDate,
    int UsedInPeriod,
    int MaxUsesPerPeriod)
{
    public int RemainingUses => UsedInPeriod >= MaxUsesPerPeriod ? 0 : MaxUsesPerPeriod - UsedInPeriod;

    public bool IsExhausted => UsedInPeriod >= MaxUsesPerPeriod;
}

/// <summary>
/// Shared emergency-exit allowance ledger per OS user per device across profiles (PROT-005, B6, C9).
/// </summary>
/// <remarks>
/// Grants are recorded by device local calendar date (<see cref="DateOnly"/>). Crossing midnight or Monday 00:00
/// resets the active period count, while rolling the device clock back to a previously consumed date or week
/// restores that date's or week's recorded consumption (C9).
/// </remarks>
public sealed class EmergencyExitAllowanceLedger
{
    private readonly object _gate = new();
    private readonly Dictionary<DateOnly, int> _usesByDate = new();

    public EmergencyExitConfig Settings { get; }

    public EmergencyExitAllowanceLedger(EmergencyExitConfig? settings = null)
    {
        Settings = settings ?? EmergencyExitLimits.CreateDefault();
    }

    private EmergencyExitAllowanceLedger(Dictionary<DateOnly, int> usesByDate, bool stateLost, EmergencyExitConfig? settings)
        : this(settings)
    {
        _usesByDate = usesByDate;
        StateLost = stateLost;
    }

    /// <summary>True when restored from a corrupt snapshot, so accounting restarted empty (B7).</summary>
    public bool StateLost { get; }

    /// <summary>
    /// Upper bound on restored per-date use counts; safely above both B6 (10) and the legacy T021 schema ceiling (100)
    /// while preventing 7-day weekly sums from approaching <see cref="int.MaxValue"/>.
    /// </summary>
    public const int MaxRestoredUsesPerDate = 10_000;

    public static EmergencyExitAllowanceLedger Restore(EmergencyExitLedgerSnapshot? snapshot, EmergencyExitConfig? settings = null)
    {
        if (snapshot is null)
        {
            return new EmergencyExitAllowanceLedger(settings);
        }

        if (snapshot.UsesByDate is null)
        {
            return new EmergencyExitAllowanceLedger(new Dictionary<DateOnly, int>(), stateLost: true, settings);
        }

        var copy = new Dictionary<DateOnly, int>();
        foreach (var (date, count) in snapshot.UsesByDate)
        {
            if (count < 0 || count > MaxRestoredUsesPerDate)
            {
                return new EmergencyExitAllowanceLedger(new Dictionary<DateOnly, int>(), stateLost: true, settings);
            }

            if (count > 0)
            {
                copy[date] = count;
            }
        }

        return new EmergencyExitAllowanceLedger(copy, stateLost: false, settings);
    }

    public static DateOnly GetPeriodStart(DateOnly deviceDate, EmergencyExitPeriod period)
    {
        return period switch
        {
            EmergencyExitPeriod.Day => deviceDate,
            EmergencyExitPeriod.Week => GetMondayOfWeek(deviceDate),
            _ => throw new ArgumentOutOfRangeException(nameof(period), period, "Unknown emergency exit period.")
        };
    }

    public EmergencyExitAllowanceStatus GetStatus(DateOnly deviceDate)
    {
        ValidateConfigForAccounting(Settings);

        lock (_gate)
        {
            return BuildStatus(deviceDate, Settings);
        }
    }

    /// <summary>
    /// Atomically checks whether an allowance remains for <paramref name="deviceDate"/> and, if so, charges one use.
    /// Called only upon a successful emergency exit (B6).
    /// </summary>
    public bool TryConsume(DateOnly deviceDate, out EmergencyExitAllowanceStatus statusAfter)
    {
        ValidateConfigForAccounting(Settings);

        lock (_gate)
        {
            var current = BuildStatus(deviceDate, Settings);
            if (!Settings.Enabled || current.IsExhausted)
            {
                statusAfter = current;
                return false;
            }

            _usesByDate[deviceDate] = _usesByDate.GetValueOrDefault(deviceDate) + 1;
            statusAfter = BuildStatus(deviceDate, Settings);
            return true;
        }
    }

    public EmergencyExitLedgerSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new EmergencyExitLedgerSnapshot(new Dictionary<DateOnly, int>(_usesByDate));
        }
    }

    private EmergencyExitAllowanceStatus BuildStatus(DateOnly deviceDate, EmergencyExitConfig config)
    {
        var periodStart = GetPeriodStart(deviceDate, config.Period);
        var used = config.Period switch
        {
            EmergencyExitPeriod.Day => _usesByDate.GetValueOrDefault(deviceDate),
            EmergencyExitPeriod.Week => SumWeekUses(periodStart),
            _ => throw new ArgumentOutOfRangeException(nameof(config), config.Period, "Unknown emergency exit period.")
        };

        return new EmergencyExitAllowanceStatus(deviceDate, config.Period, periodStart, used, config.MaxUsesPerPeriod);
    }

    private int SumWeekUses(DateOnly monday)
    {
        long total = 0;
        for (var i = 0; i < 7; i++)
        {
            total += _usesByDate.GetValueOrDefault(monday.AddDays(i));
        }

        return total >= int.MaxValue ? int.MaxValue : (int)total;
    }

    private static DateOnly GetMondayOfWeek(DateOnly date)
    {
        var daysSinceMonday = ((int)date.DayOfWeek - (int)EmergencyExitLimits.WeeklyResetDay + 7) % 7;
        return date.AddDays(-daysSinceMonday);
    }

    private static void ValidateConfigForAccounting(EmergencyExitConfig config)
    {
        var issues = EmergencyExitConfigValidator.Validate(config);
        if (issues.Count > 0)
        {
            throw new ArgumentException($"Invalid emergency exit configuration: {string.Join(", ", issues)}.", nameof(config));
        }
    }
}
