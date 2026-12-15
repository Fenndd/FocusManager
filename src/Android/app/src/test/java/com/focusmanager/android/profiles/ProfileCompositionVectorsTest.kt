package com.focusmanager.android.profiles

import com.focusmanager.android.profiles.composition.ActiveProfileEditGuard
import com.focusmanager.android.profiles.composition.EssentialExceptions
import com.focusmanager.android.profiles.composition.ProfileCompositionEvaluator
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileMutation
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.composition.ProfileRules
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

/** Executes every abstract composition and edit-guard case directly from the shared vector file. */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class ProfileCompositionVectorsTest {
    private val evaluator = ProfileCompositionEvaluator()

    @Test
    fun profileCompositionVectors_allPass() {
        val cases = SharedProfileVectorLoader.load("profile-composition.json", "profile-composition")
        assertTrue("profile-composition.json must contain cases", cases.length() > 0)
        for (case in cases.objects()) {
            runCase(case)
        }
    }

    @Test
    fun unknownCaseKindFails() {
        val case = JSONObject(
            """{"id":"unknown","kind":"evaluate-all","category":"website","activeProfiles":[],"assertions":[]}""",
        )
        assertThrowsInvalidVector { runCase(case) }
    }

    private fun runCase(vector: JSONObject) {
        val id = vector.getString("id")
        val kind = vector.getString("kind")
        if (kind !in KNOWN_KINDS) {
            throw IllegalArgumentException("Case '$id' has unknown kind '$kind'.")
        }

        val profileProperty = if (kind.startsWith("transition")) "initialActiveProfiles" else "activeProfiles"
        val inputProfiles = vector.getJSONArray(profileProperty).objects()
        for (levels in protectionVariants(inputProfiles)) {
            val profiles = linkedMapOf<String, VectorProfileState>()
            val activeIds = linkedSetOf<String>()
            val category = vector.optStringOrNull("category")

            for (profile in inputProfiles) {
                val state = readProfile(profile, category, levels.getValue(profile.getString("id")))
                require(profiles.put(state.rules.profileId, state) == null) {
                    "$id: duplicate profile id '${state.rules.profileId}'."
                }
                activeIds += state.rules.profileId
            }

            when (kind) {
                "evaluate" -> checkAssertions(id, vector.getJSONArray("assertions"), category, profiles, activeIds)
                "evaluate-multi-category" -> checkAssertions(id, vector.getJSONArray("assertions"), null, profiles, activeIds)
                "transition" -> {
                    checkAssertions(id, vector.getJSONArray("beforeAssertions"), category, profiles, activeIds)
                    applyAction(id, vector.getJSONObject("action"), category, profiles, activeIds)
                    checkAssertions(id, vector.getJSONArray("afterAssertions"), category, profiles, activeIds)
                }
                "transition-sequence" -> {
                    checkAssertions(id, vector.getJSONArray("beforeAssertions"), category, profiles, activeIds)
                    for (step in vector.getJSONArray("steps").objects()) {
                        applyAction(id, step.getJSONObject("action"), category, profiles, activeIds)
                        checkAssertions(id, step.getJSONArray("afterAssertions"), category, profiles, activeIds)
                    }
                }
            }
        }
    }

    private fun protectionVariants(profiles: List<JSONObject>): List<Map<String, ProfileProtectionLevel>> {
        val parameterized = profiles.filter { it.has("protectionLevels") }
        require(parameterized.size <= 1) { "At most one profile per case may list protectionLevels." }

        val candidateLevels = if (parameterized.isEmpty()) {
            listOf(null)
        } else {
            parameterized.single().getJSONArray("protectionLevels").strings().map(::parseProtectionLevel)
        }

        return candidateLevels.map { candidate ->
            profiles.associate { profile ->
                val id = profile.getString("id")
                val level = if (profile.has("protectionLevels")) {
                    requireNotNull(candidate)
                } else if (profile.has("protectionLevel")) {
                    parseProtectionLevel(profile.getString("protectionLevel"))
                } else {
                    ProfileProtectionLevel.NORMAL
                }
                id to level
            }
        }
    }

    private fun parseProtectionLevel(value: String): ProfileProtectionLevel = when (value) {
        "normal" -> ProfileProtectionLevel.NORMAL
        "friction" -> ProfileProtectionLevel.FRICTION
        "password" -> ProfileProtectionLevel.PASSWORD
        "strict" -> ProfileProtectionLevel.STRICT
        else -> throw IllegalArgumentException("Unknown protection level '$value'.")
    }

    private fun readProfile(
        profile: JSONObject,
        caseCategory: String?,
        protectionLevel: ProfileProtectionLevel,
    ): VectorProfileState {
        val rules = ProfileRules(
            profileId = profile.getString("id"),
            mode = when (val mode = profile.getString("mode")) {
                "allowlist" -> ProfileMode.ALLOWLIST
                "blocklist" -> ProfileMode.BLOCKLIST
                else -> throw IllegalArgumentException("Unknown profile mode '$mode'.")
            },
        )
        var result = rules

        if (profile.has("items")) {
            val category = caseCategory ?: throw IllegalArgumentException("A profile with items needs a case category.")
            result = withItems(result, category, profile.getJSONArray("items").strings())
        }
        if (profile.has("categories")) {
            val categories = profile.getJSONObject("categories")
            val keys = categories.keys()
            while (keys.hasNext()) {
                val category = keys.next()
                result = withItems(result, category, categories.getJSONArray(category).strings())
            }
        }

        return VectorProfileState(result, protectionLevel)
    }

    private fun withItems(rules: ProfileRules, category: String, items: List<String>): ProfileRules = when (category) {
        "app" -> rules.copy(applications = items)
        "website" -> rules.copy(websites = items)
        else -> throw IllegalArgumentException("Unknown profile composition category '$category'.")
    }

    private fun checkAssertions(
        caseId: String,
        assertions: JSONArray,
        defaultCategory: String?,
        profiles: Map<String, VectorProfileState>,
        activeIds: Collection<String>,
    ) {
        for (assertion in assertions.objects()) {
            val category = assertion.optStringOrNull("category") ?: defaultCategory
                ?: throw IllegalArgumentException("$caseId: assertion has no category.")
            val item = when {
                assertion.has("input") -> assertion.getString("input")
                assertion.has("item") -> assertion.getString("item")
                else -> throw IllegalArgumentException("$caseId: assertion has no input or item.")
            }
            val expected = expectedAllowed(caseId, assertion.getString("expected"))
            val rules = activeRules(profiles, activeIds)
            val actual = when (category) {
                "app", "application" -> evaluator.evaluateApplicationStart(item, rules).isAllowed
                "website" -> evaluator.evaluateSiteOpen(item, rules).isAllowed
                else -> throw IllegalArgumentException("$caseId: unknown assertion category '$category'.")
            }
            assertEquals("$caseId [$category] '$item'", expected, actual)
        }
    }

    private fun applyAction(
        caseId: String,
        action: JSONObject,
        category: String?,
        profiles: MutableMap<String, VectorProfileState>,
        activeIds: MutableSet<String>,
    ) {
        val profileId = action.getString("profileId")
        val type = action.getString("type")
        when (type) {
            "endSession" -> assertTrue("$caseId: '$profileId' was not active", activeIds.remove(profileId))
            "startSession" -> {
                require(profiles.containsKey(profileId)) { "$caseId: unknown profile '$profileId'." }
                assertTrue("$caseId: '$profileId' was already active", activeIds.add(profileId))
            }
            "extendSession" -> {
                assertTrue("$caseId: '$profileId' was not active", profileId in activeIds)
                assertTrue("$caseId: session extension should be accepted", action.getBoolean("expectedAccepted"))
                assertItems(caseId, action, category, profiles)
            }
            "editProfile" -> {
                val existing = profiles[profileId]
                    ?: throw IllegalArgumentException("$caseId: unknown profile '$profileId'.")
                val editCategory = category ?: throw IllegalArgumentException("$caseId: profile edit has no category.")
                val accepted = ActiveProfileEditGuard.canMutate(
                    profileId = profileId,
                    activeProfileIds = activeIds,
                    mutation = ProfileMutation.REPLACE,
                    protectionLevel = existing.protectionLevel,
                )
                assertEquals("$caseId: edit accepted state", action.getBoolean("expectedAccepted"), accepted)
                if (accepted) {
                    val items = action.getJSONArray("newItems").strings()
                    profiles[profileId] = existing.copy(rules = withItems(existing.rules, editCategory, items))
                }
                assertItems(caseId, action, editCategory, profiles)
            }
            else -> throw IllegalArgumentException("$caseId: unknown action type '$type'.")
        }
    }

    private fun assertItems(
        caseId: String,
        action: JSONObject,
        category: String?,
        profiles: Map<String, VectorProfileState>,
    ) {
        val profileId = action.getString("profileId")
        val state = profiles[profileId] ?: throw IllegalArgumentException("$caseId: unknown profile '$profileId'.")
        val items = when (category ?: throw IllegalArgumentException("$caseId: action has no category.")) {
            "app" -> state.rules.applications
            "website" -> state.rules.websites
            else -> throw IllegalArgumentException("$caseId: unknown action category '$category'.")
        }
        assertEquals("$caseId: stored items after action", action.getJSONArray("expectedItemsAfter").strings(), items)
    }

    private fun activeRules(
        profiles: Map<String, VectorProfileState>,
        activeIds: Collection<String>,
    ): List<ProfileRules> = activeIds.map { id ->
        profiles[id]?.rules ?: throw IllegalArgumentException("Active profile '$id' has no definition.")
    }

    private fun expectedAllowed(caseId: String, expected: String): Boolean = when (expected) {
        "allow" -> true
        "deny" -> false
        else -> throw IllegalArgumentException("$caseId: unknown expectation '$expected'.")
    }

    private fun assertThrowsInvalidVector(block: () -> Unit) {
        try {
            block()
            fail("Expected an invalid vector to fail.")
        } catch (_: IllegalArgumentException) {
            // Expected: unsupported case kinds must not be silently skipped.
        }
    }

    private data class VectorProfileState(
        val rules: ProfileRules,
        val protectionLevel: ProfileProtectionLevel,
    )

    private fun JSONArray.objects(): List<JSONObject> = List(length()) { getJSONObject(it) }

    private fun JSONArray.strings(): List<String> = List(length()) { getString(it) }

    private fun JSONObject.optStringOrNull(name: String): String? =
        if (!has(name) || isNull(name)) null else getString(name)

    private companion object {
        val KNOWN_KINDS = setOf("evaluate", "evaluate-multi-category", "transition", "transition-sequence")
    }
}
