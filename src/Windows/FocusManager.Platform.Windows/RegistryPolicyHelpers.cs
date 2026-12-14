using Microsoft.Win32;
using System.Runtime.Versioning;

namespace FocusManager.Platform.Windows;

[SupportedOSPlatform("windows")]
internal static class RegistryPolicyHelpers
{
    public static void ClearValues(RegistryKey key)
    {
        foreach (var valueName in key.GetValueNames())
        {
            key.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }

    public static void ClearKeyContents(RegistryKey key)
    {
        ClearValues(key);

        foreach (var subKeyName in key.GetSubKeyNames())
        {
            key.DeleteSubKeyTree(subKeyName, throwOnMissingSubKey: false);
        }
    }

    public static void TryDeleteSubKeyTree(RegistryKey parent, string subKeyName)
    {
        try
        {
            parent.DeleteSubKeyTree(subKeyName, throwOnMissingSubKey: false);
        }
        catch
        {
            // Best effort cleanup only.
        }
    }
}
