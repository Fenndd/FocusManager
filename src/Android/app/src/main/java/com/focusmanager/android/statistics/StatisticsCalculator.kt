package com.focusmanager.android.statistics

import java.time.DayOfWeek
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.temporal.TemporalAdjusters

/** Local calculations only. Reads no clock, storage, Usage access, or platform state. */
internal object StatisticsCalculator {
    private const val QUALIFYING_SESSION_SECONDS = 15 * 60

    private val byStartAndId = compareBy(SessionRecord::startedAtUtc, SessionRecord::sessionId)

    fun day(data: StatisticsData, date: LocalDate, zone: ZoneId): DayStatistics {
        val sessions = data.sessions.filter { completionDate(it, zone) == date }.sortedWith(byStartAndId)
        val usage = data.usage.filter { it.date == date }
            .groupBy { it.category to it.target }
            .map { (key, entries) -> UsageTotal(key.first, key.second, usageSeconds(entries)) }
            .sortedWith(compareBy(UsageTotal::category, UsageTotal::target))
        val attempts = distinctAttempts(data).filter { attemptDate(it, zone) == date }
            .groupBy { it.category to it.target }
            .map { (key, entries) ->
                BlockedAttemptTotal(key.first, key.second, entries.size, entries.maxOf { it.attemptedAtUtc })
            }
            .sortedWith(compareBy(BlockedAttemptTotal::category, BlockedAttemptTotal::target))
        return DayStatistics(
            date, focusedSeconds(data.sessions, zone, date..date),
            sessions.count { it.outcome == SessionOutcome.COMPLETED },
            sessions.count { it.outcome == SessionOutcome.ENDED_EARLY },
            sessions.count { it.outcome == SessionOutcome.EMERGENCY_EXIT },
            sessions.count { it.outcome == SessionOutcome.INTERRUPTED },
            sessions.any(::isQualifying), usage, attempts, sessions,
        )
    }

    fun dayComparison(data: StatisticsData, date: LocalDate, zone: ZoneId): PeriodComparison {
        val previous = date.minusDays(1)
        return PeriodComparison(period(data, date, date, zone), period(data, previous, previous, zone))
    }

    fun weekComparison(data: StatisticsData, anyDay: LocalDate, zone: ZoneId): PeriodComparison {
        val monday = anyDay.with(TemporalAdjusters.previousOrSame(DayOfWeek.MONDAY))
        return PeriodComparison(
            period(data, monday, monday.plusDays(6), zone),
            period(data, monday.minusDays(7), monday.minusDays(1), zone),
        )
    }

    fun period(data: StatisticsData, start: LocalDate, end: LocalDate, zone: ZoneId): PeriodSummary {
        require(end >= start) { "The end date precedes the start date." }
        val range = start..end
        val sessions = data.sessions.map { it to completionDate(it, zone) }.filter { it.second in range }
        return PeriodSummary(
            start, end, focusedSeconds(data.sessions, zone, range),
            sessions.count { it.first.outcome == SessionOutcome.COMPLETED },
            sessions.count { it.first.outcome == SessionOutcome.ENDED_EARLY },
            sessions.filter { isQualifying(it.first) }.map { it.second }.toSet().size,
            usageSeconds(data.usage.filter { it.date in range }),
            distinctAttempts(data).count { attemptDate(it, zone) in range },
        )
    }

    fun progress(
        data: StatisticsData,
        asOf: LocalDate,
        zone: ZoneId,
        restDates: Set<LocalDate> = emptySet(),
    ): ProgressSummary {
        val qualifyingDays = data.sessions.filter(::isQualifying).map { completionDate(it, zone) }.toSet()
        var current = 0
        var best = 0
        val firstQualifyingDay = qualifyingDays.minOrNull()
        if (firstQualifyingDay != null && firstQualifyingDay <= asOf) {
            val changes = participationChanges(data, zone)
            val active = mutableMapOf<String, Set<DayOfWeek>>()
            var next = 0
            var cursor: LocalDate = firstQualifyingDay
            while (true) {
                val day = cursor
                while (next < changes.size && changes[next].effectiveDate <= day) {
                    val change = changes[next++]
                    val weekdays = change.weekdays
                    if (weekdays == null) active.remove(change.profileId) else active[change.profileId] = weekdays
                }
                val closed = day < asOf || data.liveProgressFloor?.let { day < it } == true
                when {
                    day in qualifyingDays -> {
                        current++
                        best = maxOf(best, current)
                    }
                    closed && day !in restDates &&
                        (active.isEmpty() || active.values.any { day.dayOfWeek !in it }) -> current = 0
                }
                // A future watermark closes a repeated date but never advances the range being read.
                if (day == asOf) break
                cursor = day.plusDays(1)
            }
        }
        return ProgressSummary(
            asOf, focusedSeconds(data.sessions, zone, null),
            data.sessions.count { it.outcome == SessionOutcome.COMPLETED },
            data.sessions.count { it.outcome == SessionOutcome.ENDED_EARLY },
            current, best,
        )
    }

    private fun participationChanges(data: StatisticsData, zone: ZoneId): List<ProfileRestSchedule> {
        val byProfile = data.restHistory.groupBy { it.profileId }
        return data.sessions.groupBy { it.profileId }.flatMap { (profileId, sessions) ->
            // Unused profiles do not participate. No contemporaneous history means no inferred rest.
            val first = sessions.minOf { completionDate(it, zone) }
            val history = byProfile[profileId].orEmpty().sortedBy { it.effectiveDate }
            val initial = history.lastOrNull { it.effectiveDate <= first }
            val weekdays = if (initial == null) emptySet() else initial.weekdays
            listOf(ProfileRestSchedule(profileId, first, weekdays)) + history.filter { it.effectiveDate > first }
        }.sortedBy { it.effectiveDate }
    }

    fun completionDate(session: SessionRecord, zone: ZoneId): LocalDate =
        elapsedEnd(session).atZone(session.zone?.resolve(session.startedAtUtc) ?: zone).toLocalDate()

    private fun elapsedEnd(session: SessionRecord): Instant =
        session.startedAtUtc.plusSeconds(session.actualDurationSeconds.toLong())

    private fun isQualifying(session: SessionRecord): Boolean =
        session.outcome == SessionOutcome.COMPLETED && session.actualDurationSeconds >= QUALIFYING_SESSION_SECONDS

    private fun attemptDate(attempt: BlockedAttemptRecord, zone: ZoneId): LocalDate =
        attempt.attemptedAtUtc.atZone(attempt.zone?.resolve(attempt.attemptedAtUtc) ?: zone).toLocalDate()

    private fun usageSeconds(records: List<UsageRecord>): Long =
        records.fold(Duration.ZERO) { total, record -> total.plus(record.elapsed) }.seconds

    private fun distinctAttempts(data: StatisticsData): List<BlockedAttemptRecord> =
        data.attempts.distinctBy { it.eventId }

    /**
     * Instants on or after a local date are not always one interval. A rollback after midnight can
     * cause the preceding date to resume until the second midnight.
     */
    private data class DateBoundary(
        val first: Instant,
        val rollback: Instant = first,
        val second: Instant = first,
    ) {
        fun elapsedAtOrAfter(start: Instant, end: Instant): Duration {
            fun elapsedAfter(boundary: Instant): Duration =
                if (boundary < end) Duration.between(maxOf(start, boundary), end) else Duration.ZERO

            val afterFirst = elapsedAfter(first)
            return if (rollback == second) afterFirst
            else afterFirst.minus(elapsedAfter(rollback)).plus(elapsedAfter(second))
        }
    }

    private fun dateBoundary(date: LocalDate, zone: ZoneId): DateBoundary {
        val midnight = date.atStartOfDay()
        val overlap = zone.rules.getTransition(midnight)
        if (overlap != null && overlap.isOverlap) {
            return DateBoundary(
                midnight.toInstant(overlap.offsetBefore), overlap.instant, midnight.toInstant(overlap.offsetAfter),
            )
        }
        // This chooses the first valid time when midnight (or even the entire date) was skipped.
        return DateBoundary(date.atStartOfDay(zone).toInstant())
    }

    private fun focusedSeconds(sessions: List<SessionRecord>, zone: ZoneId, range: ClosedRange<LocalDate>?): Long {
        val windows = mutableMapOf<ZoneId, Pair<DateBoundary, DateBoundary?>>()
        var coveredUntil = Instant.MIN
        var duration = Duration.ZERO
        for (session in sessions.filter { it.actualDurationSeconds > 0 }.sortedWith(byStartAndId)) {
            val intervalEnd = elapsedEnd(session)
            if (intervalEnd <= coveredUntil) continue
            val intervalStart = maxOf(session.startedAtUtc, coveredUntil)
            coveredUntil = intervalEnd

            // Globally assign every shared instant to its first start (then ordinal ID), BEFORE
            // clipping to a civil date. Different record zones must not then count the same instant.
            val elapsed = if (range == null) {
                Duration.between(intervalStart, intervalEnd)
            } else {
                val recorded = session.zone?.resolve(session.startedAtUtc) ?: zone
                val (first, afterLast) = windows.getOrPut(recorded) {
                    val end = if (range.endInclusive == LocalDate.MAX) null
                    else dateBoundary(range.endInclusive.plusDays(1), recorded)
                    dateBoundary(range.start, recorded) to end
                }
                first.elapsedAtOrAfter(intervalStart, intervalEnd)
                    .minus(afterLast?.elapsedAtOrAfter(intervalStart, intervalEnd) ?: Duration.ZERO)
            }
            duration = duration.plus(elapsed)
        }
        return duration.seconds // Round only the sum, not each clipped interval.
    }
}
