using System.Text.Json;
using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Rules;
using Xunit;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>
/// The state a profile vector case runs against: profiles in a store, the set of active profile IDs,
/// the essential-exception inputs and the evaluator for one platform.
/// </summary>
internal sealed class VectorWorld
{
    private readonly Dictionary<string, VectorProfile> _definitions = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _active = new(StringComparer.Ordinal);

    public VectorWorld(ProfilePlatform platform, string caseId)
    {
        Platform = platform;
        CaseId = caseId;
        Evaluator = new ProfileCompositionEvaluator(platform == ProfilePlatform.Windows ? PathRules.Windows : PathRules.Unix);
        Guard = new ActiveProfileEditGuard(Store);
    }

    public ProfilePlatform Platform { get; }

    public string CaseId { get; }

    public InMemoryProfileStore Store { get; } = new();

    public ActiveProfileEditGuard Guard { get; }

    public ProfileCompositionEvaluator Evaluator { get; }

    public EssentialExceptions Essentials { get; set; } = EssentialExceptions.None;

    public IReadOnlyCollection<string> ActiveIds => _active;

    public VectorProfile Definition(string profileId) => _definitions[profileId];

    /// <summary>Stores the profile directly (setup, not an edit) and makes it active when asked.</summary>
    public async Task AddAsync(VectorProfile profile, bool activate)
    {
        _definitions[profile.Id] = profile;
        await Store.SaveProfileAsync(profile.Build(Platform));
        if (activate)
        {
            _active.Add(profile.Id);
        }
    }

    public void Activate(string profileId)
    {
        Assert.True(_definitions.ContainsKey(profileId), $"{CaseId}: unknown profile '{profileId}'.");
        _active.Add(profileId);
    }

    public void Deactivate(string profileId)
    {
        Assert.True(_active.Remove(profileId), $"{CaseId}: profile '{profileId}' is not active.");
    }

    /// <summary>Replaces a profile definition after an accepted edit.</summary>
    public void Redefine(VectorProfile profile) => _definitions[profile.Id] = profile;

    public IReadOnlyList<ProfileRules> ActiveRules()
    {
        return [.. _active.Select(id => ProfileRulesReader.Read(Store.Get(id), Platform))];
    }

    public IReadOnlyList<string> StoredItems(string profileId, string category)
    {
        var rules = ProfileRulesReader.Read(Store.Get(profileId), Platform);
        return category switch
        {
            "app" or "application" => rules.Applications,
            "website" => rules.Websites,
            "folder" => [.. rules.Folders.Select(x => x.FolderPath)],
            _ => throw new InvalidOperationException($"{CaseId}: unknown category '{category}'.")
        };
    }

    /// <summary>Checks one access assertion or one query assertion against the current active set.</summary>
    public void Check(JsonElement assertion, string? defaultCategory = null)
    {
        var expected = assertion.GetProperty("expected");
        if (assertion.TryGetProperty("query", out var query))
        {
            Assert.Equal("restrictsWebsites", query.GetString());
            Assert.Equal(expected.GetBoolean(), ProfileCompositionEvaluator.RestrictsWebsites(ActiveRules()));
            return;
        }

        var category = assertion.TryGetProperty("category", out var categoryElement) ? categoryElement.GetString()! : defaultCategory ?? throw new InvalidDataException($"{CaseId}: assertion has no category.");
        var item = (assertion.TryGetProperty("input", out var input) ? input : assertion.GetProperty("item")).GetString()!;
        var rules = ActiveRules();
        var decision = category switch
        {
            "app" or "application" => Evaluator.EvaluateApplicationStart(item, rules, Essentials),
            "website" => Evaluator.EvaluateSiteOpen(item, rules),
            "folder" => Evaluator.EvaluateFolderOpen(item, rules),
            _ => throw new InvalidOperationException($"{CaseId}: unknown category '{category}'.")
        };

        var expectedAllow = expected.GetString() switch
        {
            "allow" => true,
            "deny" => false,
            var other => throw new InvalidOperationException($"{CaseId}: unknown expectation '{other}'.")
        };
        Assert.True(
            expectedAllow == decision.IsAllowed,
            $"{CaseId} [{Platform}] {category} '{item}': expected {(expectedAllow ? "allow" : "deny")}, got {(decision.IsAllowed ? "allow" : "deny")} ({decision.Reason}).");
    }
}
