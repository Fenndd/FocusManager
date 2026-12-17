using System.Text;

namespace FocusManager.Core.Protection.Levels;

/// <summary>The four protection levels of a profile (PROT-001, F1), from weakest to strongest.</summary>
public enum ProtectionLevel
{
    Normal = 0,
    Friction = 1,
    Password = 2,
    Strict = 3
}

/// <summary>Period of the strict-level emergency exit allowance (PROT-005).</summary>
public enum EmergencyExitPeriod
{
    Day,
    Week
}

/// <summary>
/// Profile protection configuration, mirroring <c>ProtectionConfig</c> in <c>profile-data-model.schema.json</c>
/// (T021). The parameters of a level other than <see cref="Level"/> may be present and are then inactive.
/// </summary>
public sealed record ProtectionConfig(
    ProtectionLevel Level,
    FrictionConfig? Friction = null,
    PasswordProtectionConfig? Password = null,
    StrictProtectionConfig? Strict = null,
    bool WindowsAccountSwitchRestriction = false);

/// <summary>Friction parameters (PROT-002): a wait in seconds (0 means none) and/or a required phrase.</summary>
public sealed record FrictionConfig(int WaitSeconds, string? RequiredPhrase = null);

/// <summary>
/// Password parameters (PROT-003). The stored value is a salted hash; see <c>PasswordCodeHasher</c> for the
/// format. The text form never prints the hash or the salt.
/// </summary>
public sealed record PasswordProtectionConfig(string CodeHash, string HashAlgorithm, string Salt,
    int RecoveryWaitMinutes = ProtectionLimits.RecoveryWaitDefaultMinutes)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("HashAlgorithm = ").Append(HashAlgorithm).Append(", CodeHash = <redacted>, Salt = <redacted>");
        return true;
    }
}

/// <summary>Strict-level parameters (PROT-004, PROT-005, PROT-007, PROT-008).</summary>
public sealed record StrictProtectionConfig(
    bool UninstallProtectionConsent = false,
    bool BlockSystemSettings = false);

/// <summary>Emergency exit parameters (PROT-005); one setting per OS user and device.</summary>
public sealed record EmergencyExitConfig(
    bool Enabled = true,
    int MaxUsesPerPeriod = 1,
    EmergencyExitPeriod Period = EmergencyExitPeriod.Day,
    int DelayMinutes = 5);
