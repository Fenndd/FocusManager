package com.focusmanager.android.triggers

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerStatus
import java.time.Instant
import kotlinx.coroutines.runBlocking
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class TriggerTimerVectorsTest {
    @Test
    fun everySharedTimerCaseExecutes() = runBlocking {
        val cases = SharedTriggerVectorLoader.load("trigger-timers.json", "trigger-timers").getValue("cases")
        cases.forEach { runCase(it) }
    }

    private suspend fun runCase(case: VectorCase) {
        val initial = case.body.getJSONObject("clock")
        require(initial.has("bootId")) { "${case.id}: missing bootId" }
        val clock = ScriptedProtectedClock(
            if (initial.isNull("bootId")) null else initial.getString("bootId"),
            initial.millis("monotonicSeconds"),
            Instant.parse(initial.getString("wallClockUtc")),
            initial.optBoolean("wallClockTrusted", false),
        )
        val store = InMemoryTimerStore()
        val allReports = mutableListOf<String>()
        val tickReports = mutableListOf<String>()
        val listener = TimerExpiryListener { identity ->
            allReports += identity.timerId
            tickReports += identity.timerId
        }
        fun open() = SessionTimerEngine(clock, store, listener)
        var engine: SessionTimerEngine? = open()
        fun running() = checkNotNull(engine) { "Engine is stopped" }

        val steps = case.body.getJSONArray("steps")
        require(steps.length() > 0) { "${case.id}: no steps" }
        for (index in 0 until steps.length()) {
            val step = steps.getJSONObject(index)
            val op = step.getString("op")
            val where = "${case.id} step $index ($op)"
            try {
                when (op) {
                    "advance", "suspend" -> clock.advance(step.millis("seconds"))
                    "setWallClock" -> clock.setWallClock(step.millis("deltaSeconds"))
                    "dstShift" -> clock.shiftDaylightSaving(step.millis("deltaSeconds"))
                    "monotonicJump" -> clock.jumpMonotonic(step.millis("deltaSeconds"))
                    "setWallClockTrusted" -> clock.wallTrusted = step.getBoolean("trusted")
                    "reboot" -> {
                        clock.reboot(step.millis("downtimeSeconds"), step.millis("monotonicAfterSeconds"))
                        engine = open()
                    }
                    "stop" -> engine = null
                    "restart" -> engine = open()
                    "start" -> result(
                        where,
                        step,
                        running().start(
                            step.timer,
                            step.millis("durationSeconds"),
                            ProfileProtectionLevel.valueOf(step.getString("protection").uppercase()),
                        ),
                    )
                    "extend" -> result(
                        where,
                        step,
                        running().extend(step.timer, step.millis("seconds"), step.getBoolean("confirmed")),
                    )
                    "shorten" -> result(
                        where,
                        step,
                        running().shorten(step.timer, step.millis("seconds"), step.getBoolean("earlyExitCheckPassed")),
                    )
                    "pause" -> result(
                        where, step, running().pause(step.timer, step.getBoolean("earlyExitCheckPassed")),
                    )
                    "resume" -> result(where, step, running().resume(step.timer))
                    "remove" -> result(where, step, running().remove(step.timer))
                    "tick" -> {
                        tickReports.clear()
                        running().tick()
                        assertEquals(where, step.getJSONArray("reported").strings(), tickReports.toList())
                    }
                    "check" -> status(where, step.getJSONObject("expect"), running().status(step.timer))
                    "reportCount" -> assertEquals(where, step.getInt("expect"), allReports.count { it == step.timer })
                    "storeCorrupt" -> store.rows[step.timer] = TimerRecord.Corrupt
                    "storeNewerVersion" -> store.rows[step.timer] = TimerRecord.UnsupportedVersion
                    "storeDelete" -> store.rows.remove(step.timer)
                    else -> error("Unknown timer step $op")
                }
            } catch (failed: Exception) {
                throw AssertionError(where, failed)
            }
        }
    }

    private fun result(where: String, step: JSONObject, actual: Enum<*>) {
        assertEquals(where, step.getString("expect"), actual.wireName())
    }

    private fun status(where: String, expect: JSONObject, actual: TimerStatus) {
        val unexpected = expect.keys().asSequence().toSet() -
            setOf("status", "remainingSeconds", "elapsedUnverified", "expiryReported")
        require(unexpected.isEmpty()) { "$where: unknown expected fields $unexpected" }
        assertEquals(where, expect.getString("status"), actual.kind.wireName())
        if (expect.has("remainingSeconds")) {
            assertEquals(where, expect.millis("remainingSeconds"), actual.remainingMillis)
        }
        if (expect.has("elapsedUnverified")) {
            assertEquals(where, expect.getBoolean("elapsedUnverified"), actual.elapsedUnverified)
        }
        if (expect.has("expiryReported")) {
            assertEquals(where, expect.getBoolean("expiryReported"), actual.expiryReported)
        }
    }

    private val JSONObject.timer: String get() = getString("timer")

    private fun JSONObject.millis(field: String): Long = Math.multiplyExact(getLong(field), 1000L)

    private fun JSONArray.strings(): List<String> = List(length()) { getString(it) }

    private fun Enum<*>.wireName(): String =
        name.lowercase().split('_').reduce { word, next -> word + next.replaceFirstChar { it.uppercaseChar() } }
}
