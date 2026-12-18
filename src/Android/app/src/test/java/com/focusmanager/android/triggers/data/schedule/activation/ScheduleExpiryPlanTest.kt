package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import java.time.Instant
import org.junit.Assert.*
import org.junit.Test

class ScheduleExpiryPlanTest {
    private val start = Instant.parse("2026-03-16T09:00:00Z")
    private fun key(id: String) = ScheduleOnlySessionKey("profile", id, start)
    private fun clock(seconds: Long, boot: String = "current", openingElapsed: Long = 1_000) = checkNotNull(
        FiniteScheduleLeaseClock.fromStored(start.toString(), start.plusSeconds(seconds).toString(),
            start.toString(), "UTC", boot, openingElapsed, openingElapsed),
    )
    private fun at(elapsed: Long?, boot: String? = "current") =
        ProtectedTimeReading(elapsed, boot, WallClockReading(start.minusSeconds(100_000), trusted = false))

    @Test
    fun picksFirstAbsoluteElapsedExpiryAndDoesNotConvertFutureOrOldBootToExpired() {
        val clocks = mapOf(key("later") to clock(12), key("earlier") to clock(10), key("old") to clock(1, "old"))
        assertEquals(ScheduleExpiryPlan(emptySet(), 11_000L, true), planScheduleExpiry(clocks, false, at(2_000)))
        assertEquals(ScheduleExpiryPlan(setOf(key("earlier")), 13_000L, true),
            planScheduleExpiry(clocks, false, at(11_000)))
        assertEquals(ScheduleExpiryPlan(setOf(key("earlier"), key("later")), null, true),
            planScheduleExpiry(clocks, false, at(100_000)))
    }

    @Test
    fun malformedUnreadableOrOverflowCannotClaimCleanAbsenceOrCloseAnOwner() {
        val clocks = mapOf(key("one") to clock(12))
        for (tick in listOf(at(null), at(999), at(400_000, null))) {
            assertEquals(ScheduleExpiryPlan(emptySet(), null, true), planScheduleExpiry(clocks, false, tick))
        }
        assertEquals(ScheduleExpiryPlan(emptySet(), null, true),
            planScheduleExpiry(mapOf(key("overflow") to clock(1, openingElapsed = Long.MAX_VALUE-2)),
                false, at(Long.MAX_VALUE)))
        assertEquals(ScheduleExpiryPlan(emptySet(), null, true), planScheduleExpiry(emptyMap(), true, at(0)))
        assertEquals(ScheduleExpiryPlan(emptySet(), null, false), planScheduleExpiry(emptyMap(), false, at(0)))
    }
}
