package com.focusmanager.android.sites.accessibility

import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileRules
import com.focusmanager.android.profiles.data.ActiveProfileSession
import com.focusmanager.android.profiles.data.ActiveProfileSet
import com.focusmanager.android.profiles.data.ProfileSessionSource
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ComposedBrowserSitePolicyTest {
    private val chrome = "com.android.chrome"
    private val trusted = BrowserAddressEvidence("com.android.chrome:id/url_bar", true, true, true)

    @Test
    fun allowlistsIntersectAndEmptyAllowlistDoesNotAddARestriction() {
        val active = sessionSet(
            allow("broad", "example.com"),
            allow("narrow", "docs.example.com", "other.test"),
            allow("empty"),
        )
        assertEquals(BrowserSiteDecision.SITE_ALLOWED, check(active, "HTTPS://docs.example.com.:443/guide"))
        assertEquals(BrowserSiteDecision.SITE_DENIED, check(active, "https://example.com/"))
        assertEquals(BrowserSiteDecision.SITE_DENIED, check(active, "https://other.test/"))
        assertEquals(BrowserSiteDecision.SITE_DENIED, check(active, "https://docs.example.com.attacker.test/"))
    }

    @Test
    fun blocklistsUnionWithoutTreatingEmptyListsAsWildcard() {
        val active = sessionSet(
            block("one", "video.example.com"),
            block("two", "social.test"),
            block("empty"),
        )
        assertEquals(BrowserSiteDecision.SITE_DENIED, check(active, "https://cdn.video.example.com/"))
        assertEquals(BrowserSiteDecision.SITE_DENIED, check(active, "https://social.test/"))
        assertEquals(BrowserSiteDecision.SITE_ALLOWED, check(active, "https://docs.example.com/"))
        assertEquals(BrowserSiteDecision.SITE_ALLOWED, check(active, "https://notsocial.test/"))
    }

    @Test
    fun blockPrecedenceAndOuterNavigationSurviveComposedAllowAndBlock() {
        val active = sessionSet(
            allow("one", "example.com"),
            allow("two", "docs.example.com"),
            block("three", "blocked.docs.example.com"),
        )
        assertEquals(
            BrowserSiteDecision.SITE_ALLOWED,
            check(active, "docs.example.com/?return=https://blocked.docs.example.com/page"),
        )
        assertEquals(
            BrowserSiteDecision.SITE_DENIED,
            check(active, "blocked.docs.example.com/?return=https://docs.example.com/page"),
        )
        assertEquals(BrowserSiteDecision.SITE_DENIED, check(active, "https://example.com/"))
    }

    @Test
    fun unsupportedBrowserClassificationTracksEffectiveWebsiteRestrictionInEitherMode() {
        val browser = "org.fixture.browser"
        for (active in listOf(
            sessionSet(allow("allow", "example.com")),
            sessionSet(block("block", "example.com")),
            sessionSet(allow("allow", "example.com"), block("block", "news.test")),
        )) {
            assertEquals(
                BrowserSiteDecision.UNSUPPORTED_BROWSER,
                BrowserSitePolicy.evaluateComposed(browser, active, false, null, ::mustNotRead),
            )
        }
        val appOnly = ProfileRules("apps", ProfileMode.ALLOWLIST, applications = listOf("org.editor"))
        val unrestricted = sessionSet(appOnly, allow("empty"))
        assertEquals(
            BrowserSiteDecision.NOT_APPLICABLE,
            BrowserSitePolicy.evaluateComposed(browser, unrestricted, true, trusted, ::mustNotRead),
        )
        assertEquals(
            BrowserSiteDecision.NOT_APPLICABLE,
            BrowserSitePolicy.evaluateComposed(chrome, unrestricted, true, trusted, ::mustNotRead),
        )
    }

    @Test
    fun activeWebsiteGuidanceUsesBothModesAndClearsWithTheLastWebsiteSession() {
        val appOnly = ProfileRules("apps", ProfileMode.ALLOWLIST, applications = listOf("org.editor"))
        val allowSites = allow("allow", "example.com")
        val blockSites = block("block", "bad.test")
        assertTrue(BrowserSitePolicy.hasActiveWebsiteRestrictions(sessionSet(allowSites, blockSites, appOnly)))
        assertTrue(BrowserSitePolicy.hasActiveWebsiteRestrictions(sessionSet(allowSites, appOnly)))
        assertTrue(BrowserSitePolicy.hasActiveWebsiteRestrictions(sessionSet(blockSites, appOnly)))
        assertFalse(BrowserSitePolicy.hasActiveWebsiteRestrictions(sessionSet(appOnly, allow("empty"), block("empty2"))))
        assertFalse(BrowserSitePolicy.hasActiveWebsiteRestrictions(sessionSet()))
    }

    @Test
    fun activeWebsiteGuidanceDoesNotTreatStaleOrUnsupportedRowsAsActiveRules() {
        val active = sessionSet(allow("allow", "example.com"), block("block", "bad.test"))
        assertTrue(BrowserSitePolicy.hasActiveWebsiteRestrictions(active.copy(hasUnsupportedSessions = true)))
        assertFalse(BrowserSitePolicy.hasActiveWebsiteRestrictions(
            ActiveProfileSet(emptyList(), emptyList(), hasUnsupportedSessions = true),
        ))
        for (inconsistent in listOf(
            active.copy(sessions = emptyList()),
            active.copy(rules = listOf(active.rules.first())),
            active.copy(rules = listOf(active.rules.first(), active.rules.first())),
            active.copy(rules = listOf(active.rules.first(), block("stale", "bad.test"))),
        )) {
            assertFalse(BrowserSitePolicy.hasActiveWebsiteRestrictions(inconsistent))
        }
    }

    @Test
    fun unknownBrowserOrRetainedUnsupportedSessionIsNotACandidateForAReading() {
        val active = sessionSet(block("restricts", "example.com"))
        for (unconfirmed in listOf(null, "", " ")) {
            assertEquals(
                BrowserSiteDecision.NOT_APPLICABLE,
                BrowserSitePolicy.evaluateComposed(unconfirmed, active, true, trusted, ::mustNotRead),
            )
        }
        val unsupportedOnly = ActiveProfileSet(emptyList(), emptyList(), hasUnsupportedSessions = true)
        assertEquals(
            BrowserSiteDecision.NOT_APPLICABLE,
            BrowserSitePolicy.evaluateComposed(chrome, unsupportedOnly, true, trusted, ::mustNotRead),
        )
        val mixed = active.copy(hasUnsupportedSessions = true)
        assertEquals(BrowserSiteDecision.SITE_DENIED, check(mixed, "example.com"))
    }

    @Test
    fun inconsistentSessionAndRuleIdsAuthorizeNeitherReadingNorUnsupportedClassification() {
        val active = sessionSet(allow("active", "example.com"), block("second", "bad.test"))
        val first = active.rules.first()
        for (inconsistent in listOf(
            active.copy(sessions = emptyList()),
            active.copy(rules = listOf(first)),
            active.copy(rules = listOf(first, block("expired", "bad.test"))),
            active.copy(rules = listOf(first, first)),
        )) {
            for (browser in listOf(chrome, "org.fixture.browser")) {
                assertEquals(
                    BrowserSiteDecision.NOT_APPLICABLE,
                    BrowserSitePolicy.evaluateComposed(browser, inconsistent, true, trusted, ::mustNotRead),
                )
            }
        }
        val repeatedSessionForSameProfile = active.copy(
            sessions = active.sessions + active.sessions.first().copy(id = "another-session", source = ProfileSessionSource.AUTO_START),
        )
        assertEquals(BrowserSiteDecision.SITE_ALLOWED, check(repeatedSessionForSameProfile, "example.com"))
    }

    @Test
    fun consentAndAllAddressEvidenceAreRequiredBeforeInvokingTheSupplier() {
        val active = sessionSet(block("block", "example.com"))
        assertEquals(
            BrowserSiteDecision.ADDRESS_UNAVAILABLE,
            BrowserSitePolicy.evaluateComposed(chrome, active, false, trusted, ::mustNotRead),
        )
        for (missing in listOf(
            null,
            trusted.copy(resourceId = null),
            trusted.copy(resourceId = "com.android.chrome:id/other"),
            trusted.copy(confirmedBrowserWindow = false),
            trusted.copy(focusedAddressBar = false),
            trusted.copy(committedNavigation = false),
        )) {
            assertEquals(
                BrowserSiteDecision.ADDRESS_UNAVAILABLE,
                BrowserSitePolicy.evaluateComposed(chrome, active, true, missing, ::mustNotRead),
            )
        }
        var reads = 0
        assertEquals(
            BrowserSiteDecision.SITE_DENIED,
            BrowserSitePolicy.evaluateComposed(chrome, active, true, trusted) {
                reads++
                "https://example.com/"
            },
        )
        assertEquals(1, reads)
    }

    @Test
    fun missingOrMalformedCommittedTextIsUnavailableEvenWithWildcardRules() {
        val candidates = listOf(null, "", "search terms", "name@example.com", "https://bad host/", "https://[::::]/")
        for (mode in listOf(ProfileMode.ALLOWLIST, ProfileMode.BLOCKLIST)) {
            val active = sessionSet(ProfileRules("wildcard", mode, websites = listOf("*")))
            for (fixture in candidates) {
                assertEquals(BrowserSiteDecision.ADDRESS_UNAVAILABLE, check(active, fixture))
            }
        }
    }

    private fun check(active: ActiveProfileSet, fixture: String?) =
        BrowserSitePolicy.evaluateComposed(chrome, active, true, trusted) { fixture }

    private fun sessionSet(vararg profiles: ProfileRules): ActiveProfileSet = ActiveProfileSet(
        sessions = profiles.map { ActiveProfileSession("session-" + it.profileId, it.profileId, ProfileSessionSource.MANUAL, 1_000L) },
        rules = profiles.toList(),
    )

    private fun allow(id: String, vararg sites: String) = ProfileRules(id, ProfileMode.ALLOWLIST, websites = sites.toList())

    private fun block(id: String, vararg sites: String) = ProfileRules(id, ProfileMode.BLOCKLIST, websites = sites.toList())

    private fun mustNotRead(): String? = throw AssertionError("This decision must not request address text")
}
