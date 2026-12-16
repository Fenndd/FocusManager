using FocusManager.Core.Statistics;

namespace FocusManager.Core.Tests.Statistics;

/// <summary>
/// Test double for the statistics ports: keeps records in memory and reads them through <see cref="StatisticsCalculator"/>.
/// It mirrors the SQLite store's rules (session upsert by identifier, additive usage, attempts counted once per event).
/// </summary>
internal sealed class InMemoryStatisticsStore : IStatisticsRecorder, IStatisticsReader
{
    private readonly Dictionary<string, SessionRecord> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<(DateOnly Date, UsageCategory Category, string Target), long> _usage = new();
    private readonly Dictionary<string, BlockedAttemptRecord> _attempts = new(StringComparer.Ordinal);

    public Task RecordSessionAsync(SessionRecord session, CancellationToken cancellationToken = default)
    {
        _sessions[session.SessionId] = session;
        return Task.CompletedTask;
    }

    public Task AddUsageAsync(UsageRecord usage, CancellationToken cancellationToken = default)
    {
        var key = (usage.Date, usage.Category, usage.Target);
        _usage[key] = (_usage.TryGetValue(key, out var seconds) ? seconds : 0) + usage.DurationSeconds;
        return Task.CompletedTask;
    }

    public Task<bool> RecordBlockedAttemptAsync(BlockedAttemptRecord attempt, CancellationToken cancellationToken = default)
    {
        var inserted = _attempts.TryAdd(attempt.EventId, attempt);
        return Task.FromResult(inserted);
    }

    public Task<DayStatistics> GetDayAsync(DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken = default) =>
        Task.FromResult(StatisticsCalculator.Day(Data(), day, zone));

    public Task<PeriodComparison> GetDayComparisonAsync(DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken = default) =>
        Task.FromResult(StatisticsCalculator.DayComparison(Data(), day, zone));

    public Task<PeriodComparison> GetWeekComparisonAsync(DateOnly anyDayInWeek, TimeZoneInfo zone, CancellationToken cancellationToken = default) =>
        Task.FromResult(StatisticsCalculator.WeekComparison(Data(), anyDayInWeek, zone));

    public Task<IReadOnlyList<SessionRecord>> GetSessionHistoryAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SessionRecord>>(
            _sessions.Values.OrderBy(session => session.StartedAtUtc).ThenBy(session => session.SessionId, StringComparer.Ordinal).ToList());

    public Task<ProgressSummary> GetProgressAsync(
        DateOnly asOf,
        TimeZoneInfo zone,
        IReadOnlySet<DateOnly> restDays,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(StatisticsCalculator.Progress(Data(), asOf, zone, restDays));

    private StatisticsData Data() => new(
        _sessions.Values.ToList(),
        _usage.Select(pair => new UsageRecord(pair.Key.Date, pair.Key.Category, pair.Key.Target, checked((int)pair.Value))).ToList(),
        _attempts.Values.ToList());
}
