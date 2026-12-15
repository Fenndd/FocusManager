using System.Text.Json;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using Xunit;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>
/// Runs <c>test-vectors/profile-modes.json</c>: concrete application, website and folder identifiers
/// in both profile modes, mixed active profiles and essential-exception inputs. A case runs once for
/// every platform it lists; the Windows, Linux and Android entries are pure string logic and run on
/// any host.
/// </summary>
public sealed class ProfileModesVectorTests
{
    private const string Suite = "profile-modes";

    private static JsonElement Root() => VectorFile.Load(VectorFile.DefaultPath("profile-modes.json"), Suite);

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
    public void Case_IdsAreUnique_AndEveryCaseNamesKnownPlatforms()
    {
        var ids = new HashSet<string>();
        foreach (var vector in Root().GetProperty("cases").EnumerateArray())
        {
            Assert.True(ids.Add(vector.GetProperty("id").GetString()!));
            var platforms = vector.GetProperty("platforms").EnumerateArray().Select(x => x.GetString()).ToList();
            Assert.NotEmpty(platforms);
            Assert.All(platforms, x => Assert.True(ProfilePlatformKeys.TryParse(x, out _), $"Unknown platform '{x}'."));
        }
    }

    [Fact]
    public void Suite_CoversBothModesAndEveryCategoryOnEveryDesktopStyle()
    {
        var cases = Root().GetProperty("cases").EnumerateArray().ToList();
        var coverage = new HashSet<string>();
        foreach (var vector in cases)
        {
            var platforms = vector.GetProperty("platforms").EnumerateArray().Select(x => x.GetString()!).ToList();
            foreach (var profile in vector.GetProperty("activeProfiles").EnumerateArray())
            {
                foreach (var category in new[] { "applications", "websites", "folders" })
                {
                    if (profile.TryGetProperty(category, out var items) && items.GetArrayLength() > 0)
                    {
                        coverage.Add($"{profile.GetProperty("mode").GetString()}/{category}");
                    }
                }
            }
        }

        foreach (var mode in new[] { "allowlist", "blocklist" })
        {
            foreach (var category in new[] { "applications", "websites", "folders" })
            {
                Assert.Contains($"{mode}/{category}", coverage);
            }
        }
    }

    private static async Task RunCaseAsync(JsonElement vector)
    {
        var id = vector.GetProperty("id").GetString()!;
        foreach (var platformKey in vector.GetProperty("platforms").EnumerateArray().Select(x => x.GetString()))
        {
            Assert.True(ProfilePlatformKeys.TryParse(platformKey, out var platform), $"{id}: unknown platform '{platformKey}'.");
            var world = new VectorWorld(platform, id);

            if (vector.TryGetProperty("essentialExceptions", out var essentials))
            {
                world.Essentials = new EssentialExceptions
                {
                    ProtectedSystemComponents = ReadStrings(essentials, "protectedSystemComponents"),
                    EnabledDefaultExceptions = ReadStrings(essentials, "enabledDefaultExceptions")
                };
            }

            foreach (var profile in vector.GetProperty("activeProfiles").EnumerateArray())
            {
                await world.AddAsync(ReadProfile(profile), activate: true);
            }

            foreach (var assertion in vector.GetProperty("assertions").EnumerateArray())
            {
                world.Check(assertion);
            }

            if (!vector.TryGetProperty("steps", out var steps))
            {
                continue;
            }

            foreach (var step in steps.EnumerateArray())
            {
                if (step.TryGetProperty("endSession", out var ended))
                {
                    world.Deactivate(ended.GetString()!);
                }
                else if (step.TryGetProperty("startSession", out var started))
                {
                    await world.AddAsync(ReadProfile(started), activate: true);
                }
                else
                {
                    throw new InvalidDataException($"{id}: a step needs endSession or startSession.");
                }

                foreach (var assertion in step.GetProperty("assertions").EnumerateArray())
                {
                    world.Check(assertion);
                }
            }
        }
    }

    private static VectorProfile ReadProfile(JsonElement profile)
    {
        var mode = profile.GetProperty("mode").GetString() switch
        {
            "allowlist" => ProfileMode.Allowlist,
            "blocklist" => ProfileMode.Blocklist,
            var other => throw new InvalidDataException($"Unknown profile mode '{other}'.")
        };

        var folders = new List<ProfileFolderRule>();
        if (profile.TryGetProperty("folders", out var folderEntries))
        {
            folders.AddRange(folderEntries.EnumerateArray().Select(x =>
                new ProfileFolderRule(x.GetProperty("path").GetString()!, x.GetProperty("includeSubfolders").GetBoolean())));
        }

        return new VectorProfile(
            profile.GetProperty("id").GetString()!,
            mode,
            Applications: ReadStrings(profile, "applications"),
            Websites: ReadStrings(profile, "websites"),
            Folders: folders);
    }

    private static List<string> ReadStrings(JsonElement parent, string property)
    {
        return parent.TryGetProperty(property, out var list) ? [.. list.EnumerateArray().Select(x => x.GetString()!)] : [];
    }
}
