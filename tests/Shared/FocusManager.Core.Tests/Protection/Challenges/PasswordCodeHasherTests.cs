using System.Security.Cryptography;
using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Levels;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Challenges;

/// <summary>T096: properties of the code hasher that are not known-answer vectors.</summary>
public sealed class PasswordCodeHasherTests
{
    [Theory]
    [InlineData(3)]
    [InlineData(65)]
    public void Create_RejectsInvalidLengthWithoutEchoingTheInput(int length)
    {
        var code = new string('x', length);
        var error = Assert.Throws<ArgumentException>(() => PasswordCodeHasher.Create(code));
        Assert.DoesNotContain(code, error.Message);
    }

    private const string Secret = "Tr0ub4dor&3-Secret-Code";

    [Fact]
    public void Create_UsesPerCodeSaltAndDefaultParameters()
    {
        var first = PasswordCodeHasher.Create(Secret);
        var second = PasswordCodeHasher.Create(Secret);

        Assert.Equal(PasswordCodeHasher.Algorithm, first.HashAlgorithm);
        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.CodeHash, second.CodeHash);
        Assert.Equal(PasswordCodeHasher.SaltLength, Convert.FromBase64String(first.Salt).Length);
        Assert.StartsWith("pbkdf2-sha256$v1$i=600000$", first.CodeHash, StringComparison.Ordinal);
        Assert.True(PasswordCodeHasher.Verify(first, Secret).IsMatch);
        Assert.True(PasswordCodeHasher.Verify(second, Secret).IsMatch);
        Assert.False(PasswordCodeHasher.Verify(first, Secret + "x").IsMatch);
    }

    [Fact]
    public void StoredForm_FitsTheSchemaLimits_AndNeverContainsThePlaintext()
    {
        var stored = PasswordCodeHasher.Create(Secret);

        Assert.InRange(stored.CodeHash.Length, 1, 512);
        Assert.InRange(stored.Salt.Length, 1, 256);
        Assert.DoesNotContain(Secret, stored.CodeHash);
        Assert.DoesNotContain(Secret, stored.Salt);
        Assert.DoesNotContain(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Secret)), stored.CodeHash);
    }

    [Fact]
    public void WrongEntries_HaveNoPenalty_AndTheCorrectCodeWorksImmediately()
    {
        var stored = PasswordCodeHasher.Create("246810", PasswordSalt(), iterations: 1000);

        for (var i = 0; i < 300; i++)
        {
            Assert.Equal(CodeVerificationStatus.Mismatch, PasswordCodeHasher.Verify(stored, $"{100000 + i}").Status);
        }

        Assert.Equal(CodeVerificationStatus.Match, PasswordCodeHasher.Verify(stored, "246810").Status);
    }

    [Fact]
    public void Plaintext_NeverAppearsInResultsDiagnosticsToStringOrExceptions()
    {
        var stored = PasswordCodeHasher.Create(Secret, PasswordSalt(), iterations: 1000);
        var texts = new List<string>();

        foreach (var candidate in new[]
                 {
                     stored,
                     stored with { HashAlgorithm = "argon2id" },
                     stored with { CodeHash = "garbage" },
                     stored with { Salt = "***" }
                 })
        {
            foreach (var entered in new[] { Secret, Secret + "x" })
            {
                var result = PasswordCodeHasher.Verify(candidate, entered);
                texts.Add(result.ToString());
                texts.Add(result.Diagnostic);
            }

            texts.Add(candidate.ToString());
        }

        AddException(texts, () => PasswordCodeHasher.Create(Secret, PasswordSalt(), iterations: 0));
        AddException(texts, () => PasswordCodeHasher.Create(Secret, PasswordSalt(), iterations: PasswordCodeHasher.MaxIterations + 1));
        AddException(texts, () => PasswordCodeHasher.Create(Secret, ReadOnlySpan<byte>.Empty));
        AddException(texts, () => PasswordCodeHasher.Create(null!));
        AddException(texts, () => PasswordCodeHasher.Verify(stored, null!));
        AddException(texts, () => PasswordCodeHasher.DeriveKey(Secret, PasswordSalt(), 1000, -1));

        Assert.NotEmpty(texts);
        Assert.All(texts, text => Assert.DoesNotContain(Secret, text));
        Assert.All(texts, text => Assert.DoesNotContain(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Secret)), text));
    }

    [Fact]
    public void Verify_NeverThrowsForDamagedStoredData()
    {
        var good = PasswordCodeHasher.Create("246810", PasswordSalt(), iterations: 1000);
        var damaged = new[]
        {
            good with { CodeHash = "" },
            good with { CodeHash = "$$$" },
            good with { CodeHash = new string('$', 600) },
            good with { Salt = new string('A', 4000) },
            good with { CodeHash = good.CodeHash.Replace("v1", "vé") },
            good with { CodeHash = $"pbkdf2-sha256$v1$i=1000${new string('A', 1000)}" },
            good with { CodeHash = null! },
            good with { Salt = null! },
            good with { HashAlgorithm = null! }
        };

        foreach (var candidate in damaged)
        {
            var status = PasswordCodeHasher.Verify(candidate, "246810").Status;
            Assert.Contains(status, new[] { CodeVerificationStatus.MalformedStoredHash, CodeVerificationStatus.UnsupportedAlgorithm });
        }
    }

    [Fact]
    public void Verify_ComparesInFixedTime_ThroughTheBaseLibrary()
    {
        // The comparison goes through CryptographicOperations.FixedTimeEquals; a key that differs only in the last
        // byte is rejected exactly like one that differs in the first.
        var salt = PasswordSalt();
        var key = PasswordCodeHasher.DeriveKey("246810", salt, 1000, PasswordCodeHasher.KeyLength);
        var lastByteOff = (byte[])key.Clone();
        lastByteOff[^1] ^= 1;
        var firstByteOff = (byte[])key.Clone();
        firstByteOff[0] ^= 1;
        PasswordProtectionConfig Stored(byte[] k) => new($"pbkdf2-sha256$v1$i=1000${Convert.ToBase64String(k)}", "pbkdf2-sha256", Convert.ToBase64String(salt));

        Assert.True(PasswordCodeHasher.Verify(Stored(key), "246810").IsMatch);
        Assert.Equal(CodeVerificationStatus.Mismatch, PasswordCodeHasher.Verify(Stored(lastByteOff), "246810").Status);
        Assert.Equal(CodeVerificationStatus.Mismatch, PasswordCodeHasher.Verify(Stored(firstByteOff), "246810").Status);
    }

    [Fact]
    public void Create_RejectsInvalidParameters()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordCodeHasher.Create("246810", PasswordSalt(), iterations: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordCodeHasher.Create("246810", PasswordSalt(), iterations: PasswordCodeHasher.MaxIterations + 1));
        Assert.Throws<ArgumentException>(() => PasswordCodeHasher.Create("246810", new byte[0], iterations: 1000));
        Assert.Throws<ArgumentNullException>(() => PasswordCodeHasher.Create(null!));
    }

    [Fact]
    public void ThirteenAndMoreDigits_AreNotAssertedHere()
    {
        // Open question in protection.md (T096): the behavior for 13+ digit entries is provisional and not a vector.
        Assert.Equal(CodePolicyResult.Valid, PasswordCodeHasher.ValidateNewCode("1234567890123x"));
    }

    private static byte[] PasswordSalt() => Enumerable.Range(1, 16).Select(x => (byte)x).ToArray();

    private static void AddException(List<string> texts, Action action)
    {
        var exception = Assert.ThrowsAny<Exception>(action);
        texts.Add(exception.ToString());
        texts.Add(exception.Message);
    }
}
