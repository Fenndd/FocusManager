package com.focusmanager.android.ui.statistics

import com.focusmanager.android.statistics.UsageUnavailableReason
import java.time.LocalDate
import java.time.ZoneId
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Test

class StatisticsRangeControlsTest {
    @Test
    fun dayAndWeekStepsUseCivilDatesAndPreserveSpan() {
        val day = StatisticsRangeSelection(date("2027-01-01"), StatisticsSpan.DAY)
        assertEquals(day.copy(date = date("2026-12-31")), day.previous())
        assertEquals(day.copy(date = date("2027-01-02")), day.next())

        val week = StatisticsRangeSelection(date("2026-03-29"), StatisticsSpan.WEEK)
        assertEquals(week.copy(date = date("2026-03-22")), week.previous())
        assertEquals(week.copy(date = date("2026-04-05")), week.next())
        assertEquals(week.date, week.copy(span = StatisticsSpan.DAY).date)
    }

    @Test
    fun validOldAndLeapDatesRemainReachableWithoutAnAgeCutoff() {
        val week = StatisticsRangeSelection(date("2026-12-17"), StatisticsSpan.WEEK)
        assertEquals(week.copy(date = date("2024-02-29")), week.jump(" 2024-02-29 "))
        assertEquals(week.copy(date = date("2020-01-03")), week.jump("2020-01-03"))
        assertEquals(week.copy(date = date("0042-01-03")), week.jump("0042-01-03"))
    }

    @Test
    fun invalidDatesDoNotProduceAnIntentAndCivilBoundariesDoNotOverflow() {
        val day = StatisticsRangeSelection(date("2026-12-17"), StatisticsSpan.DAY)
        for (invalid in listOf("", "17.12.2026", "2026-2-01", "2026-02-29", "2024-04-31", "2026-01-01Z", "0000-01-01", "10000-01-01")) {
            assertNull(invalid, day.jump(invalid))
        }
        val minimum = day.copy(date = date("0001-01-01"))
        val maximum = day.copy(date = date("9999-12-31"))
        assertNull(minimum.previous())
        assertNull(maximum.next())
        assertNull(minimum.copy(span = StatisticsSpan.WEEK).previous())
        assertNull(maximum.copy(span = StatisticsSpan.WEEK).next())
    }

    @Test
    fun controlsOnlyDescribeTheMatchingReadyWindow() {
        val selected = date("2026-12-17")
        val day = StatisticsRangeSelection(selected, StatisticsSpan.DAY)
        val week = day.copy(span = StatisticsSpan.WEEK)
        val today = emptyPeriod("2026-12-17", "2026-12-17")
        val currentWeek = emptyPeriod("2026-12-14", "2026-12-20")
        assertTrue(day.matches(today))
        assertTrue(week.matches(currentWeek))
        assertFalse(day.matches(currentWeek))
        assertFalse(week.matches(today))
        assertFalse(week.matches(emptyPeriod("2026-12-07", "2026-12-13")))
        assertFalse(week.matches(emptyPeriod("2026-12-15", "2026-12-21")))
        assertFalse(week.matches(emptyPeriod("2026-12-14", "2026-12-19")))
    }

    @Test
    fun changingViewRangeLeavesProgressZoneNamesAndCoverageIntact() {
        val now = date("2026-12-17")
        val oldDay = date("2025-01-23")
        val coverage = mapOf(now to StatisticsCoverage.Complete)
        val names = mapOf("study" to "Study fixture")
        val query = StatisticsQuery(now, now, ZoneId.of("Europe/Bratislava"), StatisticsSpan.DAY, coverage, names)
        val filtered = query.withRange(StatisticsRangeSelection(oldDay, StatisticsSpan.WEEK))

        assertEquals(oldDay, filtered.selectedDate)
        assertEquals(StatisticsSpan.WEEK, filtered.span)
        assertEquals(now, filtered.progressAsOf)
        assertSame(query.zone, filtered.zone)
        assertSame(coverage, filtered.usageCoverage)
        assertSame(names, filtered.profileDisplayNames)
        assertNull(filtered.usageCoverage[oldDay])
        assertEquals(now, query.selectedDate)
    }

    private fun date(value: String): LocalDate = LocalDate.parse(value)

    private fun emptyPeriod(start: String, end: String): UsagePeriodView = UsagePeriodView(
        date(start),
        date(end),
        emptyList(),
        UsageValue.Unavailable(setOf(UsageUnavailableReason.INCOMPLETE_COVERAGE)),
    )
}
