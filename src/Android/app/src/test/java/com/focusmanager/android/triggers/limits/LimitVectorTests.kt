package com.focusmanager.android.triggers.limits

import com.focusmanager.android.triggers.ScriptedProtectedClock
import com.focusmanager.android.triggers.SharedTriggerVectorLoader
import com.focusmanager.android.triggers.VectorCase
import com.focusmanager.android.triggers.combination.*
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.combination.ActivationEffect
import com.focusmanager.android.triggers.core.combination.TriggerKind
import com.focusmanager.android.triggers.core.limits.*
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.util.UUID
import kotlinx.coroutines.runBlocking
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class LimitVectorTests {
    @Test
    fun allBudgetVectors() = runBlocking {
        SharedTriggerVectorLoader.load("trigger-budgets.json", "trigger-budgets").getValue("cases")
            .forEach { budget(it) }
    }

    @Test
    fun allLaunchVectors() = runBlocking {
        SharedTriggerVectorLoader.load("trigger-launches.json", "trigger-launches").getValue("cases")
            .forEach { launches(it) }
    }

    private suspend fun budget(case: VectorCase) {
        val clock = clock(case.body.getJSONObject("clock"))
        var zone = ZoneId.of(case.body.getString("zone"))
        val queue = UsageQueue()
        val store = MemoryLimitLedger()
        val supported = case.body.optJSONArray("supportedKinds")?.strings()
            ?.map { wireValue<LimitTargetKind>(it) }?.toSet() ?: LimitTargetKind.entries.toSet()
        var limits = case.body.getJSONArray("limits").objects().map(::budgetLimit)
        val known = limits.associateBy(TimeBudgetLimit::id)
        fun openEngine() = TimeBudgetEngine(clock, { zone }, queue, store, supported)
        var engine = openEngine()
        val marks = mutableMapOf<String, ProtectedTimeReading>()

        val steps = case.body.getJSONArray("steps").objects()
        require(steps.isNotEmpty())
        for ((index, step) in steps.withIndex()) {
            val op = step.getString("op")
            val where = "${case.id} step $index ($op)"
            when (op) {
                "mark" -> marks[step.getString("name")] = clock.read()
                "interval" -> {
                    val first = marks.getValue(step.getString("startMark"))
                    val last = step.textOrNull("endMark")?.let { marks.getValue(it) } ?: clock.read()
                    val id = step.getString("target")
                    val target = known.values.flatMap(TimeBudgetLimit::members).firstOrNull { it.id == id }
                        ?: LimitTarget(LimitTargetKind.APP, id)
                    queue.add(UsageInterval(target, first, last, zone))
                }
                "advance", "suspend" -> clock.advance(step.millis("seconds"))
                "setWallClock" -> clock.setWallClock(step.millis("deltaSeconds"))
                "setZone" -> zone = ZoneId.of(step.getString("zone"))
                "reboot" -> clock.reboot(step.millis("downtimeSeconds"), step.millis("monotonicAfterSeconds"))
                "restart" -> engine = openEngine()
                "tick" -> engine.tick(limits)
                "setLimit" -> limits = limits.map {
                    if (it.id == step.getString("limit")) it.copy(allowanceMillis = step.millis("allowanceSeconds")) else it
                }
                "remove" -> {
                    val removed = step.getString("limit")
                    engine.removeLimit(removed)
                    limits = limits.filterNot { it.id == removed }
                }
                "corrupt", "newerVersion" -> store.damageUsage(
                    known.getValue(step.getString("limit")).members.single(), step.date("date"), damage(op),
                )
                "check" -> checkBudget(where, step, engine, store, known)
                "stored" -> checkStoredUsage(
                    where, store, known.getValue(step.getString("limit")).members.single(), step.getJSONObject("expect"),
                )
                else -> error("$where: unknown op")
            }
        }
    }

    private suspend fun launches(case: VectorCase) {
        val clock = clock(case.body.getJSONObject("clock"))
        var zone = ZoneId.of(case.body.getString("zone"))
        val queue = LaunchQueue()
        val store = MemoryLimitLedger()
        var limits = case.body.getJSONArray("limits").objects().map {
            LaunchLimit(it.getString("id"), it.getString("profile"), it.getString("target"), it.getInt("maxLaunchesPerDay"))
        }
        fun openEngine() = LaunchLimitEngine(clock, { zone }, queue, store)
        var engine = openEngine()
        val steps = case.body.getJSONArray("steps").objects()
        require(steps.isNotEmpty())
        for ((index, step) in steps.withIndex()) {
            val op = step.getString("op")
            val where = "${case.id} step $index ($op)"
            fun target() = limits.single { it.id == step.getString("limit") }.target
            when (op) {
                "advance" -> clock.advance(step.millis("seconds"))
                "setWallClock" -> clock.setWallClock(step.millis("deltaSeconds"))
                "setZone" -> zone = ZoneId.of(step.getString("zone"))
                "reboot" -> clock.reboot(step.millis("downtimeSeconds"), step.millis("monotonicAfterSeconds"))
                "restart" -> engine = openEngine()
                "tick" -> engine.tick(limits)
                "setLimit" -> limits = limits.map {
                    if (it.id == step.getString("limit")) it.copy(maxLaunchesPerDay = step.getInt("maxLaunchesPerDay")) else it
                }
                "launch" -> {
                    val at = clock.read()
                    val kind = when (val token = step.getString("kind")) {
                        "deliberate" -> LaunchEventKind.DELIBERATE_OPEN
                        "helper" -> LaunchEventKind.HELPER_PROCESS
                        "technical" -> LaunchEventKind.TECHNICAL_RESTART
                        else -> error("$where: unknown launch kind $token")
                    }
                    val event = LaunchEvent(
                        step.getString("target"), kind, at, UUID(1, index.toLong() + 1),
                        checkNotNull(at.wallClock).utc.atZone(zone).toLocalDate(),
                    )
                    queue.add(event)
                    val result = engine.tick(limits).results.last {
                        it.event == event && it.limitId == step.getString("limit")
                    }
                    assertEquals(where, step.getString("expect"), result.outcome.wire())
                }
                "corrupt", "newerVersion" -> store.damageLaunches(target(), step.date("date"), damage(op))
                "check" -> checkLaunch(where, step, engine)
                "stored" -> checkStoredLaunch(where, store, target(), step.getJSONObject("expect"))
                else -> error("$where: unknown op")
            }
        }
    }

    private fun checkBudget(
        where: String, step: JSONObject, engine: TimeBudgetEngine, store: MemoryLimitLedger, known: Map<String, TimeBudgetLimit>,
    ) {
        val id = step.getString("limit")
        val status = checkNotNull(engine.status(id)) { "$where: no budget status" }
        val expect = step.getJSONObject("expect")
        expect.requireFields(where, "state", "consumedSeconds", "remainingSeconds", "deviceDate", "activation", "stored")
        assertEquals(where, expect.getString("state"), status.state.wire())
        if (expect.has("consumedSeconds")) assertEquals(where, expect.millis("consumedSeconds"), status.consumedMillis)
        if (expect.has("remainingSeconds")) assertEquals(where, expect.millis("remainingSeconds"), status.remainingMillis)
        if (expect.has("deviceDate")) assertEquals(where, expect.date("deviceDate"), status.date)
        if (expect.has("activation")) {
            val report = engine.targetReport(id, status.profileId)
            assertEquals(where, expect.getString("activation"), report.state.wire())
            assertEquals(where, TriggerKind.TIME_LIMIT, report.kind)
            assertEquals(where, ActivationEffect.TARGET_BLOCK, report.effect)
        }
        expect.optJSONObject("stored")?.let { checkStoredUsage(where, store, known.getValue(id).members.single(), it) }
    }

    private fun checkLaunch(where: String, step: JSONObject, engine: LaunchLimitEngine) {
        val id = step.getString("limit")
        val status = checkNotNull(engine.status(id)) { "$where: no launch status" }
        val expect = step.getJSONObject("expect")
        expect.requireFields(where, "state", "launches", "denied", "deviceDate", "activation")
        assertEquals(where, expect.getString("state"), status.state.wire())
        if (expect.has("launches")) assertEquals(where, expect.getInt("launches"), status.launches)
        if (expect.has("denied")) assertEquals(where, expect.getInt("denied"), status.denied)
        if (expect.has("deviceDate")) assertEquals(where, expect.date("deviceDate"), status.date)
        if (expect.has("activation")) {
            val report = engine.targetReport(id, status.profileId)
            assertEquals(where, expect.getString("activation"), report.state.wire())
            assertEquals(where, TriggerKind.LAUNCH_LIMIT, report.kind)
            assertEquals(where, ActivationEffect.TARGET_BLOCK, report.effect)
        }
    }

    private fun checkStoredUsage(where: String, store: MemoryLimitLedger, target: LimitTarget, expect: JSONObject) {
        expect.requireFields(where, "date", "status", "seconds")
        val row = store.usage(target, expect.date("date"))
        assertEquals(where, expect.getString("status"), row.status.wire())
        if (expect.has("seconds")) assertEquals(where, expect.millis("seconds"), row.spans.sumOf { it.endMillis - it.startMillis })
    }

    private fun checkStoredLaunch(where: String, store: MemoryLimitLedger, target: LimitTarget, expect: JSONObject) {
        expect.requireFields(where, "date", "status", "counter", "value")
        val row = store.launches(target, expect.date("date"))
        assertEquals(where, expect.getString("status"), row.status.wire())
        if (expect.has("value")) {
            val value = when (val counter = expect.getString("counter")) {
                "launches" -> row.counts.launches
                "deniedAttempts" -> row.counts.denied
                else -> error("$where: unexpected counter $counter")
            }
            assertEquals(where, expect.getLong("value"), value)
        }
    }

    private fun JSONObject.date(key: String) = LocalDate.parse(getString(key))

    private fun damage(op: String) = if (op == "corrupt") LedgerRowStatus.CORRUPT else LedgerRowStatus.UNSUPPORTED_VERSION

    private fun clock(body: JSONObject) = ScriptedProtectedClock(
        body.textOrNull("bootId"), body.millis("monotonicSeconds"), Instant.parse(body.getString("wallClockUtc")),
    )

    private fun budgetLimit(body: JSONObject): TimeBudgetLimit {
        val kind = wireValue<LimitTargetKind>(body.getString("kind"))
        val members = body.getJSONArray("targets").strings().map {
            LimitTarget(if (kind == LimitTargetKind.WEBSITE) kind else LimitTargetKind.APP, it)
        }
        return TimeBudgetLimit(body.getString("id"), body.getString("profile"), kind, members, body.millis("allowanceSeconds"))
    }
}
