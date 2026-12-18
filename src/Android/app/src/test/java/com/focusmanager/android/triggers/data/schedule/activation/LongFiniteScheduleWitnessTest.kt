package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek
import java.time.DayOfWeek.SUNDAY
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneId
import org.junit.Assert.*
import org.junit.Test

class LongFiniteScheduleWitnessTest {
    private val zone = ZoneId.of("Europe/Bratislava")
    private val days = DayOfWeek.values().toSet()
    private val midnight = LocalTime.MIDNIGHT
    private val windows = listOf(
        ScheduleWindow("mon-sat", days - SUNDAY, midnight, midnight, allDay = true),
        ScheduleWindow("sunday-early", setOf(SUNDAY), midnight, LocalTime.of(2, 0)),
        ScheduleWindow("sunday-late", setOf(SUNDAY), LocalTime.of(3, 0), midnight),
    )
    private val start = Instant.parse("2027-03-21T02:00:00Z")
    private val end = Instant.parse("2027-04-04T00:00:00Z")
    private fun tick(wall: Instant, elapsed: Long = 1_000L, boot: String = "current") =
        ScheduleLeaseTick(ProtectedTimeReading(elapsed, boot, WallClockReading(wall)), zone)

    @Test
    fun upcomingLongWindowIsNotSkippedAndRetainsItsExactOpening() {
        assertEquals(start, supportedScheduleOpenings(windows, tick(start.minusSeconds(1))).next)
        assertEquals(start, supportedScheduleOpenings(windows, tick(start)).open)
    }

    @Test
    fun aLongWindowAdmitsOnlyItsRemainingElapsedTailAndOnlyThisOccurrence() {
        val justBeforeClosing = end.minusSeconds(300)
        val admitted = openExactScheduleOnlyWindow(windows, start, tick(justBeforeClosing))
        assertTrue("The real spring-forward union still has a finite closing gap", admitted is ScheduleOnlyAdmission.Opened)
        val lease = (admitted as ScheduleOnlyAdmission.Opened).clock
        assertEquals(start, lease.startsAt)
        assertEquals(end, lease.endsAt)
        assertEquals(300_000L, lease.totalMillis)
        assertEquals(ScheduleLeaseProgress.Holding(301_000L - 1L, 1L),
            lease.project(tick(end.plusSeconds(5 * 86_400L), 301_000L - 1L).time))
        assertEquals(ScheduleLeaseProgress.Expired, lease.project(tick(start.minusSeconds(5), 301_000L).time))
        assertEquals(ScheduleLeaseProgress.Unavailable, lease.project(tick(end, 301_000L, "reboot").time))
        assertEquals(ScheduleOnlyAdmission.Inactive, openExactScheduleOnlyWindow(windows, start, tick(end)))
        assertEquals(ScheduleOnlyAdmission.Inactive, openExactScheduleOnlyWindow(windows, start.plusSeconds(1), tick(justBeforeClosing)))
    }
}
