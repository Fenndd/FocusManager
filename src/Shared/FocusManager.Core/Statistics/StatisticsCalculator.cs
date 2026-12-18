namespace FocusManager.Core.Statistics;

/// <summary>
/// Pure aggregation rules for personal statistics (STAT-001 to STAT-004, T104 clarifications in <c>docs/spec/stats.md</c>).
/// Reads only the supplied data and time zone; it has no storage, clock or platform dependency.
/// </summary>
public static class StatisticsCalculator
{
    /// <summary>A successful session must last at least this long to qualify its completion day (G6).</summary>
    public const int QualifyingSessionSeconds = 15 * 60;

    /// <summary>The Monday that starts the week containing <paramref name="date"/> (G6).</summary>
    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>One device date: focused time, session counts by outcome, qualifying status, usage and attempts.</summary>
    public static DayStatistics Day(StatisticsData data, DateOnly day, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(zone);

        var sessions = data.Sessions
            .Where(session => CompletionDate(session, zone) == day)
            .OrderBy(session => session.StartedAtUtc)
            .ThenBy(session => session.SessionId, StringComparer.Ordinal)
            .ToList();

        var usage = data.Usage
            .Where(entry => entry.Date == day)
            .GroupBy(entry => (entry.Category, entry.Target), UsageKeyComparer.Instance)
            .Select(group => new UsageTotal(group.Key.Category, group.Key.Target, group.Sum(entry => (long)entry.DurationSeconds)))
            .OrderBy(total => total.Category)
            .ThenBy(total => total.Target, StringComparer.Ordinal)
            .ToList();

        var attempts = DistinctAttempts(data.Attempts)
            .Where(attempt => AttemptDate(attempt, zone) == day)
            .GroupBy(attempt => (attempt.Category, attempt.Target), AttemptKeyComparer.Instance)
            .Select(group => new BlockedAttemptTotal(
                group.Key.Category,
                group.Key.Target,
                group.Count(),
                group.Max(attempt => attempt.AttemptedAtUtc)))
            .OrderBy(total => total.Category)
            .ThenBy(total => total.Target, StringComparer.Ordinal)
            .ToList();

        return new DayStatistics(
            Date: day,
            FocusedSeconds: FocusedSeconds(data.Sessions, day, day, zone),
            CompletedSessionCount: sessions.Count(session => session.Outcome == SessionOutcome.Completed),
            EndedEarlySessionCount: sessions.Count(session => session.Outcome == SessionOutcome.EndedEarly),
            EmergencyExitSessionCount: sessions.Count(session => session.Outcome == SessionOutcome.EmergencyExit),
            InterruptedSessionCount: sessions.Count(session => session.Outcome == SessionOutcome.Interrupted),
            QualifyingDay: sessions.Any(IsQualifying),
            Usage: usage,
            BlockedAttempts: attempts,
            Sessions: sessions);
    }

    /// <summary>The day against the previous day.</summary>
    public static PeriodComparison DayComparison(StatisticsData data, DateOnly day, TimeZoneInfo zone)
    {
        return new PeriodComparison(
            Period(data, day, day, zone),
            Period(data, day.AddDays(-1), day.AddDays(-1), zone));
    }

    /// <summary>The Monday-to-Sunday week containing <paramref name="anyDayInWeek"/> against the previous week.</summary>
    public static PeriodComparison WeekComparison(StatisticsData data, DateOnly anyDayInWeek, TimeZoneInfo zone)
    {
        var start = WeekStart(anyDayInWeek);
        return new PeriodComparison(
            Period(data, start, start.AddDays(6), zone),
            Period(data, start.AddDays(-7), start.AddDays(-1), zone));
    }

    /// <summary>Totals of an inclusive date range. Focused time is the union of session intervals clipped to the range.</summary>
    public static PeriodSummary Period(StatisticsData data, DateOnly start, DateOnly end, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(zone);
        if (end < start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), "The end date precedes the start date.");
        }

        var sessions = data.Sessions
            .Where(session => InRange(CompletionDate(session, zone), start, end))
            .ToList();

        return new PeriodSummary(
            StartDate: start,
            EndDate: end,
            FocusedSeconds: FocusedSeconds(data.Sessions, start, end, zone),
            CompletedSessionCount: sessions.Count(session => session.Outcome == SessionOutcome.Completed),
            EndedEarlySessionCount: sessions.Count(session => session.Outcome == SessionOutcome.EndedEarly),
            QualifyingDayCount: sessions
                .Where(IsQualifying)
                .Select(session => CompletionDate(session, zone))
                .Distinct()
                .Count(),
            UsageSeconds: data.Usage.Where(entry => InRange(entry.Date, start, end)).Sum(entry => (long)entry.DurationSeconds),
            BlockedAttemptCount: DistinctAttempts(data.Attempts)
                .Count(attempt => InRange(AttemptDate(attempt, zone), start, end)));
    }

    /// <summary>
    /// Progress over all history. Focused time and session counts cover every record; the streak walks each calendar
    /// day up to <paramref name="asOf"/>. A qualifying day adds one. A rest day without a qualifying session keeps the
    /// streak and adds nothing. Only a closed ordinary day without one ends it. The best streak is the highest value reached.
    /// </summary>
    public static ProgressSummary Progress(StatisticsData data, DateOnly asOf, TimeZoneInfo zone, IReadOnlySet<DateOnly> restDays)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(restDays);

        var qualifyingDays = data.Sessions
            .Where(IsQualifying)
            .Select(session => CompletionDate(session, zone))
            .ToHashSet();

        var currentStreak = 0;
        var bestStreak = 0;
        if (qualifyingDays.Count > 0)
        {
            // Start participation at each profile's first recorded completion, not the creation of an unused profile.
            var schedules = (data.RestHistory ?? []).ToLookup(change => change.ProfileId, StringComparer.Ordinal);
            var changes = data.Sessions
                .GroupBy(session => session.ProfileId, StringComparer.Ordinal)
                .SelectMany(group =>
                {
                    var first = group.Min(session => CompletionDate(session, zone));
                    // Use the last schedule in force on first participation, never one from a future edit.
                    var history = schedules[group.Key].OrderBy(change => change.EffectiveDate);
                    var initial = history.LastOrDefault(change => change.EffectiveDate <= first);
                    return history.Where(change => change.EffectiveDate > first)
                        .Prepend(new ProfileRestSchedule(group.Key, first, initial is null ? 0 : initial.WeekdayMask));
                })
                .OrderBy(change => change.EffectiveDate)
                .ToArray();
            var active = new Dictionary<string, int>(StringComparer.Ordinal);
            var next = 0;
            for (var day = qualifyingDays.Min(); day <= asOf; day = day.AddDays(1))
            {
                while (next < changes.Length && changes[next].EffectiveDate <= day)
                {
                    var change = changes[next++];
                    if (change.WeekdayMask is { } mask)
                    {
                        active[change.ProfileId] = mask;
                    }
                    else
                    {
                        active.Remove(change.ProfileId);
                    }
                }

                if (qualifyingDays.Contains(day))
                {
                    currentStreak++;
                    bestStreak = Math.Max(bestStreak, currentStreak);
                }
                else if ((day < asOf || day < data.LiveProgressFloor) && !restDays.Contains(day)
                    && (active.Count == 0 || active.Values.Any(mask => (mask & (1 << (int)day.DayOfWeek)) == 0)))
                {
                    currentStreak = 0;
                }

                if (day == asOf)
                {
                    break; // Also avoids advancing past DateOnly.MaxValue.
                }
            }
        }

        return new ProgressSummary(
            AsOfDate: asOf,
            TotalFocusedSeconds: FocusedSeconds(data.Sessions, DateOnly.MinValue, DateOnly.MaxValue, zone),
            CompletedSessionCount: data.Sessions.Count(session => session.Outcome == SessionOutcome.Completed),
            EndedEarlySessionCount: data.Sessions.Count(session => session.Outcome == SessionOutcome.EndedEarly),
            CurrentStreakDays: currentStreak,
            BestStreakDays: bestStreak);
    }

    /// <summary>The instant a session's elapsed time ends: its start plus its actual duration.</summary>
    public static DateTimeOffset ElapsedEnd(SessionRecord session) => session.StartedAtUtc.AddSeconds(session.ActualDurationSeconds);

    /// <summary>The device date on which a session completes (its <see cref="ElapsedEnd"/>).</summary>
    public static DateOnly CompletionDate(SessionRecord session, TimeZoneInfo zone) =>
        DeviceCalendar.LocalDate(ElapsedEnd(session), session.Zone?.Resolve(session.StartedAtUtc) ?? zone);

    private static DateOnly AttemptDate(BlockedAttemptRecord attempt, TimeZoneInfo zone) =>
        DeviceCalendar.LocalDate(attempt.AttemptedAtUtc, attempt.Zone?.Resolve(attempt.AttemptedAtUtc) ?? zone);

    private static bool IsQualifying(SessionRecord session) =>
        session.Outcome == SessionOutcome.Completed && session.ActualDurationSeconds >= QualifyingSessionSeconds;

    private static bool InRange(DateOnly date, DateOnly start, DateOnly end) => date >= start && date <= end;

    // Attempts are counted once per event identifier, so a retried delivery of one event adds nothing (G5).
    private static IEnumerable<BlockedAttemptRecord> DistinctAttempts(IEnumerable<BlockedAttemptRecord> attempts) =>
        attempts.GroupBy(attempt => attempt.EventId, StringComparer.Ordinal).Select(group => group.First());

    /// <summary>
    /// Union of the elapsed intervals of all sessions (G4: overlapping time counts once), clipped to the device
    /// dates <paramref name="start"/> to <paramref name="end"/>, in whole seconds.
    /// </summary>
    private static long FocusedSeconds(IEnumerable<SessionRecord> sessions, DateOnly start, DateOnly end, TimeZoneInfo zone)
    {
        // A zone change during overlapping sessions must not count one UTC instant in two different days.
        // Assign the overlap to the first start (then ordinal ID), and clip only each uncovered tail.
        var coveredUntil = DateTimeOffset.MinValue;
        var windows = new Dictionary<TimeZoneInfo, (DeviceCalendar.DayBoundary? Start, DeviceCalendar.DayBoundary? End)>();
        long ticks = 0;
        foreach (var session in sessions.Where(item => item.ActualDurationSeconds > 0)
                     .OrderBy(item => item.StartedAtUtc).ThenBy(item => item.SessionId, StringComparer.Ordinal))
        {
            var intervalEnd = ElapsedEnd(session);
            if (intervalEnd <= coveredUntil)
            {
                continue;
            }

            var intervalStart = session.StartedAtUtc > coveredUntil ? session.StartedAtUtc : coveredUntil;
            coveredUntil = intervalEnd;
            var recorded = session.Zone?.Resolve(session.StartedAtUtc) ?? zone;
            if (!windows.TryGetValue(recorded, out var window))
            {
                window = (
                    start == DateOnly.MinValue ? null : DeviceCalendar.GetDayBoundary(start, recorded),
                    end == DateOnly.MaxValue ? null : DeviceCalendar.GetDayBoundary(end.AddDays(1), recorded));
                windows.Add(recorded, window);
            }

            // Subtract time on or after the following date, using both occurrences if midnight repeats.
            var startTicks = intervalStart.UtcTicks;
            var endTicks = intervalEnd.UtcTicks;
            ticks += (window.Start?.ElapsedAtOrAfter(startTicks, endTicks) ?? endTicks - startTicks)
                - (window.End?.ElapsedAtOrAfter(startTicks, endTicks) ?? 0);
        }

        return ticks / TimeSpan.TicksPerSecond;
    }

    private sealed class UsageKeyComparer : IEqualityComparer<(UsageCategory Category, string Target)>
    {
        public static readonly UsageKeyComparer Instance = new();

        public bool Equals((UsageCategory Category, string Target) x, (UsageCategory Category, string Target) y) =>
            x.Category == y.Category && string.Equals(x.Target, y.Target, StringComparison.Ordinal);

        public int GetHashCode((UsageCategory Category, string Target) obj) =>
            HashCode.Combine(obj.Category, StringComparer.Ordinal.GetHashCode(obj.Target));
    }

    private sealed class AttemptKeyComparer : IEqualityComparer<(BlockedAttemptCategory Category, string Target)>
    {
        public static readonly AttemptKeyComparer Instance = new();

        public bool Equals((BlockedAttemptCategory Category, string Target) x, (BlockedAttemptCategory Category, string Target) y) =>
            x.Category == y.Category && string.Equals(x.Target, y.Target, StringComparison.Ordinal);

        public int GetHashCode((BlockedAttemptCategory Category, string Target) obj) =>
            HashCode.Combine(obj.Category, StringComparer.Ordinal.GetHashCode(obj.Target));
    }
}
