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

class VisibleScheduleBoundaryTest {
    private val morning = ScheduleWindow("morning", setOf(MONDAY), LocalTime.of(9, 0), LocalTime.of(10, 0))
    private val starts = Instant.parse("2026-03-16T09:00:00Z")

    private fun tick(wall: Instant, elapsed: Long, boot: String? = "verified-boot", zone: ZoneOffset = ZoneOffset.UTC) =
        ScheduleLeaseTick(ProtectedTimeReading(elapsed, boot, WallClockReading(wall)), zone)

    @Test
    fun closedWindowUsesExactNextOpeningAndAlreadyOpenNeverQueuesTheSameStart() {
        val before = tick(starts.minusSeconds(30), 1_000)
        assertEquals(starts, supportedScheduleOpenings(listOf(morning), before).next)
        val checked = tick(starts.minusSeconds(28), 3_000)
        assertEquals(28_000L, visibleScheduleWait(before, checked, starts))
        val open = tick(starts.plusSeconds(60), 92_000)
        assertEquals(starts, supportedScheduleOpenings(listOf(morning), open).open)
        assertEquals(Instant.parse("2026-03-23T09:00:00Z"), supportedScheduleOpenings(listOf(morning), open).next)
        assertEquals(100L, visibleScheduleWait(before, tick(starts, 31_000), starts))
    }

    @Test
    fun missingEvidenceDisabledAndUnsupportedWindowsNeverStartAHintLoop() {
        val before = tick(starts.minusSeconds(30), 1_000)
        assertNull(supportedScheduleOpenings(listOf(morning.copy(enabled = false)), before).next)
        assertNull(supportedScheduleOpenings(listOf(morning), before.copy(deviceZone = null)).next)
        assertNull(supportedScheduleOpenings(listOf(morning), tick(starts, 1_000, boot = null)).next)
        val allWeek = ScheduleWindow("continuous", DayOfWeek.values().toSet(), LocalTime.MIDNIGHT, LocalTime.MIDNIGHT, allDay = true)
        assertNull(supportedScheduleOpenings(listOf(allWeek), before).next)
        assertNull(visibleScheduleWait(before, before, null))
        assertNull(visibleScheduleWait(before, tick(starts, 1_001, boot = "different"), starts))
        assertNull(visibleScheduleWait(before, before.copy(time = before.time.copy(monotonicMillis = 999)), starts))
    }

    @Test
    fun longLeadIsBoundedAndDetectedClockOrZoneChangeOnlyRequestsAFreshPlan() {
        val before = tick(starts.minusSeconds(3_600), 1_000)
        assertEquals(900_000L, visibleScheduleWait(before, before, starts))
        assertEquals(100L, visibleScheduleWait(before, tick(starts, 1_001), starts))
        assertEquals(100L, visibleScheduleWait(before, before.copy(deviceZone = ZoneOffset.ofHours(1)), starts))
        val fractional = tick(starts.minusNanos(150_100_000), 1_000)
        assertEquals(151L, visibleScheduleWait(fractional, fractional, starts))
    }

    @Test
    fun boundedReplansNeverMakeAnUnforecastCurrentOccurrenceDue() {
        val forecast = VisibleScheduleOpportunity("p", 8L, starts)
        val before = tick(starts.minusNanos(1), 1_000)
        val boundary = tick(starts, 1_001)
        assertTrue(dueVisibleScheduleOpportunities(setOf(forecast), before).isEmpty())
        assertEquals(setOf(forecast), dueVisibleScheduleOpportunities(setOf(forecast), boundary))
        assertTrue(dueVisibleScheduleOpportunities(emptySet(), boundary).isEmpty())
        assertTrue(dueVisibleScheduleOpportunities(setOf(forecast), boundary.copy(deviceZone = null)).isEmpty())
        assertNotEquals(forecast, forecast.copy(definitionRevision = 9L))
    }

    @Test
    fun authoredOrClockInvalidationCanFindADifferentNewlyOpenWindowWithoutReplayingThePreviousOne() {
        val before = VisibleScheduleOpportunity("p", 8L, starts)
        val after = VisibleScheduleOpportunity("q", 4L, starts.plusSeconds(60))
        assertEquals(setOf(after), VisibleCalendarPlan(setOf(before, after), emptySet()).newlyOpenedSince(setOf(before)))
        assertTrue(VisibleCalendarPlan(setOf(before), emptySet()).newlyOpenedSince(setOf(before)).isEmpty())
    }

    @Test
    fun openingCrossedDuringInitialPlanCanBeCarriedEvenWithNoPriorForecast() {
        val before = supportedScheduleOpenings(listOf(morning), tick(starts.minusNanos(1), 1_000))
        val after = supportedScheduleOpenings(listOf(morning), tick(starts.plusNanos(1), 1_001))
        val key = VisibleScheduleOpportunity("p", 8L, starts)
        assertNull(before.open)
        assertEquals(starts, after.open)
        val beforeOpen = emptySet<VisibleScheduleOpportunity>()
        val afterPlan = VisibleCalendarPlan(setOf(key), emptySet())
        assertEquals(setOf(key), afterPlan.newlyOpenedSince(beforeOpen))
        assertTrue(afterPlan.newlyOpenedSince(setOf(key)).isEmpty())
    }

    @Test
    fun intentReceiptFollowsExactObservedKeyNotInvalidationOrCurrentOccurrence() {
        val first = ScheduleOnlySessionKey("p", "id-1", starts)
        val later = ScheduleOnlySessionKey("p", "id-2", starts.plusSeconds(86_400L))
        val receipts = VisibleForegroundReceipts()
        assertEquals(setOf(first), receipts.unrequested(setOf(first)))
        assertEquals(setOf(first), receipts.unrequested(setOf(first))) // prior pass cancelled before sending
        receipts.recordAttempt(setOf(first))
        assertTrue(receipts.unrequested(setOf(first)).isEmpty()) // clock/definition invalidation does not repeat
        assertTrue(receipts.unrequested(emptySet()).isEmpty()) // explicit End/degraded ownership cannot request runtime
        assertEquals(setOf(later), receipts.unrequested(setOf(later)))
    }
}
