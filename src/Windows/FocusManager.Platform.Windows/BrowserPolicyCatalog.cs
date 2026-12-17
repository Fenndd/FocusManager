namespace FocusManager.Platform.Windows;

public enum BrowserPolicyKind
{
    Chromium,
    Firefox
}

public sealed record SupportedBrowserDefinition(
    string Id,
    string DisplayName,
    BrowserPolicyKind PolicyKind,
    string PolicyRegistryPath,
    IReadOnlyList<string> ExecutableNames);

public sealed record UnsupportedBrowserDefinition(
    string Id,
    string DisplayName,
    string ExecutableName,
    IReadOnlyList<string>? RequiredDirectoryNames = null);

internal sealed record BrowserPolicyCandidate(
    string Id,
    string DisplayName,
    BrowserPolicyKind PolicyKind,
    string PolicyRegistryPath);

/// <summary>
/// Data-driven catalog of supported Windows browser policy targets (SITE-005)
/// and known unsupported browser executables blocked during site-restricted sessions (SITE-006).
/// </summary>
public static class BrowserPolicyCatalog
{
    // ADR-0011 / T086: an isolated candidate, not an active Chromium policy target.
    // The existing executable fallback remains in place until T086 completes live qualification.
    internal static BrowserPolicyCandidate OperaCandidate { get; } = new(
        "opera", "Opera / Opera GX", BrowserPolicyKind.Chromium, @"Software\Policies\OperaSoftware\Opera");

    public static IReadOnlyList<SupportedBrowserDefinition> SupportedBrowsers { get; } =
    [
        new(
            Id: "chrome",
            DisplayName: "Google Chrome",
            PolicyKind: BrowserPolicyKind.Chromium,
            PolicyRegistryPath: @"Software\Policies\Google\Chrome",
            ExecutableNames: ["chrome.exe"]),
        new(
            Id: "edge",
            DisplayName: "Microsoft Edge",
            PolicyKind: BrowserPolicyKind.Chromium,
            PolicyRegistryPath: @"Software\Policies\Microsoft\Edge",
            ExecutableNames: ["msedge.exe"]),
        new(
            Id: "brave",
            DisplayName: "Brave",
            PolicyKind: BrowserPolicyKind.Chromium,
            PolicyRegistryPath: @"Software\Policies\BraveSoftware\Brave",
            ExecutableNames: ["brave.exe"]),
        new(
            Id: "vivaldi",
            DisplayName: "Vivaldi",
            PolicyKind: BrowserPolicyKind.Chromium,
            PolicyRegistryPath: @"Software\Policies\Vivaldi",
            ExecutableNames: ["vivaldi.exe"]),
        new(
            Id: "chromium",
            DisplayName: "Chromium",
            PolicyKind: BrowserPolicyKind.Chromium,
            PolicyRegistryPath: @"Software\Policies\Chromium",
            ExecutableNames: ["chromium.exe"]),
        new(
            Id: "firefox",
            DisplayName: "Mozilla Firefox",
            PolicyKind: BrowserPolicyKind.Firefox,
            PolicyRegistryPath: @"Software\Policies\Mozilla\Firefox",
            ExecutableNames: ["firefox.exe"])
    ];

    /// <summary>
    /// Known Windows browsers outside <see cref="SupportedBrowsers"/>.
    /// Opera remains blocked under SITE-006 until T086 implements and verifies ADR-0011.
    /// </summary>
    public static IReadOnlyList<UnsupportedBrowserDefinition> UnsupportedBrowsers { get; } =
    [
        new("opera", "Opera", "opera.exe"),
        new(
            Id: "opera-launcher",
            DisplayName: "Opera",
            ExecutableName: "launcher.exe",
            RequiredDirectoryNames: ["opera", "opera gx", "opera beta", "opera developer", "opera air", "opera stable"]),
        new("iexplore", "Internet Explorer", "iexplore.exe"),
        new("waterfox", "Waterfox", "waterfox.exe"),
        new("librewolf", "LibreWolf", "librewolf.exe"),
        new("floorp", "Floorp", "floorp.exe"),
        new("palemoon", "Pale Moon", "palemoon.exe"),
        new("basilisk", "Basilisk", "basilisk.exe"),
        new("seamonkey", "SeaMonkey", "seamonkey.exe"),
        new("tor", "Tor", "tor.exe"),
        new("thorium", "Thorium", "thorium.exe"),
        new("arc", "Arc", "arc.exe"),
        new("zen", "Zen Browser", "zen.exe"),
        new("duckduckgo", "DuckDuckGo", "duckduckgo.exe"),
        new("maxthon", "Maxthon", "maxthon.exe"),
        new("ucbrowser", "UC Browser", "ucbrowser.exe"),
        new("iron", "SRWare Iron", "iron.exe"),
        new("slimjet", "Slimjet", "slimjet.exe"),
        new("epic", "Epic Privacy Browser", "epic.exe"),
        new("falkon", "Falkon", "falkon.exe"),
        new("midori", "Midori", "midori.exe"),
        new(
            Id: "yandex",
            DisplayName: "Yandex Browser",
            ExecutableName: "browser.exe",
            RequiredDirectoryNames: ["yandex", "yandexbrowser"])
    ];

    private static readonly HashSet<string> SupportedExecutableNames = SupportedBrowsers
        .SelectMany(browser => browser.ExecutableNames)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsSupportedBrowserExecutable(string? executablePath)
    {
        var fileName = ExtractFileName(executablePath);
        return !string.IsNullOrEmpty(fileName) && SupportedExecutableNames.Contains(fileName);
    }

    public static bool IsUnsupportedBrowserExecutable(string? executablePath)
    {
        return TryMatchUnsupportedBrowser(executablePath, out _);
    }

    public static bool TryMatchUnsupportedBrowser(string? executablePath, out UnsupportedBrowserDefinition? match)
    {
        match = null;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        var cleaned = executablePath.Trim().Trim('"');
        var fileName = ExtractFileName(cleaned);
        if (string.IsNullOrEmpty(fileName) || SupportedExecutableNames.Contains(fileName))
        {
            return false;
        }

        foreach (var candidate in UnsupportedBrowsers)
        {
            if (!string.Equals(fileName, candidate.ExecutableName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (candidate.RequiredDirectoryNames is null || candidate.RequiredDirectoryNames.Count == 0)
            {
                match = candidate;
                return true;
            }

            if (ContainsAnyDirectorySegment(cleaned, candidate.RequiredDirectoryNames))
            {
                match = candidate;
                return true;
            }
        }

        return false;
    }

    private static string ExtractFileName(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return string.Empty;
        }

        var cleaned = executablePath.Trim().Trim('"').Replace('/', '\\');
        var fileName = Path.GetFileName(cleaned);
        return string.IsNullOrWhiteSpace(fileName) ? cleaned : fileName;
    }

    private static bool ContainsAnyDirectorySegment(string path, IReadOnlyList<string> requiredDirectoryNames)
    {
        var normalized = path.Replace('/', '\\');
        var directory = Path.GetDirectoryName(normalized);
        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        var segments = directory.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            foreach (var required in requiredDirectoryNames)
            {
                if (string.Equals(segment, required, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
