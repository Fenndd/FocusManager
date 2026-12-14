using System.Text.Json;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using Xunit;

namespace FocusManager.Core.Tests;

/// <summary>
/// Complete C# consumer of the shared cross-platform rule test vectors (T022, T109, ADR-0005).
/// Executes <c>site-matching.json</c>, <c>app-matching.json</c>, <c>folder-matching.json</c>,
/// and <c>empty-lists.json</c> against <see cref="RuleEvaluator"/> using both
/// <see cref="PathRules.Windows"/> and <see cref="PathRules.Unix"/>, and executes
/// <c>site-normalization.json</c> against <see cref="SiteInputNormalizer"/>.
/// </summary>
public sealed class SharedRuleVectorsTests
{
    private static readonly string[] MatchingSuites =
    [
        "site-matching.json",
        "app-matching.json",
        "folder-matching.json",
        "empty-lists.json"
    ];

    private static JsonElement LoadCases(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "test-vectors", fileName);
        Assert.True(File.Exists(path), $"Expected test vector file at '{path}'.");
        using var stream = File.OpenRead(path);
        return JsonDocument.Parse(stream).RootElement.GetProperty("cases").Clone();
    }

    private static PathRules ResolvePathRules(string pathStyle) =>
        pathStyle switch
        {
            "windows" => PathRules.Windows,
            "unix" => PathRules.Unix,
            _ => throw new InvalidOperationException($"Unsupported pathStyle '{pathStyle}'.")
        };

    public static TheoryData<string, string> MatchingVectorCases()
    {
        var data = new TheoryData<string, string>();
        foreach (var fileName in MatchingSuites)
        {
            foreach (var vector in LoadCases(fileName).EnumerateArray())
            {
                data.Add(fileName, vector.GetProperty("id").GetString()!);
            }
        }

        return data;
    }

    public static TheoryData<string> SiteNormalizationCaseIds()
    {
        var ids = new TheoryData<string>();
        foreach (var vector in LoadCases("site-normalization.json").EnumerateArray())
        {
            ids.Add(vector.GetProperty("id").GetString()!);
        }

        return ids;
    }

    [Theory]
    [MemberData(nameof(MatchingVectorCases))]
    public void MatchingVector_GivesExpectedDecision(string fileName, string id)
    {
        var vector = LoadCases(fileName)
            .EnumerateArray()
            .Single(x => x.GetProperty("id").GetString() == id);

        var kind = vector.GetProperty("kind").GetString()!;
        var input = vector.GetProperty("input").GetString()!;
        var expectedAllow = vector.GetProperty("expected").GetString() == "allow";
        var allowed = vector.GetProperty("allowed").EnumerateArray().ToList();

        switch (kind)
        {
            case "site":
            {
                var config = new WhitelistConfig
                {
                    AllowedSites = [.. allowed.Select(x => new AllowedSite("Site", x.GetProperty("pattern").GetString()!))]
                };

                // Site matching is OS-independent: verify identical results under both path rule sets.
                var windowsDecision = new RuleEvaluator(PathRules.Windows).EvaluateSiteOpen(input, config);
                var unixDecision = new RuleEvaluator(PathRules.Unix).EvaluateSiteOpen(input, config);

                Assert.Equal(expectedAllow, windowsDecision.IsAllowed);
                Assert.Equal(expectedAllow, unixDecision.IsAllowed);
                break;
            }
            case "app":
            {
                var pathRules = ResolvePathRules(vector.GetProperty("pathStyle").GetString()!);
                var config = new WhitelistConfig
                {
                    AllowedApps = [.. allowed.Select(x => new AllowedApp("App", x.GetProperty("path").GetString()!))]
                };

                var decision = new RuleEvaluator(pathRules).EvaluateApplicationStart(input, config);
                Assert.Equal(expectedAllow, decision.IsAllowed);
                break;
            }
            case "folder":
            {
                var pathRules = ResolvePathRules(vector.GetProperty("pathStyle").GetString()!);
                var config = new WhitelistConfig
                {
                    AllowedFolders =
                    [
                        .. allowed.Select(x => new AllowedFolder(
                            "Folder",
                            x.GetProperty("path").GetString()!,
                            x.GetProperty("includeSubfolders").GetBoolean()))
                    ]
                };

                var decision = new RuleEvaluator(pathRules).EvaluateFolderOpen(input, config);
                Assert.Equal(expectedAllow, decision.IsAllowed);
                break;
            }
            default:
                throw new InvalidOperationException($"Unsupported vector kind '{kind}' in '{fileName}'.");
        }
    }

    [Theory]
    [MemberData(nameof(SiteNormalizationCaseIds))]
    public void SiteNormalizationVector_MatchesSite003Reference(string id)
    {
        var vector = LoadCases("site-normalization.json")
            .EnumerateArray()
            .Single(x => x.GetProperty("id").GetString() == id);

        var kind = vector.GetProperty("kind").GetString()!;

        if (kind == "normalize")
        {
            var input = vector.GetProperty("input").GetString()!;
            var expectedValid = vector.GetProperty("expectedValid").GetBoolean();
            var expectedNormalized = vector.GetProperty("expectedNormalized").ValueKind == JsonValueKind.Null
                ? null
                : vector.GetProperty("expectedNormalized").GetString();

            var actualNormalized = SiteInputNormalizer.NormalizePattern(input);
            var actualValid = actualNormalized is not null;

            Assert.Equal(expectedValid, actualValid);
            Assert.Equal(expectedNormalized, actualNormalized);

            if (actualNormalized is not null)
            {
                // Cross-check that every valid normalized pattern is accepted by RuleEvaluator.
                var config = new WhitelistConfig { AllowedSites = [new AllowedSite("Site", actualNormalized)] };
                var probeHost = actualNormalized == "*"
                    ? "example.org"
                    : actualNormalized.StartsWith("*.", StringComparison.Ordinal)
                        ? actualNormalized[2..]
                        : actualNormalized;

                Assert.True(new RuleEvaluator(PathRules.Windows).EvaluateSiteOpen(probeHost, config).IsAllowed);
            }
        }
        else if (kind == "deduplicate")
        {
            var existing = vector.GetProperty("existing")
                .EnumerateArray()
                .Select(x => x.GetString()!)
                .ToList();
            var candidate = vector.GetProperty("candidate").GetString()!;
            var expectedNormalized = vector.GetProperty("expectedNormalized").ValueKind == JsonValueKind.Null
                ? null
                : vector.GetProperty("expectedNormalized").GetString();
            var expectedDuplicate = vector.GetProperty("expectedDuplicate").GetBoolean();
            var expectedAccepted = vector.GetProperty("expectedAccepted").GetBoolean();

            var normalized = SiteInputNormalizer.NormalizePattern(candidate);
            var isDuplicate = SiteInputNormalizer.IsDuplicate(candidate, existing);
            var accepted = normalized is not null && !isDuplicate;

            Assert.Equal(expectedNormalized, normalized);
            Assert.Equal(expectedDuplicate, isDuplicate);
            Assert.Equal(expectedAccepted, accepted);
        }
        else
        {
            throw new InvalidOperationException($"Unsupported site-normalization kind '{kind}'.");
        }
    }

    [Fact]
    public void AllSuites_AreNonEmptyAndHaveUniqueIds()
    {
        var allFiles = MatchingSuites.Append("site-normalization.json");
        foreach (var fileName in allFiles)
        {
            var cases = LoadCases(fileName).EnumerateArray().ToList();
            Assert.NotEmpty(cases);

            var ids = cases.Select(x => x.GetProperty("id").GetString()!).ToList();
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        }
    }
}
