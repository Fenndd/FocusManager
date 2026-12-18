package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import com.focusmanager.android.triggers.core.schedule.ScheduleOccurrence
import com.focusmanager.android.triggers.core.schedule.ScheduleSnapshot
import com.focusmanager.android.triggers.core.schedule.witnessedScheduleBounds
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import java.time.DayOfWeek
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneId

class ScheduleLeaseClockTest {
    private val zone = ZoneId.of("Europe/Bratislava")
    private val start = Instant.parse("2026-12-14T08:00:00Z")
    private val end = Instant.parse("2026-12-14T12:00:00Z")
    private val windows = listOf(ScheduleWindow(
        "window", setOf(DayOfWeek.MONDAY), LocalTime.of(9, 0), LocalTime.of(13, 0),
    ))

    @Test
    fun missedStartUsesOnlyOpenTailAndCeilsAFractionalMillisecond() {
        val wall = end.minusNanos(1)
        val occurrence = checkNotNull(ScheduleEvaluator.evaluate(windows, wall, zone).current)
        val clock = checkNotNull(FiniteScheduleLeaseClock.open(
            occurrence, ScheduleLeaseTick(read(100, wall), zone),
        ))
        assertEquals(1L, clock.totalMillis)
        assertEquals(start, clock.startsAt)
        assertEquals(ScheduleLeaseProgress.Expired, clock.project(read(101, start)))
        assertNull(ScheduleEvaluator.evaluate(windows, end, zone).current)
    }

    @Test
    fun reconstructUsesElapsedSameBootEvenAfterWallAndZoneJump() {
        val observedAt = start.plusSeconds(3_600)
        val clock = checkNotNull(FiniteScheduleLeaseClock.fromStored(
            start.toString(), end.toString(), observedAt.toString(), zone.id, "boot-1", 1_000, 2_000,
        ))
        assertEquals(
            ScheduleLeaseProgress.Holding(3_000, 10_798_000),
            clock.project(read(3_000, end.plusSeconds(86_400))),
        )
        assertEquals(ScheduleLeaseProgress.Expired, clock.project(read(10_801_000, start.minusSeconds(86_400))))
    }

    @Test
    fun rebootUnknownAndFallingElapsedDoNotConsumeOrRebase() {
        val clock = checkNotNull(FiniteScheduleLeaseClock.fromStored(
            start.toString(), end.toString(), start.toString(), zone.id, "boot-1", 1_000, 2_000,
        ))
        listOf(
            read(100_000_000, end, "boot-2"),
            read(100_000_000, end, null),
            read(null, end),
            read(1_999, end),
        ).forEach { evidence ->
            assertEquals(ScheduleLeaseProgress.Unavailable, clock.project(evidence))
        }
        assertEquals(ScheduleLeaseProgress.Holding(2_001, 14_398_999), clock.project(read(2_001, end)))
    }

    @Test
    fun malformedClockAndContinuousNeverCreateFiniteOwnership() {
        assertNull(FiniteScheduleLeaseClock.fromStored("not an instant", end.toString(), start.toString(), zone.id,
            "boot-1", 0, 0))
        assertNull(FiniteScheduleLeaseClock.fromStored(start.toString(), end.toString(), end.toString(), zone.id,
            "boot-1", 0, 0))
        assertNull(FiniteScheduleLeaseClock.fromStored(start.toString(), end.toString(), start.toString(), zone.id,
            "boot-1", 0, 14_400_000))
        val continuous = checkNotNull(ScheduleEvaluator.evaluate(
            listOf(ScheduleWindow("all", DayOfWeek.values().toSet(), LocalTime.MIN, LocalTime.MIN, allDay = true)),
            start, zone,
        ).current)
        assertNull(FiniteScheduleLeaseClock.open(continuous, ScheduleLeaseTick(read(1, start), zone)))
    }

    @Test
    fun extendedStoredFormatNeverReinterpretsLegacyOrOutsideTheBound() {
        fun stored(days: Long, elapsed: Long, format: ScheduleLeaseFormat) = FiniteScheduleLeaseClock.fromStored(
            start.toString(), start.plusSeconds(days * 86_400L).toString(), start.toString(), zone.id,
            "boot-1", elapsed, elapsed, format,
        )
        val legacy = ScheduleLeaseFormat.V1
        val extended = ScheduleLeaseFormat.EXTENDED_SCHEDULE_ONLY_V2
        assertNull(stored(8, 0, legacy))
        assertNull(stored(7, 0, extended))
        assertEquals(8 * 86_400_000L, stored(8, 0, extended)?.totalMillis)
        assertEquals(15 * 86_400_000L, stored(15, 0, extended)?.totalMillis)
        assertNull(stored(16, 0, extended))
        assertNull(stored(8, Long.MAX_VALUE - 500, extended))
    }

    @Test
    fun extendedAdmissionCannotTrustAClippedOrUnwitnessedFiniteSnapshot() {
        val longEnd = start.plusSeconds(9 * 86_400L)
        val occurrence = ScheduleOccurrence(start.toString(), start, longEnd, listOf("fixture"))
        val sample = ScheduleLeaseTick(read(1L, start), zone)
        assertNull(FiniteScheduleLeaseClock.open(occurrence, sample))
        assertNull(FiniteScheduleLeaseClock.openForScheduleOnly(ScheduleSnapshot(occurrence, null, longEnd), sample))

        val previous = start.minusSeconds(1)
        val next = longEnd.plusSeconds(1)
        assertEquals(true, witnessedScheduleBounds(start, longEnd, previous, next, previous, next))
        assertEquals(false, witnessedScheduleBounds(start, longEnd, previous, next, start, next))
        assertEquals(false, witnessedScheduleBounds(start, longEnd, previous, next, previous, longEnd))
        assertEquals(false, witnessedScheduleBounds(start, longEnd, null, next, previous, next))
        assertEquals(false, witnessedScheduleBounds(start, longEnd, previous, null, previous, next))
        assertEquals(false, witnessedScheduleBounds(start, longEnd, previous, longEnd, previous, next))
        assertEquals(false, witnessedScheduleBounds(start, longEnd, start, next, previous, next))
    }

    private fun read(elapsed: Long?, wall: Instant, boot: String? = "boot-1") =
        ProtectedTimeReading(elapsed, boot, WallClockReading(wall, trusted = true))
}
