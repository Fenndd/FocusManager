package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ElapsedWakeState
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
        assertEquals(ScheduleExpiryPlan(emptySet(), ScheduleExpiryWakeOffer(11_000L, setOf(key("earlier"))), true), planScheduleExpiry(clocks, false, at(2_000)))
        assertEquals(ScheduleExpiryPlan(setOf(key("earlier")), ScheduleExpiryWakeOffer(13_000L, setOf(key("later"))), true),
            planScheduleExpiry(clocks, false, at(11_000)))
        assertEquals(ScheduleExpiryPlan(setOf(key("earlier"), key("later")), null, true),
            planScheduleExpiry(clocks, false, at(100_000)))
    }

    @Test
    fun onlyARealSubmissionForTheSameOwnerAndDeadlineCanDisplayBestEffort() {
        val owner = key("earliest")
        val tied = key("tied")
        val later = key("later")
        val plan = planScheduleExpiry(mapOf(later to clock(20), owner to clock(10), tied to clock(10)), false, at(2_000))
        val submitted = plan.submittedWake(ElapsedWakeState.SUBMITTED_BEST_EFFORT)
        assertEquals(ScheduleExpiryWakeOffer(11_000L, setOf(owner, tied)), submitted)
        for (absent in listOf(null, ElapsedWakeState.UNKNOWN, ElapsedWakeState.UNAVAILABLE, ElapsedWakeState.NO_ELIGIBLE_DEADLINE)) {
            assertNull(plan.submittedWake(absent))
            assertEquals(ScheduleExpiryWakeStatus.NOT_CONFIRMED,
                scheduleExpiryWakeStatus(owner, true, 11_000L, plan.submittedWake(absent)))
        }
        assertEquals(ScheduleExpiryWakeStatus.BEST_EFFORT, scheduleExpiryWakeStatus(owner, true, 11_000L, submitted))
        assertEquals(ScheduleExpiryWakeStatus.BEST_EFFORT, scheduleExpiryWakeStatus(tied, true, 11_000L, submitted))
        assertEquals(ScheduleExpiryWakeStatus.NOT_CONFIRMED, scheduleExpiryWakeStatus(later, true, 21_000L, submitted))
        assertEquals(ScheduleExpiryWakeStatus.NOT_CONFIRMED,
            scheduleExpiryWakeStatus(owner.copy(sessionId = "replacement"), true, 11_000L, submitted))
        assertEquals(ScheduleExpiryWakeStatus.NOT_CONFIRMED,
            scheduleExpiryWakeStatus(owner.copy(occurrenceStartUtc = start.plusSeconds(60)), true, 11_000L, submitted))
        assertEquals(ScheduleExpiryWakeStatus.NOT_CONFIRMED, scheduleExpiryWakeStatus(owner, true, 11_001L, submitted))
        assertNull(scheduleExpiryWakeStatus(owner, false, 11_000L, submitted))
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
