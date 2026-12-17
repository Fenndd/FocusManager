using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FocusManager.Core.Protection.Levels;

namespace FocusManager.Core.Protection.Challenges;

public enum CodeVerificationStatus
{
    Match,
    Mismatch,

    /// <summary>The stored <c>hashAlgorithm</c> is not implemented, for example <c>argon2id</c> or <c>scrypt</c>.</summary>
    UnsupportedAlgorithm,

    /// <summary>The stored hash or salt cannot be read; the host offers the recovery route.</summary>
    MalformedStoredHash
}

/// <summary>The outcome of a verification. The diagnostic is fixed text and never contains the entered code.</summary>
public sealed record CodeVerificationResult(CodeVerificationStatus Status, string Diagnostic)
{
    public bool IsMatch => Status == CodeVerificationStatus.Match;
}

public enum CodePolicyResult
{
    Valid,

    /// <summary>The code is empty.</summary>
    Empty,

    /// <summary>An all-digit code needs 4 to 12 digits (B4.1).</summary>
    NumericLength,
    TextLength
}

/// <summary>
/// Creates and verifies the stored form of a code (PROT-003, B4.1): PBKDF2 with HMAC-SHA-256 over the UTF-8 code, a
/// random per-code salt, and a fixed-time comparison. Stateless: wrong entries have no penalty, delay or lockout.
/// </summary>
/// <remarks>
/// <c>hashAlgorithm</c> is <see cref="Algorithm"/>, <c>salt</c> is the standard Base64
/// of the salt bytes, and <c>codeHash</c> is <c>pbkdf2-sha256$v1$i=&lt;iterations&gt;$&lt;Base64 of the derived key&gt;</c>,
/// so the parameters needed to verify travel inside the stored string. The code is never written to a result,
/// diagnostic or exception message.
/// </remarks>
public static class PasswordCodeHasher
{
    public const string Algorithm = "pbkdf2-sha256";

    public const int DefaultIterations = 600_000;

    public const int MaxIterations = 10_000_000;

    public const int SaltLength = 16;

    public const int KeyLength = 32;

    private const string FormatVersion = "v1";

    private const string IterationsPrefix = "i=";

    /// <summary>Checks a new code against B4.1: all-digit codes need 4 to 12 digits; longer digit strings use the text policy.</summary>
    public static CodePolicyResult ValidateNewCode(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (code.Length == 0)
        {
            return CodePolicyResult.Empty;
        }

        if (code.Length <= ProtectionLimits.NumericCodeMaxDigits && code.All(char.IsAsciiDigit))
        {
            return code.Length < ProtectionLimits.NumericCodeMinDigits ? CodePolicyResult.NumericLength : CodePolicyResult.Valid;
        }

        var length = code.EnumerateRunes().Take(ProtectionLimits.TextPasswordMaxLength + 1).Count();
        return length is < ProtectionLimits.TextPasswordMinLength or > ProtectionLimits.TextPasswordMaxLength
            ? CodePolicyResult.TextLength
            : CodePolicyResult.Valid;
    }

    /// <summary>Stores <paramref name="code"/> with a new random salt.</summary>
    public static PasswordProtectionConfig Create(string code, int iterations = DefaultIterations) =>
        Create(code, RandomNumberGenerator.GetBytes(SaltLength), iterations);

    /// <summary>Stores <paramref name="code"/> with the given salt (known-answer tests, migrations).</summary>
    public static PasswordProtectionConfig Create(string code, ReadOnlySpan<byte> salt, int iterations = DefaultIterations)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (ValidateNewCode(code) != CodePolicyResult.Valid)
        {
            throw new ArgumentException("Invalid code length.", nameof(code));
        }

        if (salt.Length == 0)
        {
            throw new ArgumentException("The salt must not be empty.", nameof(salt));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(iterations, MaxIterations);

        var key = DeriveKey(code, salt, iterations, KeyLength);
        return new PasswordProtectionConfig(
            string.Create(CultureInfo.InvariantCulture, $"{Algorithm}${FormatVersion}${IterationsPrefix}{iterations}${Convert.ToBase64String(key)}"),
            Algorithm,
            Convert.ToBase64String(salt));
    }

    /// <summary>PBKDF2 with HMAC-SHA-256 over the UTF-8 bytes of <paramref name="code"/>.</summary>
    public static byte[] DeriveKey(string code, ReadOnlySpan<byte> salt, int iterations, int length)
    {
        ArgumentNullException.ThrowIfNull(code);
        var password = Encoding.UTF8.GetBytes(code);
        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, length);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
        }
    }

    /// <summary>Verifies <paramref name="entered"/> against the stored parameters. Never throws for stored data.</summary>
    public static CodeVerificationResult Verify(PasswordProtectionConfig stored, string entered)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(entered);

        if (stored.HashAlgorithm is null)
        {
            return Malformed("The stored algorithm is missing.");
        }

        if (!string.Equals(stored.HashAlgorithm, Algorithm, StringComparison.Ordinal))
        {
            return new CodeVerificationResult(CodeVerificationStatus.UnsupportedAlgorithm, "The stored hash algorithm is not supported.");
        }

        if (!TryParse(stored, out var iterations, out var salt, out var expected))
        {
            return Malformed("The stored hash cannot be read.");
        }

        var actual = DeriveKey(entered, salt, iterations, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected)
            ? new CodeVerificationResult(CodeVerificationStatus.Match, "The code matches.")
            : new CodeVerificationResult(CodeVerificationStatus.Mismatch, "The code does not match.");
    }

    private static CodeVerificationResult Malformed(string diagnostic) =>
        new(CodeVerificationStatus.MalformedStoredHash, diagnostic);

    private static bool TryParse(PasswordProtectionConfig stored, out int iterations, out byte[] salt, out byte[] key)
    {
        iterations = 0;
        salt = [];
        key = [];
        if (stored.CodeHash is null || stored.Salt is null)
        {
            return false;
        }

        var parts = stored.CodeHash.Split('$');
        if (parts.Length != 4
            || !string.Equals(parts[0], Algorithm, StringComparison.Ordinal)
            || !string.Equals(parts[1], FormatVersion, StringComparison.Ordinal)
            || !parts[2].StartsWith(IterationsPrefix, StringComparison.Ordinal)
            || !int.TryParse(parts[2].AsSpan(IterationsPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out iterations)
            || iterations < 1
            || iterations > MaxIterations)
        {
            return false;
        }

        return TryDecode(stored.Salt, 1, 1024, out salt) && TryDecode(parts[3], 16, 128, out key);
    }

    private static bool TryDecode(string text, int minBytes, int maxBytes, out byte[] bytes)
    {
        bytes = [];
        var buffer = new byte[maxBytes + 3];
        if (text.Length == 0 || !Convert.TryFromBase64String(text, buffer, out var written) || written < minBytes || written > maxBytes)
        {
            return false;
        }

        bytes = buffer[..written];
        return true;
    }
}
