package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek
import java.time.DayOfWeek.MONDAY
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneOffset
import org.junit.Assert.*
import org.junit.Test

class ScheduleOnlyAdmissionTest {
    private val windows = listOf(ScheduleWindow("morning", setOf(MONDAY), LocalTime.of(9, 0), LocalTime.of(10, 0)))
    private val start = Instant.parse("2026-03-16T09:00:00Z")
    private val tick = ScheduleLeaseTick(
        ProtectedTimeReading(1_000L, "boot", WallClockReading(Instant.parse("2026-03-16T09:45:00Z"))),
        ZoneOffset.UTC,
    )

    @Test
    fun onlyExactCurrentFiniteOccurrenceHasAnAdmissibleRemainingDuration() {
        val open = openExactScheduleOnlyWindow(windows, start, tick) as ScheduleOnlyAdmission.Opened
        assertEquals(900_000L, open.clock.totalMillis)
        assertEquals(ScheduleOnlyAdmission.Inactive, openExactScheduleOnlyWindow(windows, start.minusSeconds(1), tick))
        assertEquals(ScheduleOnlyAdmission.Inactive, openExactScheduleOnlyWindow(windows, start, tick.copy(
            time = tick.time.copy(wallClock = WallClockReading(Instant.parse("2026-03-16T10:00:00Z"))),
        )))
        assertEquals(ScheduleOnlyAdmission.Unavailable, openExactScheduleOnlyWindow(windows, start, tick.copy(
            time = tick.time.copy(bootId = null),
        )))
        assertEquals(ScheduleOnlyAdmission.Unavailable, openExactScheduleOnlyWindow(windows, start, tick.copy(deviceZone = null)))
    }

    @Test
    fun originalBootAloneCanSupplyVerifiedExpiryAndNoLongerOpenCalendarWindowIsInert() {
        val clock = (openExactScheduleOnlyWindow(windows, start, tick) as ScheduleOnlyAdmission.Opened).clock
        val now = tick.time.copy(monotonicMillis = 901_000L, wallClock = WallClockReading(start.minusSeconds(60)))
        assertEquals(ScheduleLeaseProgress.Expired, clock.project(now))
        assertEquals(ScheduleLeaseProgress.Unavailable, clock.project(now.copy(bootId = "new-boot")))
        assertEquals(ScheduleOnlyAdmission.Inactive, openExactScheduleOnlyWindow(windows, start, tick.copy(time = now)))
        val continuous = listOf(ScheduleWindow(
            "all", DayOfWeek.values().toSet(), LocalTime.MIDNIGHT, LocalTime.MIDNIGHT, allDay = true,
        ))
        val continuousStart = checkNotNull(com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator.evaluate(
            continuous, checkNotNull(tick.time.wallClock).utc, ZoneOffset.UTC,
        ).current).startUtc
        assertEquals(ScheduleOnlyAdmission.Unavailable, openExactScheduleOnlyWindow(continuous, continuousStart, tick))
    }
}
