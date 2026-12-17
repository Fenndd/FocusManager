package com.focusmanager.android.triggers.limits

import com.focusmanager.android.triggers.ScriptedProtectedClock
import com.focusmanager.android.triggers.core.combination.ActivationEffect
import com.focusmanager.android.triggers.core.combination.ActivationState
import com.focusmanager.android.triggers.core.limits.*
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset
import java.util.UUID
import kotlinx.coroutines.async
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test

class LaunchAdmissionSafetyTest {
    @Test
    fun noLimitSameTimestampAttemptsAreDistinctButRedeliveryNeverRecounts() = runTest {
        val h = Harness()
        val first = h.event(1)
        val second = h.event(2)
        h.queue.add(first)
        h.queue.add(second)
        val initial = h.engine.tick(emptyList())
        assertEquals(listOf(LaunchOutcome.COUNTED, LaunchOutcome.COUNTED), initial.results.map(LaunchEventResult::outcome))
        assertTrue(initial.results.all { it.limitId == null && !it.redelivery })
        h.resetEngine()
        h.queue.add(first)
        h.queue.add(h.event(3))
        val next = h.engine.tick(listOf(rule))
        assertEquals(listOf(LaunchOutcome.COUNTED, LaunchOutcome.DENIED), next.results.map(LaunchEventResult::outcome))
        assertTrue(next.results.first().redelivery)
        assertEquals(LaunchCounts(2, 1), h.store.launches(rule.target, date).counts)
        h.engine.removeLimit(rule.id)
        val replacement = rule.copy(id = "replacement")
        assertEquals(LaunchLimitState.REACHED, h.engine.tick(listOf(replacement)).statuses.single().state)
        val report = h.engine.targetReport(replacement.id, replacement.profileId)
        assertEquals(ActivationEffect.TARGET_BLOCK, report.effect)
        assertEquals(listOf(rule.target), report.blockedTargets)
        assertEquals(ActivationState.UNAVAILABLE, h.engine.targetReport(replacement.id, "different").state)
    }

    @Test
    fun receiptIdentityCannotBeTransferredToAnotherTargetOrDate() = runTest {
        val h = Harness()
        val first = h.event(1)
        h.queue.add(first)
        h.engine.tick(emptyList())
        h.queue.add(first.copy(targetId = "other.fixture"))
        h.queue.add(first.copy(date = date.plusDays(1)))
        val changed = h.engine.tick(emptyList()).results
        assertEquals(listOf(LaunchOutcome.UNAVAILABLE, LaunchOutcome.UNAVAILABLE), changed.map(LaunchEventResult::outcome))
        assertFalse(changed.any(LaunchEventResult::redelivery))
        assertEquals(LaunchCounts(1, 0), h.store.launches(rule.target, date).counts)
        assertEquals(LedgerRowStatus.MISSING, h.store.launches(rule.target, date.plusDays(1)).status)
    }

    @Test
    fun provenDenialDoesNotWaitForStalledAdmissionOrSpendItsAllowance() = runTest {
        val h = Harness()
        val first = h.event(1)
        h.store.damageReceipt(first.eventId)
        h.queue.add(first)
        h.queue.add(h.event(2, alreadyBlocked = true))
        h.queue.add(h.event(3))
        val stalled = h.engine.tick(listOf(rule))
        assertEquals(listOf(LaunchOutcome.UNAVAILABLE, LaunchOutcome.DENIED, LaunchOutcome.UNAVAILABLE),
            stalled.results.map(LaunchEventResult::outcome))
        assertEquals(LaunchCounts(0, 1), h.store.launches(rule.target, date).counts)
        assertEquals(LaunchLimitState.UNAVAILABLE, stalled.statuses.single().state)
        h.store.repairReceipt(first.eventId)
        val restored = h.engine.tick(listOf(rule))
        assertEquals(listOf(first.eventId, h.event(3).eventId), restored.results.map { it.event.eventId })
        assertEquals(listOf(LaunchOutcome.COUNTED, LaunchOutcome.COUNTED), restored.results.map(LaunchEventResult::outcome))
        assertEquals(LaunchCounts(2, 1), h.store.launches(rule.target, date).counts)
    }

    @Test
    fun exactThresholdStillDeniesWhenLegacyAttributionIsUnknown() = runTest {
        val h = Harness()
        h.queue.add(h.event(1))
        h.queue.add(h.event(2))
        h.engine.tick(emptyList())
        h.store.setLegacy(rule.id, date, LegacyCounter.LAUNCHES, 1)
        h.queue.add(h.event(3))
        val result = h.engine.tick(listOf(rule))
        assertEquals(LaunchOutcome.DENIED, result.results.single().outcome)
        assertEquals(LaunchLimitState.REACHED, result.statuses.single().state)
        assertEquals(LaunchCounts(2, 1), h.store.launches(rule.target, date).counts)
    }

    @Test
    fun ambiguousLegacyBlocksAdmissionButNotAnExternallyVerifiedTargetDenial() = runTest {
        val h = Harness()
        h.store.setLegacy(rule.id, date, LegacyCounter.LAUNCHES, 1)
        h.queue.add(h.event(1))
        h.queue.add(h.event(2, alreadyBlocked = true))
        val result = h.engine.tick(listOf(rule))
        assertEquals(listOf(LaunchOutcome.UNAVAILABLE, LaunchOutcome.DENIED), result.results.map(LaunchEventResult::outcome))
        assertEquals(LaunchCounts(0, 1), h.store.launches(rule.target, date).counts)
        assertEquals(LaunchLimitState.UNAVAILABLE, result.statuses.single().state)
    }

    @Test
    fun validTargetBoundLegacyCountsAreNotCopiedOrDuplicatedByOverlappingRules() = runTest {
        val h = Harness()
        h.store.setAttributed(rule.target, date, LegacyLaunchRead(LedgerRowStatus.VALID, LaunchCounts(1, 0), setOf(rule.id)))
        val overlapping = rule.copy(id = "z-rule", profileId = "other", maxLaunchesPerDay = 3)
        h.queue.add(h.event(1))
        h.queue.add(h.event(2))
        val result = h.engine.tick(listOf(overlapping, rule))
        assertEquals(listOf(rule.id, rule.id), result.results.map(LaunchEventResult::limitId))
        assertEquals(listOf(LaunchOutcome.COUNTED, LaunchOutcome.DENIED), result.results.map(LaunchEventResult::outcome))
        assertEquals(LaunchCounts(1, 1), h.store.launches(rule.target, date).counts)
        assertEquals(listOf(2, 2), result.statuses.map(LaunchLimitStatus::launches))
    }

    @Test
    fun commitFailureRollsBackReceiptAndCountersTogetherThenRetriesOnce() = runTest {
        val h = Harness()
        val event = h.event(1)
        h.queue.add(event)
        h.store.failNextCommit = true
        assertTrue(runCatching { h.engine.tick(listOf(rule)) }.exceptionOrNull() is IllegalStateException)
        assertEquals(LedgerRowStatus.MISSING, h.store.receipt(event.eventId).status)
        assertEquals(LedgerRowStatus.MISSING, h.store.launches(rule.target, date).status)
        assertNull(h.engine.status(rule.id))
        assertEquals(LaunchOutcome.COUNTED, h.engine.tick(listOf(rule)).results.single().outcome)
        h.queue.add(event)
        assertTrue(h.engine.tick(listOf(rule)).results.single().redelivery)
        assertEquals(LaunchCounts(1, 0), h.store.launches(rule.target, date).counts)
    }

    @Test
    fun receiptDeduplicatesAcrossTwoHandles() = runTest {
        val h = Harness()
        val same = h.event(1)
        val otherQueue = LaunchQueue()
        val other = LaunchLimitEngine(h.clock, { ZoneOffset.UTC }, otherQueue, h.store)
        h.queue.add(same)
        otherQueue.add(same)
        val left = async { h.engine.tick(listOf(rule)) }
        val right = async { other.tick(listOf(rule)) }
        val decisions = listOf(left.await().results.single(), right.await().results.single())
        assertEquals(1, decisions.count(LaunchEventResult::redelivery))
        assertEquals(LaunchCounts(1, 0), h.store.launches(rule.target, date).counts)
    }

    @Test
    fun capturedDateNotTickZoneOwnsLateLaunch() = runTest {
        val h = Harness()
        val event = h.event(1)
        h.clock.advance(24L * 60 * 60 * 1_000)
        h.queue.add(event)
        val nextDay = h.engine.tick(listOf(rule)).statuses.single()
        assertEquals(0, nextDay.launches)
        assertEquals(date.plusDays(1), nextDay.date)
        assertEquals(LaunchCounts(1, 0), h.store.launches(rule.target, date).counts)
    }

    @Test
    fun malformedReceiptCannotCreateAdmissionOrReplayDifferentUuid() = runTest {
        val other = LaunchReceipt(UUID(1, 99), rule.target, date, LaunchOutcome.DENIED)
        val malformed = listOf(
            ReceiptRead(LedgerRowStatus.VALID),
            ReceiptRead(LedgerRowStatus.MISSING, other),
            ReceiptRead(LedgerRowStatus.VALID, other),
        )
        for (raw in malformed) {
            val h = Harness()
            val event = h.event(1)
            h.store.setReceipt(event.eventId, raw)
            h.queue.add(event)
            val unavailable = h.engine.tick(listOf(rule)).results.single()
            assertEquals(LaunchOutcome.UNAVAILABLE, unavailable.outcome)
            assertFalse(unavailable.redelivery)
            assertEquals(raw, h.store.receipt(event.eventId))
            assertEquals(LedgerRowStatus.MISSING, h.store.launches(rule.target, date).status)
            h.store.repairReceipt(event.eventId)
            assertEquals(LaunchOutcome.COUNTED, h.engine.tick(listOf(rule)).results.single().outcome)
        }
    }

    @Test
    fun missingCaptureEvidenceAndNilIdentityNeverCountAsDeliberateAdmissions() = runTest {
        val h = Harness()
        h.queue.add(h.event(1).copy(date = null))
        val noWall = h.event(2)
        h.queue.add(noWall.copy(at = noWall.at.copy(wallClock = null)))
        h.queue.add(h.event(3).copy(eventId = UUID(0, 0)))
        val check = h.engine.tick(listOf(rule))
        assertEquals(List(3) { LaunchOutcome.UNAVAILABLE }, check.results.map(LaunchEventResult::outcome))
        assertEquals(LedgerRowStatus.MISSING, h.store.launches(rule.target, date).status)
    }

    private class Harness {
        val clock = ScriptedProtectedClock(wallUtc = Instant.parse("2026-12-14T08:00:00Z"))
        val queue = LaunchQueue()
        val store = MemoryLimitLedger()
        var engine = LaunchLimitEngine(clock, { ZoneOffset.UTC }, queue, store)
            private set

        fun resetEngine() { engine = LaunchLimitEngine(clock, { ZoneOffset.UTC }, queue, store) }

        fun event(n: Long, alreadyBlocked: Boolean = false) =
            LaunchEvent(rule.targetId, LaunchEventKind.DELIBERATE_OPEN, clock.read(), UUID(1, n), date, alreadyBlocked)
    }

    private companion object {
        val date: LocalDate = LocalDate.parse("2026-12-14")
        val rule = LaunchLimit("launch-limit", "p", "fixture.app", 2)
    }
}
