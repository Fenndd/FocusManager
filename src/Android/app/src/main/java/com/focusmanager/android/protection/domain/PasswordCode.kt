package com.focusmanager.android.protection.domain

import java.security.GeneralSecurityException
import java.security.MessageDigest
import java.security.SecureRandom
import java.util.Base64
import javax.crypto.Mac
import javax.crypto.spec.SecretKeySpec

enum class CodePolicyResult { Valid, Empty, NumericLength, TextLength }
enum class CodeVerification { Match, Mismatch, UnsupportedAlgorithm, MalformedStoredHash, Unavailable }

object PasswordCode {
    const val algorithm = "pbkdf2-sha256"
    const val defaultIterations = 600_000
    private const val maxIterations = 10_000_000
    private const val hashBlockLength = 32

    fun validateNewCode(code: String): CodePolicyResult = when {
        code.isEmpty() -> CodePolicyResult.Empty
        code.length <= 12 && code.all { it in '0'..'9' } ->
            if (code.length < 4) CodePolicyResult.NumericLength else CodePolicyResult.Valid
        code.codePointCount(0, code.length) !in 4..64 -> CodePolicyResult.TextLength
        else -> CodePolicyResult.Valid
    }

    fun create(code: String, iterations: Int = defaultIterations): PasswordConfig =
        create(code, ByteArray(16).also(SecureRandom()::nextBytes), iterations)

    fun create(code: String, salt: ByteArray, iterations: Int): PasswordConfig {
        require(validateNewCode(code) == CodePolicyResult.Valid) { "Invalid code length" }
        val key = deriveKey(code, salt, iterations, hashBlockLength)
        try {
            val encoder = Base64.getEncoder()
            return PasswordConfig("$algorithm\$v1\$i=$iterations\$${encoder.encodeToString(key)}",
                algorithm, encoder.encodeToString(salt))
        } finally {
            key.fill(0)
        }
    }

    fun verify(stored: PasswordConfig, entered: String): CodeVerification {
        val name = stored.hashAlgorithm ?: return CodeVerification.MalformedStoredHash
        if (name != algorithm) return CodeVerification.UnsupportedAlgorithm
        val raw = stored.codeHash ?: return CodeVerification.MalformedStoredHash
        val parts = raw.split('$', limit = 5)
        if (parts.size != 4 || parts[0] != algorithm || parts[1] != "v1" || !parts[2].startsWith("i=")) {
            return CodeVerification.MalformedStoredHash
        }
        val digits = parts[2].substring(2)
        val iterations = if (digits.all { it in '0'..'9' }) digits.toIntOrNull() else null
        if (iterations == null || iterations !in 1..maxIterations) return CodeVerification.MalformedStoredHash
        val salt = decode(stored.salt, 1, 1024) ?: return CodeVerification.MalformedStoredHash
        val expected = decode(parts[3], 16, 128) ?: return CodeVerification.MalformedStoredHash
        return try {
            val actual = deriveKey(entered, salt, iterations, expected.size)
            try {
                if (MessageDigest.isEqual(actual, expected)) CodeVerification.Match else CodeVerification.Mismatch
            } finally {
                actual.fill(0)
            }
        } catch (_: GeneralSecurityException) {
            CodeVerification.Unavailable
        } finally {
            expected.fill(0)
        }
    }

    internal fun deriveKey(code: String, salt: ByteArray, iterations: Int, length: Int): ByteArray {
        require(iterations in 1..maxIterations && salt.size in 1..1024 && length in 1..128) { "Invalid hash parameters" }
        // PBKDF2 uses UTF-8 bytes, not provider-specific password character conversion.
        val password = normalizedUtf8(code)
        val emptyKey = byteArrayOf(0) // HMAC empty key and one zero byte both zero-pad to the same block.
        val u = ByteArray(hashBlockLength)
        val sum = ByteArray(hashBlockLength)
        val counter = ByteArray(4)
        val result = ByteArray(length)
        try {
            val mac = Mac.getInstance("HmacSHA256")
            mac.init(SecretKeySpec(if (password.isEmpty()) emptyKey else password, "HmacSHA256"))
            var offset = 0
            var block = 0
            while (offset < length) {
                block++
                for (j in counter.indices) counter[j] = (block ushr (24 - 8 * j)).toByte()
                mac.update(salt)
                mac.update(counter)
                mac.doFinal(u, 0)
                u.copyInto(sum)
                repeat(iterations - 1) {
                    mac.update(u)
                    mac.doFinal(u, 0)
                    for (j in sum.indices) sum[j] = (sum[j].toInt() xor u[j].toInt()).toByte()
                }
                val take = minOf(sum.size, length - offset)
                sum.copyInto(result, offset, 0, take)
                offset += take
            }
            return result
        } catch (failure: GeneralSecurityException) {
            result.fill(0)
            throw failure
        } finally {
            password.fill(0)
            u.fill(0)
            sum.fill(0)
        }
    }

    private fun decode(value: String?, min: Int, max: Int): ByteArray? {
        if (value == null) return null
        val bound = (max + 2) / 3 * 4
        val clean = StringBuilder()
        for (c in value) {
            if (c == ' ' || c == '\r' || c == '\n' || c == '\t') continue
            if (clean.length == bound) return null
            clean.append(c)
        }
        if (clean.isEmpty() || clean.length % 4 != 0) return null
        return try {
            Base64.getDecoder().decode(clean.toString()).takeIf { it.size in min..max }
        } catch (_: IllegalArgumentException) {
            null
        }
    }

    /** .NET's UTF-8 replaces each unpaired surrogate with U+FFFD instead of JVM's default '?'. */
    private fun normalizedUtf8(code: String): ByteArray {
        var index = 0
        var checked = code
        while (index < code.length) {
            val c = code[index]
            if (c.isHighSurrogate() && index + 1 < code.length && code[index + 1].isLowSurrogate()) {
                index += 2
                continue
            }
            if (c.isSurrogate()) {
                checked = buildString(code.length) {
                    append(code, 0, index)
                    var i = index
                    while (i < code.length) {
                        val next = code[i++]
                        if (next.isHighSurrogate() && i < code.length && code[i].isLowSurrogate()) {
                            append(next)
                            append(code[i++])
                        } else append(if (next.isSurrogate()) '\uFFFD' else next)
                    }
                }
                break
            }
            index++
        }
        return checked.toByteArray(Charsets.UTF_8)
    }
}
