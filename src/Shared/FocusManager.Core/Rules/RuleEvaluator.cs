using System.Globalization;
using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;

namespace FocusManager.Core.Rules;

public sealed class RuleEvaluator
{
    private readonly IPathRules _pathRules;

    /// <summary>Creates an evaluator with explicit path semantics for the platform that hosts it.</summary>
    public RuleEvaluator(IPathRules pathRules)
    {
        _pathRules = pathRules ?? throw new ArgumentNullException(nameof(pathRules));
    }

    public RuleDecision EvaluateApplicationStart(string executablePath, WhitelistConfig config)
    {
        if (config.AllowedApps.Count == 0)
        {
            return RuleDecision.Allow();
        }

        var candidatePath = _pathRules.Normalize(executablePath);
        if (string.IsNullOrEmpty(candidatePath))
        {
            return RuleDecision.Deny("Application path is empty.");
        }

        foreach (var app in config.AllowedApps)
        {
            var allowedPath = _pathRules.Normalize(app.ExecutablePath);
            if (string.IsNullOrEmpty(allowedPath))
            {
                continue;
            }

            if (_pathRules.AreEqual(candidatePath, allowedPath))
            {
                return RuleDecision.Allow();
            }
        }

        return RuleDecision.Deny("Application is not present in whitelist.");
    }

    public RuleDecision EvaluateFolderOpen(string folderPath, WhitelistConfig config)
    {
        if (config.AllowedFolders.Count == 0)
        {
            return RuleDecision.Allow();
        }

        var candidatePath = _pathRules.Normalize(folderPath);
        var hasActiveRule = false;

        foreach (var folder in config.AllowedFolders)
        {
            var allowedPath = _pathRules.Normalize(folder.FolderPath);
            if (_pathRules.AreEqual(candidatePath, allowedPath))
            {
                return RuleDecision.Allow();
            }

            if (!folder.AllowSubfolders && _pathRules.IsImplicitNonRecursiveRoot(allowedPath))
            {
                continue;
            }

            hasActiveRule = true;

            if (folder.AllowSubfolders && _pathRules.IsChild(candidatePath, allowedPath))
            {
                return RuleDecision.Allow();
            }
        }

        return hasActiveRule
            ? RuleDecision.Deny("Folder is not present in whitelist.")
            : RuleDecision.Allow();
    }

    public bool AreFolderPathsEquivalent(string leftPath, string rightPath)
    {
        var normalizedLeft = _pathRules.Normalize(leftPath);
        var normalizedRight = _pathRules.Normalize(rightPath);

        return !string.IsNullOrEmpty(normalizedLeft)
            && !string.IsNullOrEmpty(normalizedRight)
            && _pathRules.AreEqual(normalizedLeft, normalizedRight);
    }

    public RuleDecision EvaluateSiteOpen(string urlOrHost, WhitelistConfig config)
    {
        if (config.AllowedSites.Count == 0)
        {
            return RuleDecision.Allow();
        }

        var host = ExtractHost(urlOrHost);
        if (string.IsNullOrWhiteSpace(host))
        {
            return RuleDecision.Deny("Host could not be parsed.");
        }

        foreach (var site in config.AllowedSites)
        {
            if (HostMatchesPattern(host, site.HostPattern))
            {
                return RuleDecision.Allow();
            }
        }

        return RuleDecision.Deny("Site is not present in whitelist.");
    }

    private static string ExtractHost(string urlOrHost)
    {
        var raw = (urlOrHost ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        if (!raw.Contains("://", StringComparison.Ordinal))
        {
            raw = "https://" + raw;
        }

        return Uri.TryCreate(raw, UriKind.Absolute, out var uri)
            ? uri.Host
            : string.Empty;
    }

    private static bool HostMatchesPattern(string host, string pattern)
    {
        var normalizedHost = host.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedHost))
        {
            return false;
        }

        var normalizedPattern = (pattern ?? string.Empty).Trim().ToLower(CultureInfo.InvariantCulture);

        if (string.IsNullOrWhiteSpace(normalizedPattern))
        {
            return false;
        }

        if (normalizedPattern == "*")
        {
            return true;
        }

        var domain = normalizedPattern.StartsWith("*.", StringComparison.Ordinal)
            ? normalizedPattern[2..].Trim()
            : normalizedPattern;

        if (domain.Contains("://", StringComparison.Ordinal)
            || domain.Contains('/', StringComparison.Ordinal)
            || domain.Contains(':', StringComparison.Ordinal))
        {
            domain = ExtractHost(domain).ToLowerInvariant();
        }

        domain = domain.Trim().TrimEnd('.');

        if (string.IsNullOrWhiteSpace(domain))
        {
            return false;
        }

        return string.Equals(normalizedHost, domain, StringComparison.Ordinal)
            || normalizedHost.EndsWith('.' + domain, StringComparison.Ordinal);
    }
}
