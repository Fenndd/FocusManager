package com.focusmanager.android.triggers.schedule

import com.focusmanager.android.triggers.ScriptedProtectedClock
import com.focusmanager.android.triggers.SharedTriggerVectorLoader
import com.focusmanager.android.triggers.VectorCase
import com.focusmanager.android.triggers.combination.millis
import com.focusmanager.android.triggers.combination.millisOrNull
import com.focusmanager.android.triggers.combination.objects
import com.focusmanager.android.triggers.combination.requireFields
import com.focusmanager.android.triggers.combination.strings
import com.focusmanager.android.triggers.combination.textOrNull
import com.focusmanager.android.triggers.combination.wire
import com.focusmanager.android.triggers.core.combination.TriggerKind
import com.focusmanager.android.triggers.core.schedule.ScheduleActivationSource
import com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator
import com.focusmanager.android.triggers.core.schedule.ScheduleSnapshot
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneId
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class ScheduleVectorsTest {
    @Test
    fun everyScheduleCase() {
        SharedTriggerVectorLoader.load("trigger-schedule.json", "trigger-schedule").getValue("cases")
            .forEach(::runCase)
    }

    private fun runCase(case: VectorCase) {
        var zone = ZoneId.of(case.body.getString("zone"))
        val windows = case.body.getJSONArray("windows").objects().map(::window)
        val clock = case.body.optJSONObject("clock")?.let {
            ScriptedProtectedClock(
                it.textOrNull("bootId"), it.millis("monotonicSeconds"), Instant.parse(it.getString("wallClockUtc")),
            )
        }
        var source: ScheduleActivationSource? = null
        val steps = case.body.getJSONArray("steps").objects()
        require(steps.isNotEmpty())
        for ((index, step) in steps.withIndex()) {
            val op = step.getString("op")
            val where = "${case.id} step $index ($op)"
            when (op) {
                "query" -> checkQuery(
                    where, step.getJSONObject("expect"),
                    ScheduleEvaluator.evaluate(windows, Instant.parse(step.getString("atUtc")), zone),
                )
                "advance" -> checkNotNull(clock).advance(step.millis("seconds"))
                "setWallClock" -> checkNotNull(clock).setWallClock(step.millis("deltaSeconds"))
                "setZone" -> zone = ZoneId.of(step.getString("zone"))
                "restart" -> source = null
                "evaluate" -> {
                    val current = source ?: ScheduleActivationSource("schedule", "p1", windows, checkNotNull(clock)) { zone }
                        .also { source = it }
                    val report = current.evaluate()
                    val expect = step.getJSONObject("expect")
                    expect.requireFields(where, "state", "reason", "occurrence", "remainingSeconds", "elapsedUnverified")
                    assertEquals(where, TriggerKind.SCHEDULE, report.kind)
                    assertEquals(where, expect.getString("state"), report.state.wire())
                    assertEquals(where, expect.getString("reason"), report.reason.wire())
                    if (expect.has("occurrence")) assertEquals(where, expect.textOrNull("occurrence"), report.occurrenceId)
                    if (expect.has("remainingSeconds")) assertEquals(where, expect.millisOrNull("remainingSeconds"), report.remainingMillis)
                    if (expect.has("elapsedUnverified")) {
                        assertEquals(where, expect.getBoolean("elapsedUnverified"), current.currentRun()?.elapsedUnverified ?: false)
                    }
                }
                else -> error("$where: unknown operation")
            }
        }
    }

    private fun checkQuery(where: String, expect: JSONObject, snapshot: ScheduleSnapshot) {
        expect.requireFields(where, "open", "key", "startUtc", "endUtc", "continuous", "windowIds", "nextStartUtc", "nextTransitionUtc")
        val current = snapshot.current
        assertEquals(where, expect.getBoolean("open"), current != null)
        if (current != null) {
            if (expect.has("key")) assertEquals(where, expect.getString("key"), current.key)
            if (expect.has("startUtc")) assertEquals(where, Instant.parse(expect.getString("startUtc")), current.startUtc)
            if (expect.has("endUtc")) assertEquals(where, expect.textOrNull("endUtc")?.let(Instant::parse), current.endUtc)
            if (expect.has("continuous")) assertEquals(where, expect.getBoolean("continuous"), current.continuous)
            if (expect.has("windowIds")) assertEquals(where, expect.getJSONArray("windowIds").strings(), current.windowIds)
        }
        if (expect.has("nextStartUtc")) {
            assertEquals(where, expect.textOrNull("nextStartUtc")?.let(Instant::parse), snapshot.nextStartUtc)
        }
        if (expect.has("nextTransitionUtc")) {
            assertEquals(where, expect.textOrNull("nextTransitionUtc")?.let(Instant::parse), snapshot.nextTransitionUtc)
        }
    }

    private fun window(body: JSONObject): ScheduleWindow = ScheduleWindow(
        body.getString("id"),
        body.getJSONArray("days").strings().map { token ->
            val index = listOf("mon", "tue", "wed", "thu", "fri", "sat", "sun").indexOf(token)
            require(index >= 0) { "Unknown day $token" }
            DayOfWeek.of(index + 1)
        }.toSet(),
        LocalTime.parse(body.getString("start")),
        LocalTime.parse(body.getString("end")),
        enabled = body.optBoolean("enabled", true),
        allDay = body.optBoolean("allDay", false),
    )
}
