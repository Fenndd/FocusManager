package com.focusmanager.android.sites

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class SiteIpv6LiteralTest {
    @Test
    fun editorAndWildcardRejectMalformedBracketedHosts() {
        for (host in listOf(
            "[:::]", "[1:2:3]", "[1::2::3]", "[1:2:3:4:5:6:7:8:9]", "[12345::]",
            "[1::2:3:4:5:6:7:8]", "[::ffff:256.0.2.1]", "[192.0.2.1::]",
        )) {
            val url = "https://$host:443/example"
            assertNull(host, SiteInputNormalizer.normalize(url))
            assertFalse(host, SiteRuleMatcher.matches(url, "*"))
        }
    }

    @Test
    fun editorAndMatcherKeepValidCompressedFullAndMixedCaseHosts() {
        for (host in listOf(
            "[::]", "[::1]", "[2001:DB8::7]", "[1:2:3:4:5:6:7:8]", "[::FFFF:192.0.2.1]",
        )) {
            val url = "https://$host:443/example"
            val normalized = host.lowercase()
            assertEquals(host, normalized, SiteInputNormalizer.normalize(url))
            assertTrue(host, SiteRuleMatcher.matches(url, normalized))
        }
    }
}
