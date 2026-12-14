package com.focusmanager.android.sites

import java.io.File
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

/**
 * Runs the shared website vectors (ADR-0005) directly from the repository's `test-vectors/`
 * directory. Fails when the directory or a file is missing, or when a file has an unknown
 * version, suite or case kind. Robolectric supplies a real `org.json` implementation.
 */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class SharedSiteVectorsTest {

    @Test
    fun siteMatchingVectors_allPass() {
        val cases = loadCases("site-matching.json", "site-matching")
        val failures = runSiteCases(cases, requireAll = true)
        assertNoFailures(cases.length(), failures)
    }

    @Test
    fun emptyListWebsiteVectors_allPass() {
        val cases = loadCases("empty-lists.json", "empty-lists")
        val siteCaseCount = cases.objects().count { it.getString("kind") == "site" }
        assertTrue("empty-lists.json must contain website cases", siteCaseCount > 0)
        val failures = runSiteCases(cases, requireAll = false)
        assertNoFailures(siteCaseCount, failures)
    }

    @Test
    fun siteNormalizationVectors_allPass() {
        val cases = loadCases("site-normalization.json", "site-normalization")
        val failures = mutableListOf<String>()
        for (case in cases.objects()) {
            val id = case.getString("id")
            when (val kind = case.getString("kind")) {
                "normalize" -> {
                    val actual = SiteInputNormalizer.normalize(case.getString("input"))
                    val expectedValid = case.getBoolean("expectedValid")
                    val expected = case.optStringOrNull("expectedNormalized")
                    if ((actual != null) != expectedValid || actual != expected) {
                        failures += "$id: expected valid=$expectedValid '$expected', got '$actual'"
                    }
                }
                "deduplicate" -> {
                    val existing = case.getJSONArray("existing").let { array ->
                        List(array.length()) { array.getString(it) }
                    }
                    val candidate = case.getString("candidate")
                    val normalized = SiteInputNormalizer.normalize(candidate)
                    val duplicate = SiteInputNormalizer.isDuplicate(candidate, existing)
                    val accepted = normalized != null && !duplicate
                    val expectedNormalized = case.optStringOrNull("expectedNormalized")
                    if (normalized != expectedNormalized ||
                        duplicate != case.getBoolean("expectedDuplicate") ||
                        accepted != case.getBoolean("expectedAccepted")
                    ) {
                        failures += "$id: got normalized='$normalized' duplicate=$duplicate accepted=$accepted"
                    }
                }
                else -> fail("$id: unknown site-normalization kind '$kind'")
            }
        }
        assertNoFailures(cases.length(), failures)
    }

    private fun runSiteCases(cases: JSONArray, requireAll: Boolean): List<String> {
        val failures = mutableListOf<String>()
        for (case in cases.objects()) {
            val id = case.getString("id")
            val kind = case.getString("kind")
            if (kind != "site") {
                if (requireAll) fail("$id: unexpected kind '$kind' in website suite")
                if (kind !in KNOWN_MATCHING_KINDS) fail("$id: unknown kind '$kind'")
                continue
            }
            val allowed = case.getJSONArray("allowed").let { array ->
                List(array.length()) { array.getJSONObject(it).getString("pattern") }
            }
            val expected = when (val value = case.getString("expected")) {
                "allow" -> true
                "deny" -> false
                else -> throw AssertionError("$id: unknown expected value '$value'")
            }
            val actual = SiteRuleMatcher.isAllowedByAllowlist(case.getString("input"), allowed)
            if (actual != expected) {
                failures += "$id: expected ${if (expected) "allow" else "deny"}"
            }
        }
        return failures
    }

    private fun assertNoFailures(caseCount: Int, failures: List<String>) {
        assertTrue("suite must contain cases", caseCount > 0)
        assertEquals(failures.joinToString(separator = "\n"), emptyList<String>(), failures)
    }

    private fun loadCases(fileName: String, expectedSuite: String): JSONArray {
        val root = vectorsDirectory()
        val file = File(root, fileName)
        assertTrue("Missing shared vector file: ${file.absolutePath}", file.isFile)
        val json = JSONObject(file.readText(Charsets.UTF_8))
        assertEquals("Unknown version in $fileName", SUPPORTED_VERSION, json.getInt("version"))
        assertEquals("Unexpected suite in $fileName", expectedSuite, json.getString("suite"))
        return json.getJSONArray("cases")
    }

    private fun vectorsDirectory(): File {
        val configured = System.getProperty(VECTORS_DIR_PROPERTY)
            ?: throw AssertionError("System property $VECTORS_DIR_PROPERTY is not set by Gradle")
        val directory = File(configured)
        assertTrue("Shared test-vectors directory not found: ${directory.absolutePath}", directory.isDirectory)
        return directory
    }

    private fun JSONArray.objects(): List<JSONObject> = List(length()) { getJSONObject(it) }

    private fun JSONObject.optStringOrNull(name: String): String? =
        if (isNull(name)) null else getString(name)

    private companion object {
        const val SUPPORTED_VERSION = 1
        const val VECTORS_DIR_PROPERTY = "focusmanager.testVectorsDir"
        val KNOWN_MATCHING_KINDS = setOf("site", "app", "folder")
    }
}
