using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;

namespace FocusManager.Core.Profiles.Composition;

/// <summary>
/// Decides application, website and folder access from the set of active profiles (PRF-005, L1).
/// </summary>
/// <remarks>
/// Each category is evaluated independently. A profile with an empty list in the category contributes
/// no restriction (PRF-004). Nonempty allowlists intersect: the item must be allowed by every one.
/// Nonempty blocklists union: an item named by any one is denied. A block from any profile wins over
/// a permission from another. With no active profile, nothing is restricted (SM-004).
/// <para>
/// Matching reuses <see cref="RuleEvaluator"/> for applications, websites and allowlist folders, so
/// the existing allowlist results are unchanged. Application and folder paths follow the
/// <see cref="IPathRules"/> supplied by the host platform; website matching is platform independent.
/// </para>
/// <para>
/// Not specified, and not covered by shared vectors (T032 question Q1): a blocklist folder entry that
/// targets the system drive root and the blocklist FLD-005 fallback. Such an entry is matched like any
/// other blocklist folder entry here.
/// </para>
/// </remarks>
public sealed class ProfileCompositionEvaluator
{
    private readonly IPathRules _pathRules;
    private readonly RuleEvaluator _rules;

    public ProfileCompositionEvaluator(IPathRules pathRules)
    {
        _pathRules = pathRules ?? throw new ArgumentNullException(nameof(pathRules));
        _rules = new RuleEvaluator(pathRules);
    }

    /// <summary>
    /// Decides whether an application may start. <paramref name="essentials"/> supplies the Protected
    /// System Components, which are allowed in every mode (APP-005), and the enabled ordinary defaults,
    /// which supplement nonempty allowlists but never cancel a block (APP-007, L6).
    /// </summary>
    public RuleDecision EvaluateApplicationStart(
        string applicationIdentity,
        IEnumerable<ProfileRules> activeProfiles,
        EssentialExceptions? essentials = null)
    {
        ArgumentNullException.ThrowIfNull(activeProfiles);
        essentials ??= EssentialExceptions.None;
        var profiles = activeProfiles.ToList();

        if (MatchesApplication(applicationIdentity, essentials.ProtectedSystemComponents))
        {
            return RuleDecision.Allow("Protected system component.");
        }

        foreach (var profile in profiles.Where(x => x.Mode == ProfileMode.Blocklist && x.Applications.Count > 0))
        {
            if (MatchesApplication(applicationIdentity, profile.Applications))
            {
                return RuleDecision.Deny($"Application is blocked by profile '{profile.ProfileId}'.");
            }
        }

        foreach (var profile in profiles.Where(x => x.Mode == ProfileMode.Allowlist && x.Applications.Count > 0))
        {
            var permitted = profile.Applications.Concat(essentials.EnabledDefaultExceptions).ToList();
            if (!MatchesApplication(applicationIdentity, permitted))
            {
                return RuleDecision.Deny($"Application is not allowed by profile '{profile.ProfileId}'.");
            }
        }

        return RuleDecision.Allow();
    }

    /// <summary>Decides whether a website (URL or host) may be opened.</summary>
    public RuleDecision EvaluateSiteOpen(string urlOrHost, IEnumerable<ProfileRules> activeProfiles)
    {
        ArgumentNullException.ThrowIfNull(activeProfiles);
        var profiles = activeProfiles.ToList();

        foreach (var profile in profiles.Where(x => x.Mode == ProfileMode.Blocklist && x.Websites.Count > 0))
        {
            if (MatchesSite(urlOrHost, profile.Websites))
            {
                return RuleDecision.Deny($"Site is blocked by profile '{profile.ProfileId}'.");
            }
        }

        foreach (var profile in profiles.Where(x => x.Mode == ProfileMode.Allowlist && x.Websites.Count > 0))
        {
            if (!MatchesSite(urlOrHost, profile.Websites))
            {
                return RuleDecision.Deny($"Site is not allowed by profile '{profile.ProfileId}'.");
            }
        }

        return RuleDecision.Allow();
    }

    /// <summary>
    /// Decides whether a folder may be opened. For an allowlist, the nonrecursive implicit system drive
    /// root alone does not restrict anything and stays accessible when folder rules apply (FLD-004, N2).
    /// </summary>
    public RuleDecision EvaluateFolderOpen(string folderPath, IEnumerable<ProfileRules> activeProfiles)
    {
        ArgumentNullException.ThrowIfNull(activeProfiles);
        var profiles = activeProfiles.ToList();
        var candidate = _pathRules.Normalize(folderPath);

        foreach (var profile in profiles.Where(x => x.Mode == ProfileMode.Blocklist && x.Folders.Count > 0))
        {
            if (profile.Folders.Any(folder => BlocksFolder(candidate, folder)))
            {
                return RuleDecision.Deny($"Folder is blocked by profile '{profile.ProfileId}'.");
            }
        }

        foreach (var profile in profiles.Where(x => x.Mode == ProfileMode.Allowlist && x.Folders.Count > 0))
        {
            var config = new WhitelistConfig
            {
                AllowedFolders = [.. profile.Folders.Select(x => new AllowedFolder(x.FolderPath, x.FolderPath, x.IncludeSubfolders))]
            };

            var decision = _rules.EvaluateFolderOpen(folderPath, config);
            var rootStaysAccessible = candidate.Length > 0 && _pathRules.IsImplicitNonRecursiveRoot(candidate);
            if (!decision.IsAllowed && !rootStaysAccessible)
            {
                return RuleDecision.Deny($"Folder is not allowed by profile '{profile.ProfileId}'.");
            }
        }

        return RuleDecision.Allow();
    }

    /// <summary>
    /// Whether any active profile restricts websites, in either mode. A consumer that gets true must
    /// block unsupported browsers as applications for the session (SITE-006).
    /// </summary>
    public static bool RestrictsWebsites(IEnumerable<ProfileRules> activeProfiles)
    {
        ArgumentNullException.ThrowIfNull(activeProfiles);
        return activeProfiles.Any(x => x.Websites.Count > 0);
    }

    private bool MatchesApplication(string identity, IEnumerable<string> entries)
    {
        var config = new WhitelistConfig { AllowedApps = [.. entries.Select(x => new AllowedApp(x, x))] };
        return config.AllowedApps.Count > 0 && _rules.EvaluateApplicationStart(identity, config).IsAllowed;
    }

    private bool MatchesSite(string urlOrHost, IEnumerable<string> patterns)
    {
        var config = new WhitelistConfig { AllowedSites = [.. patterns.Select(x => new AllowedSite(x, x))] };
        return config.AllowedSites.Count > 0 && _rules.EvaluateSiteOpen(urlOrHost, config).IsAllowed;
    }

    private bool BlocksFolder(string normalizedCandidate, ProfileFolderRule folder)
    {
        var entry = _pathRules.Normalize(folder.FolderPath);
        if (normalizedCandidate.Length == 0 || entry.Length == 0)
        {
            return false;
        }

        return _pathRules.AreEqual(normalizedCandidate, entry)
            || (folder.IncludeSubfolders && _pathRules.IsChild(normalizedCandidate, entry));
    }
}
