package com.focusmanager.android.triggers.schedule

import com.focusmanager.android.triggers.ScriptedProtectedClock
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.combination.ActivationState
import com.focusmanager.android.triggers.core.schedule.ScheduleActivationSource
import com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek
import java.time.Instant
import java.time.LocalDateTime
import java.time.LocalTime
import java.time.ZoneId
import org.junit.Assert.*
import org.junit.Test

class ScheduleClockSafetyTest {
    @Test
    fun halfHourGapUsesTransitionInstantNotAForwardShiftByGapLength() {
        val zone = ZoneId.of("Australia/Lord_Howe")
        val local = LocalDateTime.parse("2026-10-04T02:15")
        assertEquals(Instant.parse("2026-10-03T15:30:00Z"), ScheduleEvaluator.earliestInstant(zone, local))
    }

    @Test
    fun cannotStartFromMissingWallEvidence() {
        val source = ScheduleActivationSource(
            "schedule", "p1", windows, ProtectedClock { ProtectedTimeReading(monotonicMillis = 100_000) },
        ) { ZoneId.of("UTC") }
        assertEquals(ActivationState.UNAVAILABLE, source.evaluate().state)
        assertNull(source.currentRun())
    }

    @Test
    fun inProcessRunIgnoresTrustedWallAndLostMonotonicContinuity() {
        val clock = ScriptedProtectedClock(wallUtc = Instant.parse("2026-12-14T08:30:00Z"), wallTrusted = true)
        var zone = ZoneId.of("UTC")
        val source = ScheduleActivationSource("schedule", "p1", windows, clock) { zone }
        assertEquals(1_800_000L, source.evaluate().remainingMillis)
        clock.setWallClock(24L * 60 * 60 * 1_000)
        zone = ZoneId.of("Pacific/Auckland")
        assertEquals(1_800_000L, source.evaluate().remainingMillis)
        clock.reboot(24L * 60 * 60 * 1_000, 7_200_000L)
        assertEquals(1_800_000L, source.evaluate().remainingMillis)
        assertTrue(checkNotNull(source.currentRun()).elapsedUnverified)
        clock.advance(300_000)
        assertEquals(1_500_000L, source.evaluate().remainingMillis)
    }

    @Test
    fun positiveFractionOfAMillisecondDoesNotEndAWindowEarly() {
        val clock = ScriptedProtectedClock(wallUtc = Instant.parse("2026-12-14T08:59:59.999500Z"))
        val source = ScheduleActivationSource("schedule", "p1", windows, clock) { ZoneId.of("UTC") }
        assertEquals(1L, source.evaluate().remainingMillis)
        assertEquals(ActivationState.ACTIVE, source.evaluate().state)
        clock.advance(1)
        assertEquals(ActivationState.INACTIVE, source.evaluate().state)
    }

    private val windows = listOf(ScheduleWindow(
        "test", setOf(DayOfWeek.MONDAY), LocalTime.of(8, 0), LocalTime.of(9, 0),
    ))
}
