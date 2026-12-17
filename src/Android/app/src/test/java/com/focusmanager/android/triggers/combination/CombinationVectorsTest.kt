package com.focusmanager.android.triggers.combination

import com.focusmanager.android.triggers.SharedTriggerVectorLoader
import com.focusmanager.android.triggers.VectorCase
import com.focusmanager.android.triggers.core.combination.*
import kotlin.random.Random
import kotlinx.coroutines.runBlocking
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

internal sealed interface SessionCall {
    data class Start(val value: SessionStartRequest) : SessionCall
    data class End(val value: SessionEndRequest) : SessionCall
}

internal class RecordingSessionActivator : SessionActivator {
    val calls = mutableListOf<SessionCall>()
    var beforeStart: suspend (SessionStartRequest) -> Unit = {}
    var beforeEnd: suspend (SessionEndRequest) -> Unit = {}

    override suspend fun start(request: SessionStartRequest) {
        beforeStart(request)
        calls += SessionCall.Start(request)
    }

    override suspend fun end(request: SessionEndRequest) {
        beforeEnd(request)
        calls += SessionCall.End(request)
    }
}

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class CombinationVectorsTest {
    @Test
    fun everyCombinationCaseInOriginalAndReshuffledOrders() = runBlocking {
        val cases = SharedTriggerVectorLoader.load("trigger-combination.json", "trigger-combination").getValue("cases")
        for (case in cases) {
            runCase(case, "as written") { it }
            runCase(case, "reversed") { it.reversed() }
            runCase(case, "rotated") { if (it.isEmpty()) it else it.drop(1) + it.first() }
            for (seed in 1..6) {
                val random = Random(seed)
                runCase(case, "shuffle $seed") { it.shuffled(random) }
            }
        }
    }

    private suspend fun runCase(
        case: VectorCase,
        order: String,
        reorder: (List<ActivationReport>) -> List<ActivationReport>,
    ) {
        val events = RecordingSessionActivator()
        var session = 0
        val combiner = TriggerCombiner(events) { "s${++session}" }
        for (profile in case.body.getJSONArray("profiles").objects()) {
            assertEquals(ConfigurationResult.APPLIED, combiner.configure(configuration(profile.getString("id"), profile)))
        }

        val steps = case.body.getJSONArray("steps").objects()
        require(steps.isNotEmpty())
        for ((index, step) in steps.withIndex()) {
            val op = step.getString("op")
            val where = "${case.id} [$order] step $index ($op)"
            val expect = step.getJSONObject("expect")
            expect.requireFields(where, "result", "ignored", "state", "calls")
            val profile = step.optString("profile", "p1")
            events.calls.clear()
            when (op) {
                "report" -> {
                    val reports = step.getJSONArray("reports").objects().map(::report)
                    val batch = combiner.reportBatch(reorder(reports))
                    if (expect.has("ignored")) assertEquals(where, expect.getInt("ignored"), batch.ignored)
                }
                "endByUser" -> assertEquals(where, expect.getString("result"), combiner.endByUser(profile).wire())
                "configure" -> assertEquals(
                    where, expect.getString("result"), combiner.configure(configuration(profile, step)).wire(),
                )
                "restoreSession" -> assertEquals(
                    where, expect.getBoolean("result"),
                    combiner.restore(profile, step.getString("session"), wireValue(step.getString("kind"))),
                )
                else -> error("$where: unknown operation")
            }

            val calls = expect.getJSONArray("calls").objects()
            assertEquals("$where: calls ${events.calls}", calls.size, events.calls.size)
            calls.zip(events.calls).forEach { (wanted, received) -> assertCall(where, wanted, received) }
            expect.optJSONObject("state")?.let {
                val snapshot = checkNotNull(combiner.state(it.optString("profile", profile))) { "$where: no state" }
                assertState(where, it, snapshot)
            }
        }
    }

    private fun configuration(profile: String, body: JSONObject) = ProfileTriggerConfiguration(
        profile,
        body.getString("revision"),
        body.getJSONArray("sources").objects().map { SourceDescriptor(it.getString("id"), wireValue(it.getString("kind"))) },
        wireValue(body.getString("protection")),
    )

    private fun report(body: JSONObject): ActivationReport {
        val source = body.getString("source")
        val kind = body.textOrNull("kindOverride")?.let { wireValue<TriggerKind>(it) } ?: when (source) {
            "manual" -> TriggerKind.MANUAL
            "schedule" -> TriggerKind.SCHEDULE
            else -> TriggerKind.NETWORK_OR_LOCATION
        }
        return ActivationReport(
            source, kind, body.optString("profile", "p1"), wireValue(body.getString("state")),
            body.textOrNull("reason")?.let { wireValue<ActivationReason>(it) } ?: ActivationReason.UNSPECIFIED,
            body.textOrNull("occurrence"),
            body.millisOrNull("remainingSeconds"),
        )
    }

    private fun assertCall(where: String, expect: JSONObject, actual: SessionCall) {
        when (actual) {
            is SessionCall.Start -> {
                expect.requireFields(where, "call", "profile", "session", "kind", "reasons", "remainingSeconds")
                val start = actual.value
                assertEquals(where, "start", expect.getString("call"))
                assertEquals(where, expect.getString("session"), start.sessionId)
                assertEquals(where, expect.getString("kind"), start.kind.wire())
                assertEquals(where, expect.getJSONArray("reasons").strings(), start.reasons.map(SessionReason::sourceId))
                if (expect.has("profile")) assertEquals(where, expect.getString("profile"), start.profileId)
                if (expect.has("remainingSeconds")) assertEquals(where, expect.millisOrNull("remainingSeconds"), start.remainingMillis)
            }
            is SessionCall.End -> {
                expect.requireFields(where, "call", "profile", "session", "reason")
                val end = actual.value
                assertEquals(where, "end", expect.getString("call"))
                assertEquals(where, expect.getString("session"), end.sessionId)
                assertEquals(where, expect.getString("reason"), end.reason.wire())
                if (expect.has("profile")) assertEquals(where, expect.getString("profile"), end.profileId)
            }
        }
    }

    private fun assertState(where: String, expect: JSONObject, actual: ProfileActivationState) {
        expect.requireFields(where, "profile", "session", "kind", "reasons", "suppressed", "unavailable", "remainingSeconds")
        if (expect.has("session")) assertEquals(where, expect.textOrNull("session"), actual.sessionId)
        if (expect.has("kind")) assertEquals(where, expect.textOrNull("kind"), actual.kind?.wire())
        if (expect.has("remainingSeconds")) assertEquals(where, expect.millisOrNull("remainingSeconds"), actual.remainingMillis)
        if (expect.has("reasons")) assertEquals(where, expect.getJSONArray("reasons").strings(), actual.reasons.map(SessionReason::sourceId))
        if (expect.has("suppressed")) assertEquals(where, expect.getJSONArray("suppressed").strings(), actual.suppressedSources)
        if (expect.has("unavailable")) assertEquals(where, expect.getJSONArray("unavailable").strings(), actual.unavailableSources)
    }
}
