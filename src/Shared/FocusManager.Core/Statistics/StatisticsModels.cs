namespace FocusManager.Core.Statistics;

/// <summary>
/// How a profile session ended (STAT-002, G3). Only <see cref="Completed"/> is a success; every outcome
/// keeps its actual focused duration.
/// </summary>
public enum SessionOutcome
{
    Completed,
    EndedEarly,
    EmergencyExit,
    Interrupted
}

/// <summary>Kinds of usage target (STAT-001, <c>UsageEntry.category</c>).</summary>
public enum UsageCategory
{
    App,
    Website
}

/// <summary>Kinds of blocked-open target (STAT-003, <c>BlockedAttemptEntry.category</c>).</summary>
public enum BlockedAttemptCategory
{
    App,
    Website,
    Folder,
    Content
}

/// <summary>
/// One profile session (G4: separate record per profile). Elapsed focus is <see cref="ActualDurationSeconds"/>
/// measured by the platform; aggregation places the interval at <see cref="StartedAtUtc"/> (see the T104
/// clarification in <c>docs/spec/stats.md</c>).
/// </summary>
public sealed record SessionRecord(
    string SessionId,
    string ProfileId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset EndedAtUtc,
    int ActualDurationSeconds,
    int? PlannedDurationSeconds,
    SessionOutcome Outcome,
    RecordingZone? Zone = null);

/// <summary>
/// Usage time added for one device date and target (STAT-001). <see cref="DurationSeconds"/> is an increment:
/// recording the same target again on the same date adds to its total.
/// </summary>
public sealed record UsageRecord(DateOnly Date, UsageCategory Category, string Target, int DurationSeconds, RecordingZone? Zone = null);

/// <summary>
/// One genuine blocked open attempt (G5, STAT-003). <see cref="EventId"/> identifies the attempt; recording the
/// same identifier again (a retried delivery) does not count a second attempt.
/// </summary>
public sealed record BlockedAttemptRecord(
    string EventId,
    BlockedAttemptCategory Category,
    string Target,
    DateTimeOffset AttemptedAtUtc,
    RecordingZone? Zone = null);

/// <summary>Usage total of one target within a day.</summary>
public sealed record UsageTotal(UsageCategory Category, string Target, long DurationSeconds);

/// <summary>Blocked attempts to one target within a day.</summary>
public sealed record BlockedAttemptTotal(
    BlockedAttemptCategory Category,
    string Target,
    int Count,
    DateTimeOffset LastAttemptAtUtc);

/// <summary>
/// Statistics of one device date. Sessions and attempts are attributed to the date on which they complete or occur;
/// focused time is the union of session intervals clipped to that day.
/// </summary>
public sealed record DayStatistics(
    DateOnly Date,
    long FocusedSeconds,
    int CompletedSessionCount,
    int EndedEarlySessionCount,
    int EmergencyExitSessionCount,
    int InterruptedSessionCount,
    bool QualifyingDay,
    IReadOnlyList<UsageTotal> Usage,
    IReadOnlyList<BlockedAttemptTotal> BlockedAttempts,
    IReadOnlyList<SessionRecord> Sessions);

/// <summary>Totals of an inclusive date range (a day or a Monday-to-Sunday week).</summary>
public sealed record PeriodSummary(
    DateOnly StartDate,
    DateOnly EndDate,
    long FocusedSeconds,
    int CompletedSessionCount,
    int EndedEarlySessionCount,
    int QualifyingDayCount,
    long UsageSeconds,
    int BlockedAttemptCount);

/// <summary>A period against the immediately preceding period of the same length.</summary>
public sealed record PeriodComparison(PeriodSummary Current, PeriodSummary Previous);

/// <summary>
/// Progress over all recorded history, with the streak evaluated through <see cref="AsOfDate"/> (G6, P5).
/// </summary>
public sealed record ProgressSummary(
    DateOnly AsOfDate,
    long TotalFocusedSeconds,
    int CompletedSessionCount,
    int EndedEarlySessionCount,
    int CurrentStreakDays,
    int BestStreakDays);

/// <summary>The complete local data set the pure rules read.</summary>
public sealed record StatisticsData(
    IReadOnlyList<SessionRecord> Sessions,
    IReadOnlyList<UsageRecord> Usage,
    IReadOnlyList<BlockedAttemptRecord> Attempts,
    IReadOnlyList<ProfileRestSchedule>? RestHistory = null,
    DateOnly? LiveProgressFloor = null);
