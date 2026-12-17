package com.focusmanager.android.sites.accessibility

import com.focusmanager.android.sites.SiteListMode.ALLOWLIST
import com.focusmanager.android.sites.SiteListMode.BLOCKLIST
import com.focusmanager.android.sites.accessibility.BrowserSitePolicy.evaluate
import com.focusmanager.android.sites.accessibility.BrowserSiteDecision.ADDRESS_UNAVAILABLE
import com.focusmanager.android.sites.accessibility.BrowserSiteDecision.NOT_APPLICABLE
import com.focusmanager.android.sites.accessibility.BrowserSiteDecision.SITE_ALLOWED
import com.focusmanager.android.sites.accessibility.BrowserSiteDecision.SITE_DENIED
import com.focusmanager.android.sites.accessibility.BrowserSiteDecision.UNSUPPORTED_BROWSER
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class BrowserSitePolicyTest {
    private val chrome = "com.android.chrome"
    private val confirmedAddress = BrowserAddressEvidence(
        resourceId = "com.android.chrome:id/url_bar",
        confirmedBrowserWindow = true,
        focusedAddressBar = true,
        committedNavigation = true,
    )
    private val modes = listOf(ALLOWLIST, BLOCKLIST)

    @Test
    fun onlyExtractsTheOuterAuthority() {
        val inputs = listOf(
            "EXAMPLE.org.",
            " example.org.:8443/a path?q=one two#heading ",
            "example.org?redirect=https://other.example/",
            "example.org/#http://other.example",
            "example.org/http://other.example/a",
            "HTTPS://example.org.:443/other.example",
            "http://example.org?text=other.example",
            "https://other.example@example.org/path",
        )
        inputs.forEach { assertEquals("example.org", BrowserSitePolicy.extractHost(it)) }
    }

    @Test
    fun deceptiveAuthorityAndDelimitersDoNotAllowAnUnrelatedDestination() {
        for (text in listOf(
            "https://example.org@other.example/",
            "https://other.example\\@example.org",
            "other.example#@example.org",
            "other.example?redirect=https://example.org/",
        )) {
            assertEquals("other.example", BrowserSitePolicy.extractHost(text))
            assertEquals(SITE_DENIED, evaluate(chrome, ALLOWLIST, listOf("example.org"), true, confirmedAddress) { text })
        }
    }

    @Test
    fun ipv4AndBracketedIpv6UseTheExistingHostMatcher() {
        val cases = listOf(
            "192.0.2.1:8080/a" to "192.0.2.1",
            "https://[2001:DB8::7]:443/?next=example.org" to "[2001:db8::7]",
            "[2001:db8:0:1:2:3:4:5]" to "[2001:db8:0:1:2:3:4:5]",
            "[::1]" to "[::1]",
            "[::]" to "[::]",
            "[::ffff:192.0.2.1]" to "[::ffff:192.0.2.1]",
        )
        for ((text, expected) in cases) {
            assertEquals(expected, BrowserSitePolicy.extractHost(text))
            assertEquals(SITE_DENIED, evaluate(chrome, BLOCKLIST, listOf(expected), true, confirmedAddress) { text })
            assertEquals(SITE_ALLOWED, evaluate(chrome, ALLOWLIST, listOf(expected), true, confirmedAddress) { text })
        }
    }

    @Test
    fun chromeUsesDomainBoundariesAndBothListModes() {
        for (pattern in listOf("example.org", "*.Example.Org.")) {
            val patterns = listOf(pattern)
            for (address in listOf("example.org.", "https://a.b.EXAMPLE.org.:8443/a?q=1")) {
                assertEquals(SITE_DENIED, evaluate(chrome, BLOCKLIST, patterns, true, confirmedAddress) { address })
                assertEquals(SITE_ALLOWED, evaluate(chrome, ALLOWLIST, patterns, true, confirmedAddress) { address })
            }
            val other = "notexample.org/?next=https://example.org"
            assertEquals(SITE_ALLOWED, evaluate(chrome, BLOCKLIST, patterns, true, confirmedAddress) { other })
            assertEquals(SITE_DENIED, evaluate(chrome, ALLOWLIST, patterns, true, confirmedAddress) { other })
        }
    }

    @Test
    fun noSiteRestrictionOrNoConfirmedBrowserNeverRequestsText() {
        for (mode in modes) {
            for (browser in listOf(chrome, "org.mozilla.firefox", "unknown.browser")) {
                assertEquals(NOT_APPLICABLE, evaluate(browser, mode, emptyList(), true, confirmedAddress, ::unexpected))
            }
            for (browser in listOf(null, "", "  ")) {
                assertEquals(NOT_APPLICABLE, evaluate(browser, mode, listOf("*"), true, confirmedAddress, ::unexpected))
            }
        }
    }

    @Test
    fun site006KeepsUnverifiedAndOtherBrowsersUnsupportedEvenWithAChromeNode() {
        val browsers = listOf(
            "com.sec.android.app.sbrowser",
            "com.opera.browser",
            "com.opera.gx",
            "org.mozilla.firefox",
            "org.example.other",
            "com.android.chrome.beta",
            "com.android.Chrome",
        )
        for (browser in browsers) {
            for (mode in modes) {
                val result = evaluate(browser, mode, listOf("*"), true, confirmedAddress, ::unexpected)
                assertEquals(UNSUPPORTED_BROWSER, result)
            }
        }
    }

    @Test
    fun chromeRequiresSpecificConsentAndExactNodeBeforeText() {
        for (mode in modes) {
            val rules = listOf("example.org")
            assertEquals(ADDRESS_UNAVAILABLE, evaluate(chrome, mode, rules, false, confirmedAddress, ::unexpected))
            for (node in listOf(null, "url_bar", "com.other:id/url_bar", "com.android.chrome:id/url_bar_suffix")) {
                assertEquals(ADDRESS_UNAVAILABLE, evaluate(chrome, mode, rules, true, confirmedAddress.copy(resourceId = node), ::unexpected))
            }
        }
    }

    @Test
    fun aChromeNodeDoesNotAuthorizeAReadWithoutEachIndependentNavigationFact() {
        val missingEvidence = listOf(
            null,
            confirmedAddress.copy(confirmedBrowserWindow = false),
            confirmedAddress.copy(focusedAddressBar = false),
            confirmedAddress.copy(committedNavigation = false),
        )
        for (mode in modes) {
            for (evidence in missingEvidence) {
                assertEquals(
                    ADDRESS_UNAVAILABLE,
                    evaluate(chrome, mode, listOf("*"), true, evidence, ::unexpected),
                )
            }
        }
    }

    @Test
    fun verifiedNavigationReadsExactlyOnceAndStillUsesTheExistingListMode() {
        for ((mode, result) in listOf(ALLOWLIST to SITE_ALLOWED, BLOCKLIST to SITE_DENIED)) {
            var reads = 0
            assertEquals(
                result,
                evaluate(chrome, mode, listOf("example.org"), true, confirmedAddress) {
                    reads += 1
                    "https://example.org/path"
                },
            )
            assertEquals(1, reads)
        }
    }

    @Test
    fun missingOrUnusableAddressIsNotAnAllowOrDenyEvenWithWildcard() {
        val inputs = listOf(
            null, "", " ", "two words", "https://", "chrome://newtab", "a..b", "example.org:65536",
            "[xyz]", "user@example.org", "mailto:user@example.org", "example.org /not-an-address",
            "[::::]", "[:::]", "[1::2::3]", "[2001:db8:1]", "[1:2:3:4:5:6:7:8:9]", "[12345::]",
            "[1::2:3:4:5:6:7:8]", "[::ffff:999.1.1.1]", "[::ffff:1.2.3]", "[192.0.2.1::]",
            "ftp://example.org/", "about:blank", "https://exam\u202Eple.org", "https://a\u200F@example.org",
        )
        for (text in inputs) {
            assertNull(BrowserSitePolicy.extractHost(text))
            for (mode in modes) {
                assertEquals(ADDRESS_UNAVAILABLE, evaluate(chrome, mode, listOf("*"), true, confirmedAddress) { text })
            }
        }
    }

    private fun unexpected(): Nothing = error("Address-bar text must not be requested")
}
