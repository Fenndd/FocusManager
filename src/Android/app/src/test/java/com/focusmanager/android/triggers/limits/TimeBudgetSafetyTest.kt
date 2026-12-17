package com.focusmanager.android.triggers.limits

import com.focusmanager.android.triggers.ScriptedProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.combination.ActivationEffect
import com.focusmanager.android.triggers.core.combination.ActivationState
import com.focusmanager.android.triggers.core.limits.*
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZoneOffset
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test

class TimeBudgetSafetyTest {
    @Test
    fun captureWithoutRulesAndRecreatePolicyPreserveTypedTargetHistory() = runTest {
        val app = LimitTarget(LimitTargetKind.APP, "same-fixture")
        val site = LimitTarget(LimitTargetKind.WEBSITE, app.id)
        val h = Harness()
        val first = h.clock.read()
        h.clock.advance(10_000)
        h.queue.add(UsageInterval(app, first, h.clock.read(), ZoneOffset.UTC))
        h.clock.advance(5_000)
        h.queue.add(UsageInterval(site, first, h.clock.read(), ZoneOffset.UTC))
        assertTrue(h.engine.tick(emptyList()).isEmpty())

        val appRule = TimeBudgetLimit("old", "p1", app.kind, listOf(app), 10_000)
        val siteRule = TimeBudgetLimit("web", "p1", site.kind, listOf(site), 16_000)
        val group = TimeBudgetLimit("group", "p1", LimitTargetKind.GROUP, listOf(app, site), 15_000)
        assertEquals(listOf(10_000L, 15_000L, 15_000L),
            h.engine.tick(listOf(appRule, siteRule, group)).map(TimeBudgetStatus::consumedMillis))
        assertEquals(listOf(app, site), h.engine.targetReport("group", "p1").blockedTargets)
        assertEquals(ActivationEffect.TARGET_BLOCK, h.engine.targetReport("group", "p1").effect)
        assertEquals(ActivationState.UNAVAILABLE, h.engine.targetReport("group", "other-profile").state)

        h.engine.removeLimit("old")
        assertNull(h.engine.status("old"))
        assertEquals(TimeBudgetState.EXHAUSTED, h.engine.tick(listOf(appRule.copy(id = "new"))).single().state)
        assertEquals(15_000L, h.store.usage(site, date).spans.sumOf { it.endMillis - it.startMillis })
    }

    @Test
    fun overlapReplayCannotReattributeOriginalGeometryToAnotherDate() = runTest {
        val h = Harness("2026-12-14T23:59:55Z")
        val first = h.clock.read()
        h.clock.advance(10_000)
        val last = h.clock.read()
        h.queue.add(UsageInterval(app, first, last, ZoneOffset.UTC))
        h.engine.tick(emptyList())
        // Same measurement under a different capture-zone label: the original spans keep both dates.
        h.queue.add(UsageInterval(app, first, last, ZoneId.of("Pacific/Auckland")))
        h.engine.tick(emptyList())
        assertEquals(5_000L, h.millis(app, date))
        assertEquals(5_000L, h.millis(app, date.plusDays(1)))
        h.clock.setWallClock(-60_000)
        assertEquals(5_000L, h.engine.tick(listOf(rule)).single().consumedMillis)
        assertEquals(date, h.engine.status(rule.id)?.date)
    }

    @Test
    fun failedCommitDoesNotLoseOrDoubleCountDrainedIntervals() = runTest {
        val h = Harness()
        val first = h.clock.read()
        h.clock.advance(5_000)
        val interval = UsageInterval(app, first, h.clock.read(), ZoneOffset.UTC)
        h.queue.add(interval)
        h.store.failNextCommit = true
        assertTrue(runCatching { h.engine.tick(listOf(rule)) }.exceptionOrNull() is IllegalStateException)
        assertNull(h.engine.status(rule.id))
        assertEquals(LedgerRowStatus.MISSING, h.store.usage(app, date).status)
        // Recover first with an empty port; a redelivery cannot mask lost pending coverage.
        assertEquals(5_000L, h.engine.tick(listOf(rule)).single().consumedMillis)
        h.queue.add(interval)
        assertEquals(5_000L, h.engine.tick(listOf(rule)).single().consumedMillis)
    }

    @Test
    fun unreadableUsageRemainsUnchangedAndRetriesWithoutResettingHistory() = runTest {
        val h = Harness()
        val first = h.clock.read()
        h.clock.advance(5_000)
        h.queue.add(UsageInterval(app, first, h.clock.read(), ZoneOffset.UTC))
        h.store.damageUsage(app, date, LedgerRowStatus.UNSUPPORTED_VERSION)
        assertEquals(TimeBudgetState.UNAVAILABLE, h.engine.tick(listOf(rule)).single().state)
        assertEquals(LedgerRowStatus.UNSUPPORTED_VERSION, h.store.usage(app, date).status)
        h.store.repairUsage(app, date)
        assertEquals(5_000L, h.engine.tick(listOf(rule)).single().consumedMillis)
        assertEquals(5_000L, h.engine.tick(listOf(rule)).single().consumedMillis)
    }

    @Test
    fun legacyPoolIsNotReattributedButExactCoverageCanProveExhaustion() = runTest {
        val h = Harness()
        h.store.setLegacy(rule.id, date, LegacyCounter.USAGE, 8_000)
        assertEquals(TimeBudgetState.UNAVAILABLE, h.engine.tick(listOf(rule)).single().state)
        assertTrue(h.store.usage(app, date).spans.isEmpty())
        val start = h.clock.read()
        h.clock.advance(rule.allowanceMillis)
        h.queue.add(UsageInterval(app, start, h.clock.read(), ZoneOffset.UTC))
        val now = h.engine.tick(listOf(rule)).single()
        assertEquals(TimeBudgetState.EXHAUSTED, now.state)
        assertEquals(rule.allowanceMillis, now.consumedMillis)
    }

    @Test
    fun missingWallOrRebootReadingCannotCreateMeasuredUsage() = runTest {
        val h = Harness()
        val first = h.clock.read()
        h.clock.advance(5_000)
        h.queue.add(UsageInterval(app, first.copy(wallClock = null), h.clock.read(), ZoneOffset.UTC))
        h.clock.reboot(1_000, 10_000)
        h.queue.add(UsageInterval(app, first, h.clock.read(), ZoneOffset.UTC))
        assertEquals(0L, h.engine.tick(listOf(rule)).single().consumedMillis)
        assertTrue(h.store.usage(app, date).spans.isEmpty())
    }

    @Test
    fun datelineGapDoesNotInventUsageForTheSkippedLocalDate() {
        val first = Instant.parse("2011-12-30T09:59:55Z")
        val last = first.plusSeconds(10)
        val zone = ZoneId.of("Pacific/Apia")
        val spans = UsageCoverage.attribute(UsageInterval(app,
            ProtectedTimeReading(0, "boot", WallClockReading(first)),
            ProtectedTimeReading(10_000, "boot", WallClockReading(last)),
            zone,
        ))
        assertEquals(listOf(LocalDate.parse("2011-12-29"), LocalDate.parse("2011-12-31")), spans.map(UsageSpan::date))
        assertEquals(listOf(5_000L, 5_000L), spans.map { it.endMillis - it.startMillis })
    }

    private class Harness(initial: String = "2026-12-14T08:00:00Z") {
        val clock = ScriptedProtectedClock(wallUtc = Instant.parse(initial))
        val queue = UsageQueue()
        val store = MemoryLimitLedger()
        val engine = TimeBudgetEngine(clock, { ZoneOffset.UTC }, queue, store, LimitTargetKind.entries.toSet())

        fun millis(target: LimitTarget, date: LocalDate) = store.usage(target, date).spans.sumOf { it.endMillis - it.startMillis }
    }

    private companion object {
        val date: LocalDate = LocalDate.parse("2026-12-14")
        val app = LimitTarget(LimitTargetKind.APP, "fixture.app")
        val rule = TimeBudgetLimit("fixture-limit", "p", app.kind, listOf(app), 10_000)
    }
}
