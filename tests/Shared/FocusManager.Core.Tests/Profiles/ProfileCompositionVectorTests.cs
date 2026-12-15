using System.Text.Json;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using Xunit;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>
/// Runs every case kind of <c>test-vectors/profile-composition.json</c> (T128) against
/// <see cref="ProfileCompositionEvaluator"/> and <see cref="ActiveProfileEditGuard"/>.
/// </summary>
public sealed class ProfileCompositionVectorTests
{
    private const string Suite = "profile-composition";

    private static readonly string[] KnownKinds = ["evaluate", "evaluate-multi-category", "transition", "transition-sequence"];

    private static JsonElement Root() => VectorFile.Load(VectorFile.DefaultPath("profile-composition.json"), Suite);

    public static TheoryData<string> CaseIds()
    {
        var ids = new TheoryData<string>();
        foreach (var vector in Root().GetProperty("cases").EnumerateArray())
        {
            ids.Add(vector.GetProperty("id").GetString()!);
        }

        return ids;
    }

    [Theory]
    [MemberData(nameof(CaseIds))]
    public async Task Case_Passes(string id)
    {
        var vector = Root().GetProperty("cases").EnumerateArray().Single(x => x.GetProperty("id").GetString() == id);
        await RunCaseAsync(vector);
    }

    [Fact]
    public void Suite_CoversEveryKind()
    {
        var kinds = Root().GetProperty("cases").EnumerateArray().Select(x => x.GetProperty("kind").GetString()!).ToHashSet();
        Assert.Subset(kinds, KnownKinds.ToHashSet());
        Assert.Subset(KnownKinds.ToHashSet(), kinds);
    }

    [Fact]
    public void MissingFile_Fails()
    {
        Assert.Throws<FileNotFoundException>(() => VectorFile.Load(VectorFile.DefaultPath("no-such-suite.json"), Suite));
    }

    [Fact]
    public void UnknownVersion_Fails()
    {
        var json = File.ReadAllText(VectorFile.DefaultPath("profile-composition.json")).Replace("\"version\": 1", "\"version\": 2", StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => VectorFile.Parse(json, Suite));
    }

    [Fact]
    public async Task UnknownKind_Fails()
    {
        using var document = JsonDocument.Parse("""{ "id": "x", "kind": "evaluate-everything", "category": "website", "activeProfiles": [], "assertions": [] }""");

        await Assert.ThrowsAsync<InvalidDataException>(() => RunCaseAsync(document.RootElement));
    }

    private static async Task RunCaseAsync(JsonElement vector)
    {
        var id = vector.GetProperty("id").GetString()!;
        var kind = vector.GetProperty("kind").GetString();
        if (kind is null || !KnownKinds.Contains(kind))
        {
            throw new InvalidDataException($"Case '{id}' has an unknown kind '{kind}'.");
        }

        var profilesProperty = kind.StartsWith("transition", StringComparison.Ordinal) ? "initialActiveProfiles" : "activeProfiles";
        var variants = ProtectionVariants(vector.GetProperty(profilesProperty));
        foreach (var levels in variants)
        {
            // Abstract identifiers do not depend on the platform; the Windows entries carry them.
            var world = new VectorWorld(ProfilePlatform.Windows, $"{id}/{string.Join(",", levels.Values)}");
            var category = vector.TryGetProperty("category", out var categoryElement) ? categoryElement.GetString()! : null;
            foreach (var profile in vector.GetProperty(profilesProperty).EnumerateArray())
            {
                await world.AddAsync(ReadProfile(profile, levels[profile.GetProperty("id").GetString()!], category), activate: true);
            }

            switch (kind)
            {
                case "evaluate":
                    CheckAll(world, vector.GetProperty("assertions"), category);
                    break;
                case "evaluate-multi-category":
                    CheckAll(world, vector.GetProperty("assertions"), null);
                    break;
                case "transition":
                    CheckAll(world, vector.GetProperty("beforeAssertions"), category);
                    await ApplyAsync(world, vector.GetProperty("action"), category!);
                    CheckAll(world, vector.GetProperty("afterAssertions"), category);
                    break;
                case "transition-sequence":
                    CheckAll(world, vector.GetProperty("beforeAssertions"), category);
                    foreach (var step in vector.GetProperty("steps").EnumerateArray())
                    {
                        await ApplyAsync(world, step.GetProperty("action"), category!);
                        CheckAll(world, step.GetProperty("afterAssertions"), category);
                    }

                    break;
            }
        }
    }

    /// <summary>
    /// The protection levels to run: one variant per entry of a <c>protectionLevels</c> array, where
    /// the profile with that array takes the level; other profiles keep their own level.
    /// </summary>
    private static List<Dictionary<string, string>> ProtectionVariants(JsonElement profiles)
    {
        var parameterized = profiles.EnumerateArray().Where(x => x.TryGetProperty("protectionLevels", out _)).ToList();
        Assert.True(parameterized.Count <= 1, "At most one profile per case may list protectionLevels.");

        var levels = parameterized.Count == 0
            ? [null]
            : parameterized[0].GetProperty("protectionLevels").EnumerateArray().Select(x => x.GetString()).ToList();
        var variants = new List<Dictionary<string, string>>();
        foreach (var level in levels)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var profile in profiles.EnumerateArray())
            {
                map[profile.GetProperty("id").GetString()!] = profile.TryGetProperty("protectionLevels", out _)
                    ? level!
                    : profile.TryGetProperty("protectionLevel", out var own) ? own.GetString()! : "normal";
            }

            variants.Add(map);
        }

        return variants;
    }

    private static VectorProfile ReadProfile(JsonElement profile, string level, string? caseCategory)
    {
        var mode = profile.GetProperty("mode").GetString() switch
        {
            "allowlist" => ProfileMode.Allowlist,
            "blocklist" => ProfileMode.Blocklist,
            var other => throw new InvalidDataException($"Unknown profile mode '{other}'.")
        };

        var result = new VectorProfile(profile.GetProperty("id").GetString()!, mode, level);
        if (profile.TryGetProperty("items", out var items))
        {
            result = WithItems(result, caseCategory ?? throw new InvalidDataException("A profile with items needs a case category."), items);
        }

        if (profile.TryGetProperty("categories", out var categories))
        {
            foreach (var entry in categories.EnumerateObject())
            {
                result = WithItems(result, entry.Name, entry.Value);
            }
        }

        return result;
    }

    private static VectorProfile WithItems(VectorProfile profile, string category, JsonElement items)
    {
        var list = items.EnumerateArray().Select(x => x.GetString()!).ToList();
        return category switch
        {
            "website" => profile with { Websites = list },
            "app" => profile with { Applications = list },
            _ => throw new InvalidDataException($"Unknown category '{category}'.")
        };
    }

    private static void CheckAll(VectorWorld world, JsonElement assertions, string? category)
    {
        foreach (var assertion in assertions.EnumerateArray())
        {
            world.Check(assertion, category);
        }
    }

    private static async Task ApplyAsync(VectorWorld world, JsonElement action, string category)
    {
        var type = action.GetProperty("type").GetString();
        var profileId = action.GetProperty("profileId").GetString()!;
        switch (type)
        {
            case "endSession":
                world.Deactivate(profileId);
                break;
            case "startSession":
                world.Activate(profileId);
                break;
            case "extendSession":
            {
                // A session action is not a profile edit: it never reaches the guard or the store.
                var writes = world.Store.SaveCount;
                var before = world.Store.Get(profileId);
                Assert.True(action.GetProperty("expectedAccepted").GetBoolean());
                Assert.Equal(writes, world.Store.SaveCount);
                Assert.Same(before, world.Store.Get(profileId));
                AssertItems(world, profileId, category, action);
                break;
            }

            case "editProfile":
            {
                var before = world.Store.Get(profileId);
                var items = action.GetProperty("newItems").EnumerateArray().Select(x => x.GetString()!).ToList();
                var definition = world.Definition(profileId);
                var edited = category switch
                {
                    "website" => definition with { Websites = items },
                    "app" => definition with { Applications = items },
                    _ => throw new InvalidDataException($"Unknown category '{category}'.")
                };

                var result = await world.Guard.SaveProfileAsync(edited.Build(world.Platform, before.Revision + 1), world.ActiveIds);

                Assert.Equal(action.GetProperty("expectedAccepted").GetBoolean(), result.IsSaved);
                if (result.IsSaved)
                {
                    world.Redefine(edited);
                }
                else
                {
                    Assert.Same(before, world.Store.Get(profileId));
                    Assert.Equal(before.DocumentJson, world.Store.Get(profileId).DocumentJson);
                    Assert.Equal(before.Revision, world.Store.Get(profileId).Revision);
                }

                AssertItems(world, profileId, category, action);
                break;
            }

            default:
                throw new InvalidDataException($"Unknown action type '{type}'.");
        }
    }

    private static void AssertItems(VectorWorld world, string profileId, string category, JsonElement action)
    {
        var expected = action.GetProperty("expectedItemsAfter").EnumerateArray().Select(x => x.GetString()!).ToList();
        Assert.Equal(expected, world.StoredItems(profileId, category));
    }
}
