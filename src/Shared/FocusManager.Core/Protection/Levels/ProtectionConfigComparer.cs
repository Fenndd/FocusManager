namespace FocusManager.Core.Protection.Levels;

/// <summary>The net effect of a protection configuration change on protection (PROT-006).</summary>
public enum ProtectionChange
{
    Unchanged,
    Strengthened,
    Weakened,

    /// <summary>Some parameters became weaker and others stronger.</summary>
    Mixed
}

/// <summary>
/// Classifies a change between two protection configurations as weakening, strengthening, mixed or neither.
/// Informational (warnings, sync review): B1 already rejects every change to an active profile, and the change
/// gates nothing for an inactive one. Only the effective level's parameters are compared; changing only the
/// phrase text or the stored code is neither stronger nor weaker.
/// </summary>
public static class ProtectionConfigComparer
{
    public static ProtectionChange Compare(ProtectionConfig before, ProtectionConfig after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var weaker = false;
        var stronger = false;

        void Order(bool beforeStronger, bool afterStronger)
        {
            if (beforeStronger == afterStronger)
            {
                return;
            }

            if (afterStronger)
            {
                stronger = true;
            }
            else
            {
                weaker = true;
            }
        }

        void Number(long beforeValue, long afterValue, bool higherIsStronger)
        {
            if (beforeValue == afterValue)
            {
                return;
            }

            var afterIsStronger = (afterValue > beforeValue) == higherIsStronger;
            Order(!afterIsStronger, afterIsStronger);
        }

        if (before.Level != after.Level)
        {
            Number((int)before.Level, (int)after.Level, higherIsStronger: true);
        }
        else if (before.Level == ProtectionLevel.Friction)
        {
            var b = before.Friction ?? new FrictionConfig(0);
            var a = after.Friction ?? new FrictionConfig(0);
            Number(b.WaitSeconds, a.WaitSeconds, higherIsStronger: true);
            Number(HasPhrase(b) ? 1 : 0, HasPhrase(a) ? 1 : 0, higherIsStronger: true);
        }
        else if (before.Level == ProtectionLevel.Strict)
        {
            var b = before.Strict ?? new StrictProtectionConfig(new EmergencyExitConfig());
            var a = after.Strict ?? new StrictProtectionConfig(new EmergencyExitConfig());
            Number(b.EmergencyExit.Enabled ? 0 : 1, a.EmergencyExit.Enabled ? 0 : 1, higherIsStronger: true);
            if (b.EmergencyExit.Enabled && a.EmergencyExit.Enabled)
            {
                // Allowed exits per week: fewer is stronger; a longer delay is stronger.
                Number(UsesPerWeek(b.EmergencyExit), UsesPerWeek(a.EmergencyExit), higherIsStronger: false);
                Number(b.EmergencyExit.DelayMinutes, a.EmergencyExit.DelayMinutes, higherIsStronger: true);
            }

            Number(b.UninstallProtectionConsent ? 1 : 0, a.UninstallProtectionConsent ? 1 : 0, higherIsStronger: true);
            Number(b.BlockSystemSettings ? 1 : 0, a.BlockSystemSettings ? 1 : 0, higherIsStronger: true);
        }

        Number(before.WindowsAccountSwitchRestriction ? 1 : 0, after.WindowsAccountSwitchRestriction ? 1 : 0, higherIsStronger: true);

        return (weaker, stronger) switch
        {
            (true, true) => ProtectionChange.Mixed,
            (true, false) => ProtectionChange.Weakened,
            (false, true) => ProtectionChange.Strengthened,
            _ => ProtectionChange.Unchanged
        };
    }

    private static bool HasPhrase(FrictionConfig config) => !string.IsNullOrWhiteSpace(config.RequiredPhrase);

    private static long UsesPerWeek(EmergencyExitConfig config) =>
        (long)config.MaxUsesPerPeriod * (config.Period == EmergencyExitPeriod.Day ? 7 : 1);
}
