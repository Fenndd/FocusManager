using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Tests.Protection.Levels;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Challenges;

/// <summary>T096: PBKDF2-SHA256 known answers, creation, verification and code policy vectors.</summary>
public sealed class PasswordCodeVectorTests
{
    public static TheoryData<string> DerivationIds() => ProtectionVectors.Ids("codeDerivation");

    public static TheoryData<string> CreationIds() => ProtectionVectors.Ids("codeCreation");

    public static TheoryData<string> VerificationIds() => ProtectionVectors.Ids("codeVerification");

    public static TheoryData<string> PolicyIds() => ProtectionVectors.Ids("codePolicy");

    [Theory]
    [MemberData(nameof(DerivationIds))]
    public void KnownAnswer_Pbkdf2Sha256(string id)
    {
        var vector = ProtectionVectors.Case("codeDerivation", id);

        var key = PasswordCodeHasher.DeriveKey(
            vector.GetProperty("code").GetString()!,
            Convert.FromBase64String(vector.GetProperty("saltBase64").GetString()!),
            vector.GetProperty("iterations").GetInt32(),
            vector.GetProperty("lengthBytes").GetInt32());

        Assert.Equal(vector.GetProperty("expectedHex").GetString(), Convert.ToHexString(key).ToLowerInvariant());
    }

    [Theory]
    [MemberData(nameof(CreationIds))]
    public void Create_ReproducesStoredForm(string id)
    {
        var vector = ProtectionVectors.Case("codeCreation", id);

        var stored = PasswordCodeHasher.Create(
            vector.GetProperty("code").GetString()!,
            Convert.FromBase64String(vector.GetProperty("saltBase64").GetString()!),
            vector.GetProperty("iterations").GetInt32());

        Assert.Equal(ProtectionVectors.ReadStored(vector.GetProperty("expectedStored")), stored);
    }

    [Theory]
    [MemberData(nameof(VerificationIds))]
    public void Verify_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("codeVerification", id);
        var stored = ProtectionVectors.ReadStored(vector.GetProperty("stored"));
        var entered = vector.GetProperty("entered").GetString()!;

        var result = PasswordCodeHasher.Verify(stored, entered);

        Assert.Equal(ProtectionVectors.Enum<CodeVerificationStatus>(vector, "expected"), result.Status);
        Assert.Equal(result.Status == CodeVerificationStatus.Match, result.IsMatch);
        if (entered.Length > 0)
        {
            Assert.DoesNotContain(entered, result.Diagnostic);
            Assert.DoesNotContain(entered, result.ToString());
        }
    }

    [Theory]
    [MemberData(nameof(PolicyIds))]
    public void CodePolicy_MatchesVector(string id)
    {
        var vector = ProtectionVectors.Case("codePolicy", id);

        Assert.Equal(
            ProtectionVectors.Enum<CodePolicyResult>(vector, "expected"),
            PasswordCodeHasher.ValidateNewCode(vector.GetProperty("code").GetString()!));
    }

    [Fact]
    public void VerificationVectors_IncludeKnownAnswerWrongCodeAndUnsupportedAlgorithm()
    {
        var ids = ProtectionVectors.IdList("codeVerification").ToHashSet();
        Assert.Superset(new HashSet<string> { "numeric-code-correct", "numeric-code-wrong", "unsupported-argon2id", "unsupported-scrypt" }, ids);
        Assert.NotEmpty(ProtectionVectors.IdList("codeDerivation"));
    }
}
