package com.focusmanager.android.sites

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class SitePatternLengthTest {
    private fun host(lastLabelLength: Int): String =
        listOf("a".repeat(63), "b".repeat(63), "c".repeat(63), "d".repeat(lastLabelLength)).joinToString(".")

    @Test
    fun serializedRuleLimitIncludesWildcardPrefixAndTrailingRootDot() {
        for (valid in listOf(host(63), host(62) + ".", "*.${host(61)}", "*.${host(60)}.")) {
            assertEquals(255, valid.length)
            assertEquals(valid, SiteInputNormalizer.normalize(valid))
        }
        for (invalid in listOf(host(63) + ".", "*.${host(62)}", "*.${host(61)}.")) {
            assertEquals(256, invalid.length)
            assertNull(SiteInputNormalizer.normalize(invalid))
            assertFalse(SiteInputNormalizer.isDuplicate(invalid, listOf(invalid)))
        }
    }

    @Test
    fun longPastedUrlCountsOnlyTheHostButStillCountsItsTrailingDot() {
        val valid = host(62) + "."
        val invalid = host(63) + "."
        val path = "/${"word/".repeat(80)}?from=profile"
        assertEquals(valid, SiteInputNormalizer.normalize("https://$valid:443$path"))
        assertTrue(SiteInputNormalizer.isDuplicate("https://$valid:443$path", listOf(valid)))
        assertNull(SiteInputNormalizer.normalize("https://$invalid:443$path"))
    }

    @Test
    fun legacyOverLimitPatternsRemainMatchable() {
        assertTrue(SiteRuleMatcher.matches(host(62), "*.${host(62)}"))
        assertTrue(SiteRuleMatcher.matches(host(63), host(63) + "."))
    }
}
