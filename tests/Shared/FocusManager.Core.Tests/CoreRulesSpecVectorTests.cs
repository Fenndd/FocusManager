using System.Text.Json;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using Xunit;

namespace FocusManager.Core.Tests;

/// <summary>
/// Minimal consumer of <c>test-vectors/core-rules-spec.json</c> (T012; the complete loader is T022).
/// Verifies application and website rule vectors against <see cref="RuleEvaluator"/>.
/// </summary>
public sealed class CoreRulesSpecVectorTests
{
    private static JsonElement Cases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "test-vectors", "core-rules-spec.json");
        using var stream = File.OpenRead(path);
        return JsonDocument.Parse(stream).RootElement.GetProperty("cases").Clone();
    }

    public static TheoryData<string> CaseIds()
    {
        var ids = new TheoryData<string>();
        foreach (var vector in Cases().EnumerateArray())
        {
            ids.Add(vector.GetProperty("id").GetString()!);
        }

        return ids;
    }

    [Theory]
    [MemberData(nameof(CaseIds))]
    public void Vector_GivesTheExpectedDecision(string id)
    {
        var vector = Cases().EnumerateArray().Single(x => x.GetProperty("id").GetString() == id);
        var kind = vector.GetProperty("kind").GetString()!;
        var input = vector.GetProperty("input").GetString()!;
        var expectedAllow = vector.GetProperty("expected").GetString() == "allow";
        var allowed = vector.GetProperty("allowed").EnumerateArray().ToList();

        RuleDecision decision;
        if (kind == "app")
        {
            var pathStyle = vector.GetProperty("pathStyle").GetString()!;
            var pathRules = pathStyle switch
            {
                "windows" => PathRules.Windows,
                "unix" => PathRules.Unix,
                _ => throw new InvalidOperationException($"Unsupported pathStyle '{pathStyle}'.")
            };

            var config = new WhitelistConfig
            {
                AllowedApps = [.. allowed.Select(x => new AllowedApp("App", x.GetProperty("path").GetString()!))]
            };

            decision = new RuleEvaluator(pathRules).EvaluateApplicationStart(input, config);
        }
        else if (kind == "site")
        {
            var config = new WhitelistConfig
            {
                AllowedSites = [.. allowed.Select(x => new AllowedSite("Site", x.GetProperty("pattern").GetString()!))]
            };

            decision = new RuleEvaluator(PathRules.Windows).EvaluateSiteOpen(input, config);
        }
        else
        {
            throw new InvalidOperationException($"Unsupported vector kind '{kind}'.");
        }

        Assert.Equal(expectedAllow, decision.IsAllowed);
    }

    [Fact]
    public void Vectors_ArePresent()
    {
        Assert.NotEmpty(CaseIds());
    }
}
