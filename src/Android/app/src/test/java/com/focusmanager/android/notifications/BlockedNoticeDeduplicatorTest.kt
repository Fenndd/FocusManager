package com.focusmanager.android.notifications

import com.focusmanager.android.notifications.BlockedNoticeKind.APPLICATION
import com.focusmanager.android.notifications.BlockedNoticeKind.CONTENT
import com.focusmanager.android.notifications.BlockedNoticeKind.WEBSITE
import com.focusmanager.android.notifications.NoticeDecision.*
import java.util.UUID
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import org.junit.Assert.*
import org.junit.Test

class BlockedNoticeDeduplicatorTest {
    @Test
    fun firstCandidateEmitsAndRepeatsDoNotSlideTheTwoSecondWindow() {
        val gate = BlockedNoticeDeduplicator()
        val target = target(1)
        assertEquals(EMIT_CANDIDATE, gate.at(target, 0))
        assertEquals(REPEAT_SUPPRESSED, gate.at(target, 0))
        assertEquals(REPEAT_SUPPRESSED, gate.at(target, 999))
        assertEquals(REPEAT_SUPPRESSED, gate.at(target, 1_999))
        assertEquals(EMIT_CANDIDATE, gate.at(target, 2_000))
        assertEquals(REPEAT_SUPPRESSED, gate.at(target, 3_999))
        assertEquals(EMIT_CANDIDATE, gate.at(target, 4_000))
    }

    @Test
    fun sameOpaqueIdInDifferentKindsAndDifferentIdsInSameKindAreIndependent() {
        val gate = BlockedNoticeDeduplicator()
        val targets = listOf(target(1), target(2), target(1, WEBSITE), target(1, CONTENT))
        targets.forEach { assertEquals(EMIT_CANDIDATE, gate.at(it, 25)) }
        targets.reversed().forEach { assertEquals(REPEAT_SUPPRESSED, gate.at(it, 26)) }
    }

    @Test
    fun noExplicitToggleOrKnownActiveSessionProducesNoCandidateAndNoTimeMutation() {
        val gate = BlockedNoticeDeduplicator()
        val target = target(1)
        assertEquals(NOTICE_SETTING_UNAVAILABLE, gate.evaluate(target, null, true, Long.MAX_VALUE))
        assertEquals(NOT_ENABLED, gate.evaluate(target, false, true, Long.MAX_VALUE))
        assertEquals(SESSION_STATE_UNAVAILABLE, gate.evaluate(target, true, null, Long.MAX_VALUE))
        assertEquals(NO_ACTIVE_SESSION, gate.evaluate(target, true, false, Long.MAX_VALUE))
        assertEquals(EMIT_CANDIDATE, gate.at(target, 0))

        assertEquals(NOT_ENABLED, gate.evaluate(target, false, true, Long.MAX_VALUE))
        assertEquals(NO_ACTIVE_SESSION, gate.evaluate(target, true, false, Long.MAX_VALUE))
        assertEquals(NOTICE_SETTING_UNAVAILABLE, gate.evaluate(target, null, true, Long.MAX_VALUE))
        assertEquals(SESSION_STATE_UNAVAILABLE, gate.evaluate(target, true, null, Long.MAX_VALUE))
        assertEquals(REPEAT_SUPPRESSED, gate.at(target, 1))
        assertEquals(EMIT_CANDIDATE, gate.at(target, 2_000))
    }

    @Test
    fun unidentifiedAndNilTargetsAreNeverStoredOrAdmitted() {
        val gate = BlockedNoticeDeduplicator(capacity = 1)
        assertEquals(UNIDENTIFIED_TARGET, gate.evaluate(null, true, true, Long.MAX_VALUE))
        assertEquals(UNIDENTIFIED_TARGET, gate.at(target(0), Long.MAX_VALUE))
        assertEquals(EMIT_CANDIDATE, gate.at(target(1), 0))
    }

    @Test
    fun unknownNegativeOrRegressedClockDoesNotResetWindowOrAdmitANewTarget() {
        val gate = BlockedNoticeDeduplicator()
        val original = target(1)
        val different = target(2)
        assertEquals(CLOCK_UNAVAILABLE, gate.at(original, null))
        assertEquals(CLOCK_UNAVAILABLE, gate.at(original, -1))
        assertEquals(EMIT_CANDIDATE, gate.at(original, 100))
        assertEquals(REPEAT_SUPPRESSED, gate.at(original, 1_900))
        assertEquals(CLOCK_UNAVAILABLE, gate.at(different, 1_899))
        assertEquals(CLOCK_UNAVAILABLE, gate.at(original, Long.MIN_VALUE))
        assertEquals(CLOCK_UNAVAILABLE, gate.at(original, null))
        assertEquals(EMIT_CANDIDATE, gate.at(different, 1_900))
        assertEquals(REPEAT_SUPPRESSED, gate.at(original, 2_099))
        assertEquals(EMIT_CANDIDATE, gate.at(original, 2_100))
    }

    @Test
    fun upperLongBoundaryDoesNotOverflowOrOpenTheWindowEarly() {
        val gate = BlockedNoticeDeduplicator()
        val original = target(1)
        assertEquals(EMIT_CANDIDATE, gate.at(original, Long.MAX_VALUE - 2_000))
        assertEquals(REPEAT_SUPPRESSED, gate.at(original, Long.MAX_VALUE - 1))
        assertEquals(EMIT_CANDIDATE, gate.at(original, Long.MAX_VALUE))
        assertEquals(REPEAT_SUPPRESSED, gate.at(original, Long.MAX_VALUE))
        assertEquals(CLOCK_UNAVAILABLE, gate.at(target(2), 0))
    }

    @Test
    fun capacityDoesNotEvictARepeatKeyAndExpiresEachKeySeparately() {
        val gate = BlockedNoticeDeduplicator(capacity = 2)
        val one = target(1)
        val two = target(2)
        val three = target(3)
        assertEquals(EMIT_CANDIDATE, gate.at(one, 0))
        assertEquals(EMIT_CANDIDATE, gate.at(two, 100))
        assertEquals(CAPACITY_REACHED, gate.at(three, 1_999))
        assertEquals(REPEAT_SUPPRESSED, gate.at(one, 1_999))
        assertEquals(EMIT_CANDIDATE, gate.at(three, 2_000))
        assertEquals(REPEAT_SUPPRESSED, gate.at(two, 2_000))
        assertEquals(CAPACITY_REACHED, gate.at(one, 2_000))
        assertEquals(EMIT_CANDIDATE, gate.at(one, 2_100))
    }

    @Test
    fun defaultInMemoryLimitRemainsBoundedOnAManyTargetBurst() {
        val gate = BlockedNoticeDeduplicator()
        for (i in 1L..256L) assertEquals(EMIT_CANDIDATE, gate.at(target(i), 0))
        for (i in 257L..512L) assertEquals(CAPACITY_REACHED, gate.at(target(i), 0))
        assertEquals(REPEAT_SUPPRESSED, gate.at(target(256), 1_999))
        assertEquals(EMIT_CANDIDATE, gate.at(target(512), 2_000))
    }

    @Test
    fun twoConcurrentObservationsOfTheSameTargetCannotBothEmit() {
        val executor = Executors.newFixedThreadPool(2)
        try {
            val barrier = CountDownLatch(2)
            val gate = BlockedNoticeDeduplicator()
            val futures = List(2) {
                executor.submit<NoticeDecision> {
                    barrier.countDown()
                    check(barrier.await(10, TimeUnit.SECONDS))
                    gate.at(target(1), 18)
                }
            }
            val decisions = futures.map { it.get(10, TimeUnit.SECONDS) }
            assertEquals(1, decisions.count { it == EMIT_CANDIDATE })
            assertEquals(1, decisions.count { it == REPEAT_SUPPRESSED })
        } finally {
            executor.shutdownNow()
        }
    }

    @Test
    fun eachNewPureInstanceStartsWithoutPersistedTargetsOrTime() {
        val first = BlockedNoticeDeduplicator()
        val second = BlockedNoticeDeduplicator()
        assertEquals(EMIT_CANDIDATE, first.at(target(1), 500))
        assertEquals(EMIT_CANDIDATE, second.at(target(1), 0))
    }

    private fun BlockedNoticeDeduplicator.at(target: BlockedNoticeTarget, time: Long?) =
        evaluate(target, noticesEnabled = true, activeSession = true, elapsedRealtimeMs = time)

    private fun target(id: Long, kind: BlockedNoticeKind = APPLICATION) =
        BlockedNoticeTarget(kind, UUID(0, id))
}
