namespace FocusManager.Core.Profiles.Composition;

/// <summary>
/// The platform whose entries of the <c>platformRules</c> section a profile reader extracts (PRF-006).
/// </summary>
public enum ProfilePlatform
{
    Windows,
    Linux,
    Android
}

public static class ProfilePlatformKeys
{
    /// <summary>The <c>platformRules</c> property name of <paramref name="platform"/>.</summary>
    public static string ToKey(this ProfilePlatform platform) => platform switch
    {
        ProfilePlatform.Windows => "windows",
        ProfilePlatform.Linux => "linux",
        ProfilePlatform.Android => "android",
        _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, "Unknown profile platform.")
    };

    /// <summary>Parses <c>windows</c>, <c>linux</c> or <c>android</c>; returns false for any other text.</summary>
    public static bool TryParse(string? key, out ProfilePlatform platform)
    {
        switch (key)
        {
            case "windows":
                platform = ProfilePlatform.Windows;
                return true;
            case "linux":
                platform = ProfilePlatform.Linux;
                return true;
            case "android":
                platform = ProfilePlatform.Android;
                return true;
            default:
                platform = default;
                return false;
        }
    }
}
