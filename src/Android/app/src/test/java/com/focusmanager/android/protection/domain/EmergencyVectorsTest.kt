package com.focusmanager.android.protection.domain

import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.ParameterizedRobolectricTestRunner
import org.robolectric.annotation.Config
import kotlin.math.roundToLong

@RunWith(ParameterizedRobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class EmergencyVectorsTest(private val group: String, private val index: Int) {
    @Test
    fun matchesSharedCase() {
        val case = vectors.getValue(group)[index]
        val v = case.body
        try {
            require(v.getJSONArray("requirements").length() > 0)
            val config = v.getJSONObject("emergencyExit").emergencyConfig()
            when (group) {
                "configValidation" -> assertEquals(v.getJSONArray("expectedIssues").names<EmergencyIssue>(),
                    config.validate(v.getJSONObject("protection").config()))
                "cases" -> scenario(case.id, v, config)
                else -> error("Unknown emergency group")
            }
        } catch (failure: Throwable) {
            throw AssertionError("emergency-exit / $group / ${case.id}", failure)
        }
    }

    private fun scenario(id: String, v: JSONObject, config: EmergencyConfig) {
        val clock = v.getJSONObject("clock").clock()
        val calendar = DeviceCalendar { wall: Instant -> wall.plusMillis(clock.localOffsetMillis).atOffset(ZoneOffset.UTC).toLocalDate() }
        var storage = EmergencyLedger(config, EmergencyLedgerSnapshot(v.optJSONObject("initialLedger")?.counts().orEmpty()))
        // Reopening simulated storage must not leave another session attached to stale ledger state.
        val ledger = object : EmergencyAllowance {
            override val settings get() = storage.settings
            override val stateLost get() = storage.stateLost
            override fun status(deviceDate: LocalDate) = storage.status(deviceDate)
            override fun tryCommit(sessionId: String, deviceDate: LocalDate, expectedSettings: EmergencyConfig) =
                storage.tryCommit(sessionId, deviceDate, expectedSettings)
        }
        val sessions = v.getJSONObject("sessions")
        fun open(session: String) = EmergencyExit(session, sessions.getJSONObject(session).getJSONObject("protection").config(),
            clock, calendar, ledger, v.secondsOr("freshnessSeconds", 5_000))
        val machines = sessions.keys().asSequence().associateWith(::open).toMutableMap()

        for ((i, step) in v.getJSONArray("steps").objects().withIndex()) {
            val where = "$id step $i"
            fun sessionName() = step.getString("session")
            fun machine() = machines.getValue(sessionName())
            when (step.getString("op")) {
                "request" -> machine().request()
                "confirm" -> machine().confirm()
                "cancel" -> machine().cancel()
                "report" -> machine().reportScreen(step.enum("state"))
                "burst" -> repeat(step.getInt("count")) { machine().reportScreen(step.enum("state")) }
                "heartbeats" -> step.heartbeats(clock) { machine().reportScreen(it) }
                "advance", "suspend" -> clock.advance(step.millis("seconds"))
                "setWallClock" -> clock.setWallClock(step.millis("deltaSeconds"))
                "shiftLocalOffset" -> clock.shiftDaylightSaving((step.getDouble("deltaMinutes") * 60_000).roundToLong())
                "monotonicJump" -> clock.jumpMonotonic(step.millis("deltaSeconds"))
                "restart" -> {
                    val saved = checkNotNull(machine().saveWait()).let { previous ->
                        step.saved(previous.progress)?.let { previous.copy(progress = it) }
                    }
                    val snapshot = storage.snapshot()
                    step.reboot(clock)
                    storage = EmergencyLedger(config, snapshot)
                    machines[sessionName()] = open(sessionName()).also { it.request(saved) }
                }
                "check" -> step.assertStatus(where, machine().evaluate())
                "checkLedger" -> assertEquals(where, step.getJSONObject("expectedUsesByDate").counts(), storage.snapshot().usesByDate)
                else -> error("$where: unknown emergency operation")
            }
        }
    }

    companion object {
        private val groups = linkedMapOf("configValidation" to 8, "cases" to 12)
        private val vectors by lazy { loadExact("emergency-exit", groups) }

        @JvmStatic
        @ParameterizedRobolectricTestRunner.Parameters(name = "{0}/{1}")
        fun parameters() = groups.flatMap { (name, count) -> (0 until count).map { arrayOf<Any>(name, it) } }
    }
}

private fun JSONObject.emergencyConfig() =
    EmergencyConfig(getBoolean("enabled"), getInt("maxUsesPerPeriod"), enum("period"), getInt("delayMinutes"))
private fun JSONObject.counts() = keys().asSequence().associate { key -> LocalDate.parse(key) to getInt(key) }
private fun JSONObject.assertStatus(where: String, status: EmergencyStatus) {
    assertEquals(where, enum<EmergencyState>("expectedState"), status.state)
    if (has("expectedDenialReason")) assertEquals(where, enum<EmergencyDenial>("expectedDenialReason"), status.denial)
    if (has("creditedSeconds")) assertEquals(where, millis("creditedSeconds"), status.wait.creditedMillis)
    if (has("requiredSeconds")) assertEquals(where, millis("requiredSeconds"), status.wait.requiredMillis)
    if (has("usedInPeriod")) assertEquals(where, getInt("usedInPeriod"), checkNotNull(status.allowance).usedInPeriod)
    if (has("maxUsesPerPeriod")) assertEquals(where, getInt("maxUsesPerPeriod"), checkNotNull(status.allowance).maxUsesPerPeriod)
    if (has("grant")) {
        val expected = optJSONObject("grant")?.let { grant ->
            EmergencyGrant(grant.getString("sessionId"), grant.getBoolean("releaseOtherSessionRestrictions"),
                grant.getBoolean("releaseAccountSwitchRestriction"), LocalDate.parse(grant.getString("grantedOnDeviceDate")))
        }
        assertEquals(where, expected, status.grant)
    }
    checkBool("stateLost", status.stateLost, where)
    checkBool("timeUnverified", status.timeUnverified, where)
}
