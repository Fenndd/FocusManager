package com.focusmanager.android.ui.statistics

import com.focusmanager.android.statistics.AttemptCategory
import com.focusmanager.android.statistics.BlockedAttemptTotal
import com.focusmanager.android.statistics.PeriodSummary
import com.focusmanager.android.statistics.ProgressSummary
import com.focusmanager.android.statistics.SessionOutcome
import com.focusmanager.android.statistics.StatisticsCalculator
import com.focusmanager.android.statistics.StatisticsData
import com.focusmanager.android.statistics.UsageCategory
import com.focusmanager.android.statistics.UsageRecord
import com.focusmanager.android.statistics.UsageTotal
import com.focusmanager.android.statistics.UsageUnavailableReason
import java.time.LocalDate
import java.time.ZoneId

internal enum class StatisticsSpan { DAY, WEEK }

/**
 * Coverage must be supplied by an authorized reader independently of the presence of stored
 * rows. These values are currently supplied only by test fixtures; Room totals prove no coverage.
 */
internal sealed interface StatisticsCoverage {
    data object Complete : StatisticsCoverage
    data class Unavailable(val reason: UsageUnavailableReason) : StatisticsCoverage
}

internal data class StatisticsQuery(
    val selectedDate: LocalDate,
    val progressAsOf: LocalDate,
    val zone: ZoneId,
    val span: StatisticsSpan,
    val usageCoverage: Map<LocalDate, StatisticsCoverage> = emptyMap(),
    val profileDisplayNames: Map<String, String> = emptyMap(),
)

internal sealed interface UsageValue {
    data class Measured(val seconds: Long) : UsageValue
    data class Unavailable(val reasons: Set<UsageUnavailableReason>) : UsageValue
}

internal data class UsageBucket(
    val date: LocalDate,
    val value: UsageValue,
    val appRows: List<UsageTotal>,
)

internal data class UsagePeriodView(
    val startDate: LocalDate,
    val endDate: LocalDate,
    val days: List<UsageBucket>,
    val total: UsageValue,
)

internal data class UsageView(val current: UsagePeriodView, val previous: UsagePeriodView)

internal data class SessionHistoryRow(
    val completionDate: LocalDate,
    val profileName: String?,
    val plannedSeconds: Int?,
    val actualSeconds: Int,
    val outcome: SessionOutcome,
)

internal data class AttemptHistoryRow(val date: LocalDate, val attempt: BlockedAttemptTotal)

internal data class StatisticsPanels(
    val usage: UsageView,
    val sessions: List<SessionHistoryRow>,
    val attempts: List<AttemptHistoryRow>,
    val progress: ProgressSummary?,
)

/** Maps verified T107 types without reading settings, a device clock, a DB or OS permission state. */
internal object StatisticsPresentation {
    private val calculator = StatisticsCalculator
    private val emptyData = StatisticsData()

    fun panels(
        input: StatisticsData,
        query: StatisticsQuery,
        checkActive: () -> Unit = {},
    ): StatisticsPanels {
        checkActive()
        // Use the canonical boundaries without computing full-history summaries for fields
        // this screen never consumes.
        val comparison = when (query.span) {
            StatisticsSpan.DAY -> calculator.dayComparison(emptyData, query.selectedDate, query.zone)
            StatisticsSpan.WEEK -> calculator.weekComparison(emptyData, query.selectedDate, query.zone)
        }
        val visibleDates = comparison.previous.startDate..comparison.current.endDate
        val historyDates = comparison.current.startDate..comparison.current.endDate

        // Android stores application evidence only. A row is not proof of coverage. Keep the
        // bounded raw rows (in input order) for separate per-day and whole-period rounding.
        val visibleUsage = mutableListOf<UsageRecord>()
        val usageByDate = mutableMapOf<LocalDate, MutableList<UsageRecord>>()
        input.usage.forEachRetained(checkActive) { row ->
            if (row.category == UsageCategory.APP && row.date in visibleDates &&
                query.usageCoverage[row.date] == StatisticsCoverage.Complete
            ) {
                visibleUsage += row
                usageByDate.getOrPut(row.date) { mutableListOf() }.add(row)
            }
        }
        val sessionsByDate = input.sessions.indexByDate(historyDates, checkActive) { calculator.completionDate(it, query.zone) }
        val seenAttempts = hashSetOf<String>()
        val attemptsByDate = input.attempts.indexByDate(historyDates, checkActive) { attempt ->
            // The first APP observation wins across all retained dates, even if it is out of
            // this window. Dedupe before bucketing; an unsupported category cannot claim an ID.
            if (attempt.category != AttemptCategory.APP || !seenAttempts.add(attempt.eventId)) {
                null
            } else {
                attempt.attemptedAtUtc.atZone(attempt.zone?.resolve(attempt.attemptedAtUtc) ?: query.zone).toLocalDate()
            }
        }
        val history = dates(comparison.current).map { day ->
            checkActive()
            calculator.day(
                StatisticsData(sessions = sessionsByDate[day].orEmpty(), attempts = attemptsByDate[day].orEmpty()),
                day,
                query.zone,
            )
        }.toList()

        return StatisticsPanels(
            usage = UsageView(
                current = usagePeriod(visibleUsage, usageByDate, query, comparison.current, checkActive),
                previous = usagePeriod(visibleUsage, usageByDate, query, comparison.previous, checkActive),
            ),
            sessions = history.flatMap { day ->
                day.sessions.map { session ->
                    SessionHistoryRow(
                        completionDate = day.date,
                        profileName = query.profileDisplayNames[session.profileId]?.takeUnless(String::isBlank),
                        plannedSeconds = session.plannedDurationSeconds,
                        actualSeconds = session.actualDurationSeconds,
                        outcome = session.outcome,
                    )
                }
            },
            attempts = history.flatMap { day ->
                day.blockedAttempts.map { AttemptHistoryRow(day.date, it) }
            },
            progress = if (input.sessions.isEmpty()) null else {
                checkActive()
                // Keep the canonical whole-history calculator and its atomic result unchanged.
                calculator.progress(input, query.progressAsOf, query.zone)
            },
        ).also { checkActive() }
    }

    private fun usagePeriod(
        visibleUsage: List<UsageRecord>,
        usageByDate: Map<LocalDate, List<UsageRecord>>,
        query: StatisticsQuery,
        period: PeriodSummary,
        checkActive: () -> Unit,
    ): UsagePeriodView {
        val missing = linkedSetOf<UsageUnavailableReason>()
        val days = dates(period).map { date ->
            checkActive()
            when (val evidence = query.usageCoverage[date]) {
                StatisticsCoverage.Complete -> {
                    val dayData = StatisticsData(usage = usageByDate[date].orEmpty())
                    val rows = calculator.day(dayData, date, query.zone).usage
                    val total = calculator.period(dayData, date, date, query.zone).usageSeconds
                    UsageBucket(date, UsageValue.Measured(total), rows)
                }
                else -> {
                    val reason = (evidence as? StatisticsCoverage.Unavailable)?.reason
                        ?: UsageUnavailableReason.INCOMPLETE_COVERAGE
                    missing += reason
                    UsageBucket(date, UsageValue.Unavailable(setOf(reason)), emptyList())
                }
            }
        }.toList()
        // The calculator rounds after aggregating raw precision for the period. Never add
        // rounded chart values, or subtract a partial or unavailable prior period.
        checkActive()
        val total = if (missing.isEmpty()) {
            UsageValue.Measured(
                calculator.period(StatisticsData(usage = visibleUsage), period.startDate, period.endDate, query.zone)
                    .usageSeconds,
            )
        } else {
            UsageValue.Unavailable(missing.toSet())
        }
        return UsagePeriodView(period.startDate, period.endDate, days, total)
    }

    private inline fun <T> List<T>.indexByDate(
        dates: ClosedRange<LocalDate>,
        checkActive: () -> Unit,
        dateOf: (T) -> LocalDate?,
    ): Map<LocalDate, List<T>> = buildMap<LocalDate, MutableList<T>> {
        this@indexByDate.forEachRetained(checkActive) { row ->
            val date = dateOf(row)
            if (date != null && date in dates) getOrPut(date) { mutableListOf() }.add(row)
        }
    }

    // A canceled view stops scanning retained input, without a suspend or dispatch per record.
    private inline fun <T> List<T>.forEachRetained(checkActive: () -> Unit, visit: (T) -> Unit) {
        checkActive()
        var sinceCheck = 0
        for (row in this) {
            if (++sinceCheck == 256) {
                checkActive()
                sinceCheck = 0
            }
            visit(row)
        }
    }

    // Only the one-day and Monday-Sunday windows returned by T107 are projected.
    private fun dates(summary: PeriodSummary): Sequence<LocalDate> = generateSequence(summary.startDate) { date ->
        if (date == summary.endDate) null else date.plusDays(1)
    }
}
