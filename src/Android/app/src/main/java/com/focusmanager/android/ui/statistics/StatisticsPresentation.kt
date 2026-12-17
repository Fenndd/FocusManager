package com.focusmanager.android.ui.statistics

import com.focusmanager.android.statistics.AttemptCategory
import com.focusmanager.android.statistics.BlockedAttemptTotal
import com.focusmanager.android.statistics.PeriodSummary
import com.focusmanager.android.statistics.ProgressSummary
import com.focusmanager.android.statistics.SessionOutcome
import com.focusmanager.android.statistics.StatisticsCalculator
import com.focusmanager.android.statistics.StatisticsData
import com.focusmanager.android.statistics.UsageCategory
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

    fun panels(input: StatisticsData, query: StatisticsQuery): StatisticsPanels {
        // Android's proven storage covers application usage/attempts only. Represent other
        // categories as unsupported, not as measured zero or inferred browsing/other history.
        val appData = input.copy(
            usage = input.usage.filter { it.category == UsageCategory.APP },
            attempts = input.attempts.filter { it.category == AttemptCategory.APP },
        )
        val comparison = when (query.span) {
            StatisticsSpan.DAY -> calculator.dayComparison(appData, query.selectedDate, query.zone)
            StatisticsSpan.WEEK -> calculator.weekComparison(appData, query.selectedDate, query.zone)
        }
        val summaries = dates(comparison.current).map { day -> calculator.day(appData, day, query.zone) }.toList()
        return StatisticsPanels(
            usage = UsageView(
                current = usagePeriod(appData, query, comparison.current),
                previous = usagePeriod(appData, query, comparison.previous),
            ),
            sessions = summaries.flatMap { day ->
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
            attempts = summaries.flatMap { day ->
                day.blockedAttempts.map { AttemptHistoryRow(day.date, it) }
            },
            progress = if (appData.sessions.isEmpty()) null else {
                calculator.progress(appData, query.progressAsOf, query.zone)
            },
        )
    }

    private fun usagePeriod(data: StatisticsData, query: StatisticsQuery, period: PeriodSummary): UsagePeriodView {
        val missing = linkedSetOf<UsageUnavailableReason>()
        val days = dates(period).map { date ->
            when (val evidence = query.usageCoverage[date]) {
                StatisticsCoverage.Complete -> {
                    val rows = calculator.day(data, date, query.zone).usage
                    val total = calculator.period(data, date, date, query.zone).usageSeconds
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
        val total = if (missing.isEmpty()) UsageValue.Measured(period.usageSeconds)
            else UsageValue.Unavailable(missing.toSet())
        return UsagePeriodView(period.startDate, period.endDate, days, total)
    }

    // Only the one-day and Monday-Sunday windows returned by T107 are projected.
    private fun dates(summary: PeriodSummary): Sequence<LocalDate> = generateSequence(summary.startDate) { date ->
        if (date == summary.endDate) null else date.plusDays(1)
    }
}
