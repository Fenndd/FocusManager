package com.focusmanager.android.triggers.network

import com.focusmanager.android.triggers.SharedTriggerVectorLoader
import com.focusmanager.android.triggers.VectorCase
import com.focusmanager.android.triggers.combination.millis
import com.focusmanager.android.triggers.combination.millisOrNull
import com.focusmanager.android.triggers.combination.objects
import com.focusmanager.android.triggers.combination.requireFields
import com.focusmanager.android.triggers.combination.strings
import com.focusmanager.android.triggers.combination.textOrNull
import com.focusmanager.android.triggers.combination.wire
import com.focusmanager.android.triggers.combination.wireValue
import com.focusmanager.android.triggers.core.network.NonWifiTransport
import com.focusmanager.android.triggers.core.network.WifiMatchState
import com.focusmanager.android.triggers.core.network.WifiMatcher
import com.focusmanager.android.triggers.core.network.WifiObservation
import com.focusmanager.android.triggers.core.network.WifiTriggerConfig
import com.focusmanager.android.triggers.core.network.WifiUnavailableCause
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class NetworkVectorsTest {
    @Test
    fun everyNetworkCase() {
        SharedTriggerVectorLoader.load("trigger-network.json", "trigger-network").getValue("cases")
            .forEach(::runCase)
    }

    private fun runCase(case: VectorCase) {
        val spec = case.body.getJSONObject("config")
        val config = WifiTriggerConfig(
            spec.textOrNull("ssid"),
            spec.optJSONArray("accessPointIds")?.strings().orEmpty().toSet(),
            spec.millisOrNull("graceSeconds") ?: 60_000L,
        )
        var state = WifiMatchState()
        var last: WifiObservation = WifiObservation.Unavailable(WifiUnavailableCause.OBSERVATION_LOST)
        var now = 1_000_000L
        val steps = case.body.getJSONArray("steps").objects()
        require(steps.isNotEmpty())
        for ((index, step) in steps.withIndex()) {
            val op = step.getString("op")
            val where = "${case.id} step $index ($op)"
            if (op == "advance") {
                now = Math.addExact(now, step.millis("seconds"))
                continue
            }
            when (op) {
                "observe" -> last = observation(step.getJSONObject("observation"))
                "evaluate" -> Unit
                else -> error("$where: unknown operation")
            }

            val result = WifiMatcher.evaluate(config, state, last, now)
            state = result.state
            val expect = step.getJSONObject("expect")
            expect.requireFields(where, "state", "reason", "occurrence", "graceRemainingSeconds")
            assertEquals(where, expect.getString("state"), result.activation.wire())
            assertEquals(where, expect.getString("reason"), result.reason.wire())
            assertEquals(where, expect.textOrNull("occurrence"), result.occurrenceId)
            assertEquals(where, expect.millisOrNull("graceRemainingSeconds"), result.graceRemainingMillis)
        }
    }

    private fun observation(body: JSONObject): WifiObservation = when (val kind = body.getString("kind")) {
        "connected" -> WifiObservation.Connected(body.textOrNull("ssid"), body.textOrNull("accessPointId"))
        "notConnected" -> WifiObservation.NotConnected(
            body.textOrNull("transport")?.let { wireValue<NonWifiTransport>(it) } ?: NonWifiTransport.DISCONNECTED,
        )
        "unavailable" -> WifiObservation.Unavailable(wireValue(body.getString("cause")))
        else -> error("Unknown Wi-Fi observation $kind")
    }
}
