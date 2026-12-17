package com.focusmanager.android.enforcement

import com.focusmanager.android.apps.AppListMode
import com.focusmanager.android.apps.AppRules
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import java.io.File

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class EmptyAppVectorsTest {
    @Test
    fun sharedEmptyAppCases() {
        val dir = checkNotNull(System.getProperty("focusmanager.testVectorsDir"))
        val suite = JSONObject(File(dir, "empty-lists.json").readText())
        assertEquals("empty-lists", suite.getString("suite"))
        val cases = suite.getJSONArray("cases")
        var count = 0
        for (i in 0 until cases.length()) {
            val case = cases.getJSONObject(i)
            if (case.getString("kind") != "app") continue
            count++
            val allowed = case.getJSONArray("allowed")
            assertEquals(0, allowed.length())
            val rules = AppRules(AppListMode.ALLOWLIST, List(allowed.length()) { allowed.getString(it) }, true)
            val actual = AppRuleEvaluator(rules, emptyList(), emptyList()).denial(case.getString("input"))
            assertEquals(case.getString("id"), case.getString("expected"), if (actual == null) "allow" else "deny")
        }
        assertTrue("Must consume all shared app cases", count > 0)
    }
}
