package com.focusmanager.android.protection.domain

import com.focusmanager.android.triggers.ScriptedProtectedClock
import com.focusmanager.android.triggers.SharedTriggerVectorLoader
import com.focusmanager.android.triggers.VectorCase
import java.time.Instant
import java.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.ParameterizedRobolectricTestRunner
import org.robolectric.annotation.Config
import kotlin.math.roundToLong

@RunWith(ParameterizedRobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class ProtectionVectorsTest(private val group: String, private val index: Int) {
    @Test
    fun matchesSharedCase() {
        val case = vectors.getValue(group)[index]
        val v = case.body
        try {
            require(v.getJSONArray("requirements").length() > 0)
            when (group) {
                "cases" -> {
                    val level = v.enum<ProtectionLevel>("level")
                    val action = v.getString("action")
                    val actual = if (action == "startSession") ProtectionPolicy.decideStart(level, v.getBoolean("hasFiniteDeadline"))
                    else ProtectionPolicy.decide(level, named<ProtectionAction>(action))
                    assertEquals(v.getJSONObject("expected").decision(), actual)
                }
                "serviceStops" -> assertEquals(v.getJSONArray("expected").objects().map { it.decision() },
                    ProtectionPolicy.decideServiceStop(v.getJSONArray("levels").names<ProtectionLevel>()))
                "configValidation" -> assertEquals(v.getJSONArray("expectedIssues").names<ProtectionIssue>(),
                    ProtectionPolicy.validate(v.getJSONObject("protection").config()))
                "weakening" -> assertEquals(v.enum<ProtectionChange>("expected"),
                    ProtectionPolicy.compare(v.getJSONObject("before").config(), v.getJSONObject("after").config()))
                "activeEdits" -> {
                    assertEquals(v.getJSONObject("expectedDecision").decision(),
                        ProtectionPolicy.decide(v.enum("level"), ProtectionAction.EditActiveProfile))
                    assertEquals(v.enum<ProtectionChange>("expectedComparison"),
                        ProtectionPolicy.compare(v.getJSONObject("before").config(), v.getJSONObject("after").config()))
                }
                "phrases" -> {
                    val challenge = ExitChallenge.friction(FrictionConfig(0, v.getString("configured")), ScriptedProtectedClock())
                    val expected = when (val expect = v.getString("expected")) {
                        "match" -> PhraseResult.Accepted
                        else -> named<PhraseResult>(expect)
                    }
                    assertEquals(expected, challenge.submitPhrase(v.getString("entered"), v.enum("method")))
                }
                "frictionTimelines" -> runTimeline(case)
                "codeDerivation" -> {
                    val key = PasswordCode.deriveKey(v.getString("code"), v.salt(), v.getInt("iterations"), v.getInt("lengthBytes"))
                    // A failing test should not print a credential or a derived key.
                    check(key.joinToString("") { "%02x".format(it) } == v.getString("expectedHex")) { "Known-answer mismatch" }
                }
                "codeCreation" -> {
                    val actual = PasswordCode.create(v.getString("code"), v.salt(), v.getInt("iterations"))
                    check(v.getJSONObject("expectedStored").password() == actual) { "Stored-format mismatch" }
                }
                "codeVerification" -> assertEquals(v.enum<CodeVerification>("expected"),
                    PasswordCode.verify(v.getJSONObject("stored").password(), v.getString("entered")))
                "codePolicy" -> assertEquals(v.enum<CodePolicyResult>("expected"), PasswordCode.validateNewCode(v.getString("code")))
                else -> error("Unknown protection group")
            }
        } catch (failure: Throwable) {
            throw AssertionError("protection-policy / $group / ${case.id}", failure)
        }
    }

    companion object {
        private val groups = linkedMapOf("cases" to 32, "serviceStops" to 5, "configValidation" to 12,
            "weakening" to 22, "activeEdits" to 11, "phrases" to 9, "frictionTimelines" to 27,
            "codeDerivation" to 3, "codeCreation" to 2, "codeVerification" to 29, "codePolicy" to 12)
        private val vectors by lazy { loadExact("protection-policy", groups) }

        @JvmStatic
        @ParameterizedRobolectricTestRunner.Parameters(name = "{0}/{1}")
        fun parameters() = groups.flatMap { (name, count) -> (0 until count).map { arrayOf<Any>(name, it) } }
    }
}

internal fun loadExact(suite: String, groups: Map<String, Int>): Map<String, List<VectorCase>> =
    SharedTriggerVectorLoader.load("$suite.json", suite, expectedGroups = groups.keys).also { loaded ->
        assertEquals("All vectors and groups must be scheduled", groups, loaded.mapValues { it.value.size })
    }

private fun runTimeline(case: VectorCase) {
    val v = case.body
    val clock = v.getJSONObject("clock").clock()
    val spec = v.getJSONObject("challenge")
    val freshness = v.secondsOr("freshnessSeconds", 5_000)
    fun create(saved: VisibleWaitSnapshot?) = when (spec.getString("kind")) {
        "friction" -> ExitChallenge.friction(FrictionConfig(spec.getInt("waitSeconds"), spec.text("requiredPhrase")), clock, saved, freshness)
        "recovery" -> ExitChallenge.recovery(PasswordConfig(null, null, null, spec.optInt("recoveryWaitMinutes", 5)),
            spec.enum("language"), clock, saved, freshness)
        else -> error("Unknown challenge kind")
    }

    if (v.optBoolean("expectInvalid")) {
        assertThrows(IllegalArgumentException::class.java) { create(null) }
        return
    }
    var challenge = create(null)
    for ((i, step) in v.getJSONArray("steps").objects().withIndex()) {
        val where = "${case.id} step $i"
        when (step.getString("op")) {
            "advance" -> clock.advance(step.millis("seconds"))
            "setWallClock" -> clock.setWallClock(step.millis("deltaSeconds"))
            "monotonicJump" -> clock.jumpMonotonic(step.millis("deltaSeconds"))
            "report" -> challenge.reportScreen(step.enum("state"))
            "burst" -> repeat(step.getInt("count")) { challenge.reportScreen(step.enum("state")) }
            "heartbeats" -> step.heartbeats(clock) { challenge.reportScreen(it) }
            "phrase" -> assertEquals(where, step.enum<PhraseResult>("expect"),
                challenge.submitPhrase(step.getString("text"), step.enum("method")))
            "restart" -> {
                val saved = step.saved(challenge.saveProgress())
                step.reboot(clock)
                challenge = create(saved)
            }
            "cancel" -> challenge.cancel()
            "check" -> {
                val status = challenge.evaluate()
                assertEquals(where, step.millis("creditedSeconds"), status.wait.creditedMillis)
                step.checkBool("waitComplete", status.wait.isComplete, where)
                step.checkBool("complete", status.isComplete, where)
                step.checkBool("stateLost", challenge.stateLost, where)
                step.checkBool("timeUnverified", challenge.timeUnverified, where)
                step.checkBool("phraseRequired", status.phraseRequired, where)
                step.checkBool("cancelled", status.isCancelled, where)
            }
            else -> error("$where: unknown challenge operation")
        }
    }
}

internal fun JSONObject.clock() = ScriptedProtectedClock(
    text("bootId"), millis("monotonicSeconds"), Instant.parse(getString("wallClockUtc")),
).also { it.shiftDaylightSaving((optDouble("localOffsetMinutes", 0.0) * 60_000).roundToLong()) }
internal fun JSONObject.heartbeats(clock: ScriptedProtectedClock, report: (WaitScreenState) -> Unit) {
    val state = enum<WaitScreenState>("state")
    val interval = millis("intervalSeconds")
    require(interval > 0)
    var elapsed = 0L
    val until = millis("seconds")
    report(state)
    while (elapsed < until) {
        clock.advance(interval)
        report(state)
        elapsed += interval
    }
}
internal fun JSONObject.saved(previous: VisibleWaitSnapshot) = when (getString("savedState")) {
    "kept" -> previous
    "missing" -> null
    "corrupt" -> VisibleWaitSnapshot(-1)
    else -> error("Unknown saved state")
}
internal fun JSONObject.reboot(clock: ScriptedProtectedClock) {
    clock.advance(millis("downSeconds"))
    if (optBoolean("reboot")) clock.reboot(0, millis("monotonicAfterSeconds"))
}
internal fun JSONObject.millis(field: String) = (getDouble(field) * 1_000).roundToLong()
internal fun JSONObject.secondsOr(field: String, default: Long) = if (has(field)) millis(field) else default
internal fun JSONObject.text(field: String): String? = opt(field) as? String
internal fun JSONObject.checkBool(field: String, result: Boolean, where: String) {
    if (has(field)) assertEquals("$where $field", getBoolean(field), result)
}
internal inline fun <reified T : Enum<T>> named(name: String): T =
    enumValues<T>().singleOrNull { it.name.equals(name, ignoreCase = true) } ?: error("Unknown ${T::class.simpleName} vector value")
internal inline fun <reified T : Enum<T>> JSONObject.enum(field: String): T = named(getString(field))
internal inline fun <reified T : Enum<T>> JSONArray.names(): List<T> = List(length()) { named(getString(it)) }
internal fun JSONArray.objects() = List(length()) { getJSONObject(it) }
private fun JSONObject.decision() = ProtectionDecision(enum("kind"), enum("check"), enum("reason"))
private fun JSONObject.password() = PasswordConfig(text("codeHash"), text("hashAlgorithm"), text("salt"), optInt("recoveryWaitMinutes", 5))
private fun JSONObject.salt() = Base64.getDecoder().decode(getString("saltBase64"))
internal fun JSONObject.config() = ProtectionConfig(
    enum("level"),
    optJSONObject("friction")?.let { FrictionConfig(it.getInt("waitSeconds"), it.text("requiredPhrase")) },
    optJSONObject("password")?.password(),
    optJSONObject("strict")?.let { StrictConfig(it.getBoolean("uninstallProtectionConsent"), it.getBoolean("blockSystemSettings")) },
    optBoolean("windowsAccountSwitchRestriction"),
)
