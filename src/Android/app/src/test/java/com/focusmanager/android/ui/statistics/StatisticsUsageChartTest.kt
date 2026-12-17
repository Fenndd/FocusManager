package com.focusmanager.android.ui.statistics

import com.focusmanager.android.R
import com.focusmanager.android.statistics.UsageCategory
import com.focusmanager.android.statistics.UsageTotal
import com.focusmanager.android.statistics.UsageUnavailableReason
import java.time.LocalDate
import org.junit.Assert.assertEquals
import org.junit.Test

class StatisticsUsageChartTest {
    private val date = LocalDate.of(2026, 9, 17)
    private val syntheticApp = UsageTotal(UsageCategory.APP, "example.synthetic", 60L)

    @Test
    fun currentAndPreviousUseSharedScaleWithoutReplacingTheMeasuredDuration() {
        val current = UsageBucket(date, UsageValue.Measured(60), listOf(syntheticApp))
        val previous = UsageBucket(date.minusDays(1), UsageValue.Measured(120), emptyList())
        val chart = StatisticsUsageChart(UsageView(period(current), period(previous)))

        assertEquals(UsageChartDay.Measured(date, 60, 0.5f, listOf(syntheticApp)), chart.day(current))
        assertEquals(UsageChartDay.Measured(previous.date, 120, 1f, emptyList()), chart.day(previous))
    }

    @Test
    fun measurementGapIsNotAZeroBarAndNeverDisplaysAnAppRow() {
        val zero = UsageBucket(date, UsageValue.Measured(0), emptyList())
        val reasons = setOf(UsageUnavailableReason.ACCESS_REVOKED, UsageUnavailableReason.INCOMPLETE_COVERAGE)
        val missing = UsageBucket(date.minusDays(1), UsageValue.Unavailable(reasons), listOf(syntheticApp))
        val chart = StatisticsUsageChart(UsageView(period(zero), period(missing)))

        assertEquals(UsageChartDay.Measured(date, 0, 0f, emptyList()), chart.day(zero))
        assertEquals(
            UsageChartDay.Unavailable(missing.date, listOf(StatisticsLabel.USAGE_ACCESS_REVOKED, StatisticsLabel.USAGE_INCOMPLETE)),
            chart.day(missing),
        )
    }

    @Test
    fun missingDaysDoNotRescaleACompleteDayOrCreateAnInferredPeriodTotal() {
        val measured = UsageBucket(date, UsageValue.Measured(60), listOf(syntheticApp))
        val denied = UsageValue.Unavailable(setOf(UsageUnavailableReason.ACCESS_DENIED))
        val missing = UsageBucket(date.plusDays(1), denied, emptyList())
        val partial = UsagePeriodView(date, missing.date, listOf(measured, missing), denied)
        val earlier = UsageBucket(date.minusDays(1), UsageValue.Measured(120), emptyList())
        val usage = UsageView(partial, period(earlier))
        val chart = StatisticsUsageChart(usage)

        assertEquals(0.5f, (chart.day(measured) as UsageChartDay.Measured).fraction, 0f)
        assertEquals(listOf(StatisticsLabel.USAGE_ACCESS_DENIED), (chart.day(missing) as UsageChartDay.Unavailable).labels)
        assertEquals(denied, usage.current.total)
        assertEquals(UsageValue.Measured(120), usage.previous.total)
    }

    @Test
    fun formattingKeepsAllElapsedPartsWithoutRoundingOrIntTruncation() {
        assertEquals(StatisticsDurationText(R.string.statistics_duration_s, listOf(0L)), statisticsDurationText(0L))
        assertEquals(StatisticsDurationText(R.string.statistics_duration_s, listOf(59L)), statisticsDurationText(59L))
        assertEquals(StatisticsDurationText(R.string.statistics_duration_ms, listOf(1L, 1L)), statisticsDurationText(61L))
        assertEquals(
            StatisticsDurationText(R.string.statistics_duration_hms, listOf(1L, 0L, 1L)),
            statisticsDurationText(3601L),
        )
        assertEquals(Long.MAX_VALUE / 3600, statisticsDurationText(Long.MAX_VALUE).parts.first())
    }

    private fun period(day: UsageBucket) = UsagePeriodView(day.date, day.date, listOf(day), day.value)
}
