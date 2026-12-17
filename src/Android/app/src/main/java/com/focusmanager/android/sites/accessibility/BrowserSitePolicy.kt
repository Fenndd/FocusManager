package com.focusmanager.android.sites.accessibility

import com.focusmanager.android.profiles.composition.ProfileCompositionEvaluator
import com.focusmanager.android.profiles.composition.ProfileRules
import com.focusmanager.android.profiles.data.ActiveProfileSet
import com.focusmanager.android.sites.HostParser
import com.focusmanager.android.sites.SiteListMode
import com.focusmanager.android.sites.SiteRuleMatcher

/** A classification only. Missing evidence is neither a site match nor proof of protection. */
internal enum class BrowserSiteDecision {
    NOT_APPLICABLE,
    UNSUPPORTED_BROWSER,
    ADDRESS_UNAVAILABLE,
    SITE_ALLOWED,
    SITE_DENIED,
}

/**
 * Synthetic metadata only. The caller must positively establish all three facts independently;
 * an ID that looks like an address bar is not proof of origin, focus or committed navigation.
 */
internal data class BrowserAddressEvidence(
    val resourceId: String?,
    val confirmedBrowserWindow: Boolean,
    val focusedAddressBar: Boolean,
    val committedNavigation: Boolean,
)

/** Stateless classification. No platform access, browser discovery, logging or enforcement. */
internal object BrowserSitePolicy {
    private const val CHROME = "com.android.chrome"
    private const val CHROME_ADDRESS_BAR = "com.android.chrome:id/url_bar"
    private val composition = ProfileCompositionEvaluator()

    /** Active rules require guidance when filtering is unavailable; this is not protection status. */
    fun hasActiveWebsiteRestrictions(activeSet: ActiveProfileSet): Boolean =
        restrictedWebsiteRules(activeSet) != null

    /**
     * [confirmedBrowserPackage] is null for non-browsers or unknown app identities. Only pass
     * an independently identified browser, never an arbitrary foreground package (SITE-006).
     * [patterns] is empty outside a site-restricted session. [evidence] must establish the
     * exact address bar and all independent navigation facts. [addressBarText] stays lazy so
     * unrelated nodes and unconsented, inactive or unverified inputs need no text access.
     */
    fun evaluate(
        confirmedBrowserPackage: String?,
        mode: SiteListMode,
        patterns: Collection<String>,
        hasAddressBarConsent: Boolean,
        evidence: BrowserAddressEvidence?,
        addressBarText: () -> String?,
    ): BrowserSiteDecision = classify(
        confirmedBrowserPackage, patterns.isNotEmpty(), hasAddressBarConsent, evidence, addressBarText,
    ) { host ->
        when (mode) {
            SiteListMode.ALLOWLIST -> SiteRuleMatcher.isAllowedByAllowlist(host, patterns)
            SiteListMode.BLOCKLIST -> !SiteRuleMatcher.matchesAny(host, patterns)
        }
    }

    /**
     * Composed variant for T143's synthetic harness. Only the authoritative readable normal
     * session projection (T142) supplies [activeSet]; startup preferences and retained unsupported
     * session records are not website rules.
     */
    fun evaluateComposed(
        confirmedBrowserPackage: String?,
        activeSet: ActiveProfileSet,
        hasAddressBarConsent: Boolean,
        evidence: BrowserAddressEvidence?,
        addressBarText: () -> String?,
    ): BrowserSiteDecision {
        val rules = restrictedWebsiteRules(activeSet) ?: return BrowserSiteDecision.NOT_APPLICABLE
        return classify(
            confirmedBrowserPackage, true, hasAddressBarConsent, evidence, addressBarText,
        ) { host -> composition.evaluateSiteOpen(host, rules).isAllowed }
    }

    private fun restrictedWebsiteRules(activeSet: ActiveProfileSet): List<ProfileRules>? {
        val activeIds = activeSet.sessions.mapTo(hashSetOf()) { it.profileId }
        val rules = activeSet.rules
        // The T142 snapshot supplies one rule row per active profile, including empty lists.
        // Missing, duplicate or stale rows are not authority to classify a browser or read text.
        if (activeIds.isEmpty() || rules.size != activeIds.size ||
            rules.mapTo(hashSetOf()) { it.profileId } != activeIds
        ) {
            return null
        }
        return rules.takeIf(composition::restrictsWebsites)
    }

    private fun classify(
        confirmedBrowserPackage: String?,
        restrictsWebsites: Boolean,
        hasAddressBarConsent: Boolean,
        evidence: BrowserAddressEvidence?,
        addressBarText: () -> String?,
        isAllowed: (String) -> Boolean,
    ): BrowserSiteDecision {
        if (!restrictsWebsites || confirmedBrowserPackage.isNullOrBlank()) {
            return BrowserSiteDecision.NOT_APPLICABLE
        }
        if (confirmedBrowserPackage != CHROME) return BrowserSiteDecision.UNSUPPORTED_BROWSER
        if (!hasAddressBarConsent || evidence == null || evidence.resourceId != CHROME_ADDRESS_BAR ||
            !evidence.confirmedBrowserWindow || !evidence.focusedAddressBar || !evidence.committedNavigation
        ) {
            return BrowserSiteDecision.ADDRESS_UNAVAILABLE
        }
        val host = extractHost(addressBarText()) ?: return BrowserSiteDecision.ADDRESS_UNAVAILABLE
        return if (isAllowed(host)) BrowserSiteDecision.SITE_ALLOWED else BrowserSiteDecision.SITE_DENIED
    }

    /** Chrome can omit the scheme and display another URL inside the path or query. */
    internal fun extractHost(text: String?): String? {
        val raw = text?.trim() ?: return null
        val start = when {
            raw.startsWith("https://", ignoreCase = true) -> "https://".length
            raw.startsWith("http://", ignoreCase = true) -> "http://".length
            else -> 0
        }
        // Split before T112 parsing so a nested "://" cannot become the apparent scheme.
        val end = raw.indexOfAny(charArrayOf('/', '?', '#', '\\'), start)
        val authority = raw.substring(start, if (end < 0) raw.length else end)
        // A bare user@host could be an email/search input rather than a navigation.
        if (authority.endsWith(':') || (start == 0 && '@' in authority)) return null
        if (authority.any { it.isWhitespace() || it.isISOControl() || it.category == CharCategory.FORMAT }) {
            return null
        }
        val host = HostParser.extractHost(authority)?.removeSuffix(".")?.lowercase() ?: return null
        // T112 checks bracketed characters but not IPv6 group structure. A malformed
        // literal is not a navigation even when an allowlist contains the wildcard.
        if (host.startsWith('[') && !validIpv6(host.substring(1, host.lastIndex))) return null
        return host
    }

    private fun validIpv6(literal: String): Boolean {
        if (literal.length !in 2..45) return false // longest form: six hex groups plus dotted IPv4
        // A final embedded IPv4 address occupies two of the eight 16-bit groups.
        val ipv6 = if ('.' in literal) {
            val octets = literal.substringAfterLast(':').split('.')
            if (octets.size != 4 || !octets.all { it.toUByteOrNull()?.toString() == it }) return false
            literal.substringBeforeLast(':') + ":0:0"
        } else {
            literal
        }
        val halves = ipv6.split("::")
        if (halves.size > 2) return false
        val groups = halves.filter { it.isNotEmpty() }.flatMap { it.split(':') }
        if (halves.size == 2 && groups.size >= 8) return false
        if (halves.size == 1 && groups.size != 8) return false
        return groups.all { group ->
            group.length in 1..4 && group.all { it in '0'..'9' || it in 'a'..'f' }
        }
    }
}
