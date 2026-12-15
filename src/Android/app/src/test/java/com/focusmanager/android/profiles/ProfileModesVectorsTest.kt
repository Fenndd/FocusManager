package com.focusmanager.android.profiles

import com.focusmanager.android.profiles.composition.EssentialExceptions
import com.focusmanager.android.profiles.composition.ProfileCompositionEvaluator
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileRules
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

/** Executes the Android-applicable cases from the shared concrete profile-mode vectors. */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class ProfileModesVectorsTest {
    private val evaluator = ProfileCompositionEvaluator()

    @Test
    fun androidProfileModeVectors_allPass() {
        val cases = SharedProfileVectorLoader.load("profile-modes.json", "profile-modes")
        var androidCaseCount = 0

        for (vector in cases.objects()) {
            val id = vector.getString("id")
            val platforms = vector.getJSONArray("platforms").strings()
            require(platforms.isNotEmpty()) { "$id: platforms must not be empty." }
            require(platforms.all { it in KNOWN_PLATFORMS }) { "$id: unknown platform in $platforms." }
            if ("android" !in platforms) continue

            androidCaseCount++
            runCase(vector)
        }

        assertTrue("profile-modes.json must contain Android cases", androidCaseCount > 0)
    }

    private fun runCase(vector: JSONObject) {
        val caseId = vector.getString("id")
        val profiles = linkedMapOf<String, ProfileRules>()
        val activeIds = linkedSetOf<String>()
        val essentials = readEssentials(vector)

        for (profile in vector.getJSONArray("activeProfiles").objects()) {
            val rules = readProfile(caseId, profile)
            require(profiles.put(rules.profileId, rules) == null) {
                "$caseId: duplicate profile id '${rules.profileId}'."
            }
            activeIds += rules.profileId
        }

        checkAssertions(caseId, vector.getJSONArray("assertions"), profiles, activeIds, essentials)

        if (!vector.has("steps")) return
        for (step in vector.getJSONArray("steps").objects()) {
            when {
                step.has("endSession") -> {
                    val profileId = step.getString("endSession")
                    require(activeIds.remove(profileId)) { "$caseId: profile '$profileId' was not active." }
                }
                step.has("startSession") -> {
                    val profile = step.getJSONObject("startSession")
                    val rules = readProfile(caseId, profile)
                    if (!profiles.containsKey(rules.profileId)) profiles[rules.profileId] = rules
                    require(activeIds.add(rules.profileId)) { "$caseId: profile '${rules.profileId}' was already active." }
                }
                else -> throw IllegalArgumentException("$caseId: step needs endSession or startSession.")
            }
            checkAssertions(caseId, step.getJSONArray("assertions"), profiles, activeIds, essentials)
        }
    }

    private fun readProfile(caseId: String, profile: JSONObject): ProfileRules {
        if (profile.has("folders")) {
            require(profile.getJSONArray("folders").length() == 0) {
                "$caseId: Android-applicable cases cannot contain folder rules."
            }
        }

        return ProfileRules(
            profileId = profile.getString("id"),
            mode = when (val mode = profile.getString("mode")) {
                "allowlist" -> ProfileMode.ALLOWLIST
                "blocklist" -> ProfileMode.BLOCKLIST
                else -> throw IllegalArgumentException("$caseId: unknown profile mode '$mode'.")
            },
            applications = profile.readStrings("applications"),
            websites = profile.readStrings("websites"),
        )
    }

    private fun readEssentials(vector: JSONObject): EssentialExceptions {
        if (!vector.has("essentialExceptions")) return EssentialExceptions.NONE
        val essentials = vector.getJSONObject("essentialExceptions")
        return EssentialExceptions(
            protectedSystemComponents = essentials.readStrings("protectedSystemComponents").toSet(),
            enabledDefaultExceptions = essentials.readStrings("enabledDefaultExceptions").toSet(),
        )
    }

    private fun checkAssertions(
        caseId: String,
        assertions: JSONArray,
        profiles: Map<String, ProfileRules>,
        activeIds: Collection<String>,
        essentials: EssentialExceptions,
    ) {
        val activeProfiles = activeIds.map { id ->
            profiles[id] ?: throw IllegalArgumentException("$caseId: active profile '$id' has no definition.")
        }

        for (assertion in assertions.objects()) {
            if (assertion.has("query")) {
                val query = assertion.getString("query")
                require(query == "restrictsWebsites") { "$caseId: unknown query '$query'." }
                assertEquals(
                    "$caseId: $query",
                    assertion.getBoolean("expected"),
                    evaluator.restrictsWebsites(activeProfiles),
                )
                continue
            }

            val input = assertion.getString("input")
            val allowed = when (val category = assertion.getString("category")) {
                "application" -> evaluator.evaluateApplicationStart(input, activeProfiles, essentials).isAllowed
                "website" -> evaluator.evaluateSiteOpen(input, activeProfiles).isAllowed
                else -> throw IllegalArgumentException("$caseId: unsupported Android category '$category'.")
            }
            val expected = when (val value = assertion.getString("expected")) {
                "allow" -> true
                "deny" -> false
                else -> throw IllegalArgumentException("$caseId: unknown expectation '$value'.")
            }
            assertEquals("$caseId [${assertion.getString("category")}] '$input'", expected, allowed)
        }
    }

    private fun JSONObject.readStrings(name: String): List<String> =
        if (has(name) && !isNull(name)) getJSONArray(name).strings() else emptyList()

    private fun JSONArray.objects(): List<JSONObject> = List(length()) { getJSONObject(it) }

    private fun JSONArray.strings(): List<String> = List(length()) { getString(it) }

    private companion object {
        val KNOWN_PLATFORMS = setOf("windows", "linux", "android")
    }
}
