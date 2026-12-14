package com.focusmanager.android.sites

/**
 * SITE-002 host-pattern matching and SITE-004 empty-list semantics.
 *
 * `example.com` and `*.example.com` both match the domain and every subdomain, `*` matches any
 * parseable host, matching is case-insensitive, scheme/port/path are ignored and a trailing FQDN
 * dot is stripped from both host and pattern (T044, proposed ADR-0012). Verified against
 * `test-vectors/site-matching.json` and the website cases of `test-vectors/empty-lists.json`.
 * Matching only: browser enforcement belongs to T114.
 */
object SiteRuleMatcher {

    /**
     * Evaluates an allowlist: an empty list imposes no restriction (SITE-004); otherwise the
     * input must be a parseable host matched by at least one pattern.
     */
    fun isAllowedByAllowlist(urlOrHost: String?, allowedPatterns: Collection<String?>): Boolean {
        if (allowedPatterns.isEmpty()) {
            return true
        }
        return matchesAny(urlOrHost, allowedPatterns)
    }

    /** Returns `true` when the input is a parseable host matched by any of [patterns]. */
    fun matchesAny(urlOrHost: String?, patterns: Iterable<String?>): Boolean {
        val host = canonicalHost(urlOrHost) ?: return false
        return patterns.any { hostMatchesPattern(host, it) }
    }

    /** Returns `true` when [urlOrHost] is a parseable host matched by [pattern]. */
    fun matches(urlOrHost: String?, pattern: String?): Boolean {
        val host = canonicalHost(urlOrHost) ?: return false
        return hostMatchesPattern(host, pattern)
    }

    private fun canonicalHost(urlOrHost: String?): String? =
        HostParser.extractHost(urlOrHost)
            ?.trimEnd('.')
            ?.lowercase()
            ?.takeIf { it.isNotEmpty() }

    private fun hostMatchesPattern(host: String, pattern: String?): Boolean {
        val normalizedPattern = pattern?.trim()?.lowercase().orEmpty()
        if (normalizedPattern.isEmpty()) {
            return false
        }
        if (normalizedPattern == "*") {
            return true
        }

        var domain = if (normalizedPattern.startsWith("*.")) {
            normalizedPattern.substring(2).trim()
        } else {
            normalizedPattern
        }

        if (domain.contains("://") || domain.contains('/') || domain.contains(':')) {
            domain = HostParser.extractHost(domain)?.lowercase().orEmpty()
        }

        domain = domain.trim().trimEnd('.')
        if (domain.isEmpty()) {
            return false
        }

        return host == domain || host.endsWith(".$domain")
    }
}
