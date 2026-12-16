namespace FocusManager.Core.Statistics;

/// <summary>
/// Writes personal statistics events (STAT-001 to STAT-003). Implementations are local and offline; a recorded
/// event is never removed by technical cleanup (P5).
/// </summary>
public interface IStatisticsRecorder
{
    /// <summary>Inserts a session record, or replaces the record with the same identifier (a recovered session continues its record, G3).</summary>
    Task RecordSessionAsync(SessionRecord session, CancellationToken cancellationToken = default);

    /// <summary>Adds usage time to the date and target.</summary>
    Task AddUsageAsync(UsageRecord usage, CancellationToken cancellationToken = default);

    /// <summary>Records one blocked attempt. Returns <c>false</c> when the event identifier was already recorded.</summary>
    Task<bool> RecordBlockedAttemptAsync(BlockedAttemptRecord attempt, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads personal statistics aggregates. The device time zone is supplied per call, so day boundaries follow the
/// device date at the time of reading (see the T104 time-zone question in <c>docs/spec/stats.md</c>).
/// </summary>
public interface IStatisticsReader
{
    Task<DayStatistics> GetDayAsync(DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken = default);

    /// <summary>The day against the previous day.</summary>
    Task<PeriodComparison> GetDayComparisonAsync(DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken = default);

    /// <summary>The Monday-to-Sunday week that contains <paramref name="anyDayInWeek"/> against the previous week.</summary>
    Task<PeriodComparison> GetWeekComparisonAsync(DateOnly anyDayInWeek, TimeZoneInfo zone, CancellationToken cancellationToken = default);

    /// <summary>All recorded session records, ordered by start time and then identifier.</summary>
    Task<IReadOnlyList<SessionRecord>> GetSessionHistoryAsync(CancellationToken cancellationToken = default);

    /// <summary>Progress over all history with the streak evaluated through <paramref name="asOf"/>. Designated rest days come from the caller.</summary>
    Task<ProgressSummary> GetProgressAsync(
        DateOnly asOf,
        TimeZoneInfo zone,
        IReadOnlySet<DateOnly> restDays,
        CancellationToken cancellationToken = default);
}
