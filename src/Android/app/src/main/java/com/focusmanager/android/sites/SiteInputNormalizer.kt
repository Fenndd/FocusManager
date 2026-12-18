package com.focusmanager.android.sites

/**
 * SITE-003 website host-pattern input normalization and duplicate detection.
 *
 * Produces canonical patterns (`*`, `*.example.com` or `example.com`) and is verified against
 * `test-vectors/site-normalization.json`.
 */
object SiteInputNormalizer {
    private const val MAX_PATTERN_CODE_POINTS = 255 // WebsiteRule.hostPattern in the profile schema.

    /**
     * Normalizes a user-supplied pattern. Returns `null` when the input is empty, contains
     * internal whitespace, is not a valid host pattern, or exceeds the canonical profile limit.
     */
    fun normalize(input: String?): String? =
        normalizePattern(input)?.takeIf { it.codePointCount(0, it.length) <= MAX_PATTERN_CODE_POINTS }

    private fun normalizePattern(input: String?): String? {
        if (input.isNullOrBlank()) {
            return null
        }

        // Trim leading slashes before checking for "://" so "/https://example.com/" works,
        // while a bare scheme such as "https://" keeps "://" and fails host extraction.
        val trimmed = input.trim().trimStart('/')
        if (trimmed.isEmpty() || trimmed.any(Char::isWhitespace)) {
            return null
        }

        if (trimmed.contains("://")) {
            return normalizeHost(trimmed)
        }

        val value = trimmed.trim('/')
        if (value.isEmpty()) {
            return null
        }

        if (value == "*") {
            return "*"
        }

        if (value.startsWith("*.")) {
            val suffix = normalizeHost(value.substring(2)) ?: return null
            return "*.$suffix"
        }

        return normalizeHost(value)
    }

    /**
     * Returns `true` when [input] normalizes to a valid pattern already present in
     * [existingPatterns] (case-insensitively). Invalid input is never a duplicate.
     */
    fun isDuplicate(input: String?, existingPatterns: Iterable<String?>): Boolean {
        val normalized = normalize(input) ?: return false
        return existingPatterns.any { existing ->
            existing.equals(normalized, ignoreCase = true) ||
                normalize(existing)?.equals(normalized, ignoreCase = true) == true
        }
    }

    private fun normalizeHost(value: String): String? {
        val candidate = value.trim()
        if (candidate.isEmpty() || candidate.contains('*')) {
            return null
        }
        return HostParser.extractHost(candidate)?.lowercase()
    }
}
