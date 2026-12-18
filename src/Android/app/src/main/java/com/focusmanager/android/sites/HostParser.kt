package com.focusmanager.android.sites

/**
 * Pure-string host extraction shared by [SiteInputNormalizer] and [SiteRuleMatcher].
 *
 * Mirrors the shared C# reference (`RuleEvaluator.ExtractHost` and `SiteInputNormalizer`)
 * without Android or JVM URI APIs so the shared `test-vectors/` run on the plain JVM.
 */
internal object HostParser {
    private const val SCHEME_SEPARATOR = "://"
    private const val MAX_HOST_LENGTH = 255
    private const val MAX_LABEL_LENGTH = 63

    /**
     * Extracts the host from a URL or a bare `host[:port][/path]` value.
     * Returns `null` when no valid host can be parsed. The host keeps its original case
     * and any single trailing FQDN dot; callers decide how to canonicalize it.
     */
    fun extractHost(urlOrHost: String?): String? {
        val raw = urlOrHost?.trim().orEmpty()
        if (raw.isEmpty() || raw.any(Char::isWhitespace)) {
            return null
        }

        val schemeIndex = raw.indexOf(SCHEME_SEPARATOR)
        val afterScheme = if (schemeIndex >= 0) {
            if (!isValidScheme(raw.substring(0, schemeIndex))) {
                return null
            }
            raw.substring(schemeIndex + SCHEME_SEPARATOR.length)
        } else {
            raw
        }

        val authorityEnd = afterScheme.indexOfFirst { it == '/' || it == '?' || it == '#' || it == '\\' }
        val authority = if (authorityEnd >= 0) afterScheme.substring(0, authorityEnd) else afterScheme
        val hostAndPort = authority.substringAfterLast('@')
        if (hostAndPort.isEmpty()) {
            return null
        }

        val host: String
        val portPart: String?
        if (hostAndPort.startsWith('[')) {
            val close = hostAndPort.indexOf(']')
            if (close < 0) {
                return null
            }
            host = hostAndPort.substring(0, close + 1)
            val rest = hostAndPort.substring(close + 1)
            portPart = when {
                rest.isEmpty() -> null
                rest.startsWith(':') -> rest.substring(1)
                else -> return null
            }
            if (!isValidIpv6Literal(host)) {
                return null
            }
        } else {
            val colon = hostAndPort.indexOf(':')
            host = if (colon >= 0) hostAndPort.substring(0, colon) else hostAndPort
            portPart = if (colon >= 0) hostAndPort.substring(colon + 1) else null
            if (!isValidDnsHost(host)) {
                return null
            }
        }

        if (portPart != null && !isValidPort(portPart)) {
            return null
        }

        return host
    }

    /** Validates a DNS name or IPv4 address, allowing one trailing FQDN dot. */
    fun isValidDnsHost(host: String): Boolean {
        val withoutTrailingDot = host.removeSuffix(".")
        if (withoutTrailingDot.isEmpty() || withoutTrailingDot.length > MAX_HOST_LENGTH) {
            return false
        }

        return withoutTrailingDot.split('.').all { label ->
            label.isNotEmpty() &&
                label.length <= MAX_LABEL_LENGTH &&
                !label.startsWith('-') &&
                !label.endsWith('-') &&
                label.all { it.isLetterOrDigit() || it == '-' || it == '_' }
        }
    }

    private fun isValidIpv6Literal(host: String): Boolean {
        val literal = host.substring(1, host.lastIndex)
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
            group.length in 1..4 && group.all { it in '0'..'9' || it in 'a'..'f' || it in 'A'..'F' }
        }
    }

    private fun isValidScheme(scheme: String): Boolean =
        scheme.isNotEmpty() &&
            scheme.first().isAsciiLetter() &&
            scheme.all { it.isAsciiLetter() || it.isDigit() || it == '+' || it == '-' || it == '.' }

    private fun isValidPort(port: String): Boolean =
        port.isEmpty() || (port.length <= 5 && port.all { it in '0'..'9' } && port.toInt() <= 65_535)

    private fun Char.isAsciiLetter(): Boolean = this in 'a'..'z' || this in 'A'..'Z'
}
