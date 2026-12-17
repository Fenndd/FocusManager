package com.focusmanager.android.ui.statistics

import androidx.annotation.StringRes
import com.focusmanager.android.R
import com.focusmanager.android.statistics.UsageTotal
import java.time.LocalDate

/** The chart uses the recorded period values as-is; display never re-aggregates or fills gaps. */
internal class StatisticsUsageChart(usage: UsageView) {
    // Measured days share one scale even when their independent period totals are unavailable.
    private val peak = (usage.current.days.asSequence() + usage.previous.days.asSequence())
        .mapNotNull { (it.value as? UsageValue.Measured)?.seconds }
        .maxOrNull() ?: 0L

    fun day(bucket: UsageBucket): UsageChartDay = when (val value = bucket.value) {
        is UsageValue.Measured -> UsageChartDay.Measured(
            date = bucket.date,
            seconds = value.seconds,
            fraction = if (peak == 0L) 0f else (value.seconds.toDouble() / peak).toFloat(),
            apps = bucket.appRows,
        )
        is UsageValue.Unavailable -> UsageChartDay.Unavailable(bucket.date, value.reasonLabels())
    }
}

internal sealed interface UsageChartDay {
    val date: LocalDate

    data class Measured(
        override val date: LocalDate,
        val seconds: Long,
        val fraction: Float,
        val apps: List<UsageTotal>,
    ) : UsageChartDay

    data class Unavailable(override val date: LocalDate, val labels: List<StatisticsLabel>) : UsageChartDay
}

internal fun UsageValue.Unavailable.reasonLabels(): List<StatisticsLabel> =
    reasons.sortedBy { it.ordinal }.map { it.statisticsLabel() }

/** Formatting only: the source decides duration, rounding and outcome. */
internal data class StatisticsDurationText(@StringRes val resource: Int, val parts: List<Long>)

internal fun statisticsDurationText(seconds: Long): StatisticsDurationText {
    val hours = seconds / 3600
    val minutes = (seconds / 60) % 60
    val remainder = seconds % 60
    return when {
        hours != 0L -> StatisticsDurationText(R.string.statistics_duration_hms, listOf(hours, minutes, remainder))
        minutes != 0L -> StatisticsDurationText(R.string.statistics_duration_ms, listOf(minutes, remainder))
        else -> StatisticsDurationText(R.string.statistics_duration_s, listOf(remainder))
    }
}
