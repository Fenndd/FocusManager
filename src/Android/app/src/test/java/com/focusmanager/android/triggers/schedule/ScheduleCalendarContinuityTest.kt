package com.focusmanager.android.triggers.schedule

import com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.DayOfWeek
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneId

class ScheduleCalendarContinuityTest {
    private val zone = ZoneId.of("Europe/Bratislava")
    private val allDays = DayOfWeek.values().toSet()
    private val sunday = setOf(DayOfWeek.SUNDAY)
    private val midnight = LocalTime.MIDNIGHT

    @Test
    fun aSkippedWeeklyGapMergesThatOccurrenceButDoesNotEraseTheNextBoundary() {
        val windows = listOf(
            ScheduleWindow("mon-sat", allDays - sunday, midnight, midnight, allDay = true),
            ScheduleWindow("sunday-early", sunday, midnight, LocalTime.of(2, 0)),
            ScheduleWindow("sunday-late", sunday, LocalTime.of(3, 0), midnight),
            ScheduleWindow("disabled-gap", sunday, LocalTime.of(2, 0), LocalTime.of(3, 0), enabled = false),
            ScheduleWindow("invalid-equal", sunday, LocalTime.of(2, 0), LocalTime.of(2, 0)),
        )
        val occurrenceStart = Instant.parse("2027-03-21T02:00:00Z")
        val end = Instant.parse("2027-04-04T00:00:00Z")
        val next = Instant.parse("2027-04-04T01:00:00Z")
        // Europe/Bratislava skips March 28 02:00–03:00. The same occurrence straddles the jump.
        for (now in listOf("2027-03-28T00:59:59Z", "2027-03-28T01:00:00Z", "2027-04-01T10:00:00Z")) {
            val result = ScheduleEvaluator.evaluate(windows, Instant.parse(now), zone)
            val occurrence = checkNotNull(result.current)
            assertFalse(occurrence.continuous)
            assertEquals(occurrenceStart.toString(), occurrence.key)
            assertEquals(end, occurrence.endUtc)
            assertEquals(end, result.nextTransitionUtc)
            assertEquals(next, result.nextStartUtc)
        }
        val closed = ScheduleEvaluator.evaluate(windows, end, zone)
        assertNull(closed.current)
        assertEquals(next, closed.nextTransitionUtc)
        assertEquals(next.toString(), ScheduleEvaluator.evaluate(windows, next, zone).current?.key)
    }

    @Test
    fun trulyContinuousWeeklyCoverageCrossesMidnightAndWeekRollover() {
        val windows = listOf(
            ScheduleWindow("night", allDays, LocalTime.of(21, 0), LocalTime.of(9, 0)),
            ScheduleWindow("day", allDays, LocalTime.of(8, 0), LocalTime.of(21, 0)),
        )
        for (now in listOf("2027-03-28T01:00:00Z", "2027-10-31T01:00:00Z", "2027-04-04T23:00:00Z")) {
            val result = ScheduleEvaluator.evaluate(windows, Instant.parse(now), zone)
            assertTrue(checkNotNull(result.current).continuous)
            assertEquals("continuous", result.current?.key)
            assertNull(result.nextStartUtc)
            assertNull(result.nextTransitionUtc)
        }
    }

    @Test
    fun disabledAndEqualEndpointWindowsDoNotSupplyAFalseBoundary() {
        val windows = listOf(
            ScheduleWindow("disabled", allDays, midnight, midnight, enabled = false, allDay = true),
            ScheduleWindow("empty", allDays, midnight, midnight),
        )
        val result = ScheduleEvaluator.evaluate(windows, Instant.parse("2027-03-28T01:00:00Z"), zone)
        assertNull(result.current)
        assertNull(result.nextStartUtc)
        assertNull(result.nextTransitionUtc)
    }
}
