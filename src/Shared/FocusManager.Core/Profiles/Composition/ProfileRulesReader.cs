using System.Text.Json;
using FocusManager.Core.Models;

namespace FocusManager.Core.Profiles.Composition;

/// <summary>
/// Extracts the mode and the application, website and folder entries of a stored profile document for
/// one platform key.
/// </summary>
public static class ProfileRulesReader
{
    /// <summary>
    /// Reads <paramref name="profile"/> for <paramref name="platform"/>. A tombstoned profile
    /// (<see cref="StoredProfile.Deleted"/>) contributes nothing: its lists are empty. An omitted
    /// platform entry gives empty application and folder lists, as the schema states.
    /// </summary>
    /// <exception cref="ProfileDocumentException">A rule entry has an unexpected shape.</exception>
    public static ProfileRules Read(StoredProfile profile, ProfilePlatform platform)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (profile.Deleted)
        {
            return new ProfileRules { ProfileId = profile.ProfileId, Mode = profile.Mode };
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(profile.DocumentJson);
        }
        catch (JsonException ex)
        {
            throw new ProfileDocumentException("The profile document is not valid JSON.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new ProfileDocumentException("The profile document must be a JSON object.");
            }

            var websites = ReadList(root, "sharedRules", "websites", "hostPattern");

            var applications = new List<string>();
            var folders = new List<ProfileFolderRule>();
            if (TryGetObject(root, "platformRules", out var platformRules)
                && platformRules.TryGetProperty(platform.ToKey(), out var entry)
                && entry.ValueKind != JsonValueKind.Null)
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    throw new ProfileDocumentException($"platformRules.{platform.ToKey()} must be an object.");
                }

                var applicationProperty = platform == ProfilePlatform.Android ? "packageName" : "executablePath";
                applications.AddRange(ReadStrings(entry, "apps", applicationProperty, $"platformRules.{platform.ToKey()}"));

                if (platform != ProfilePlatform.Android)
                {
                    foreach (var folder in ReadObjects(entry, "folders", $"platformRules.{platform.ToKey()}"))
                    {
                        var includeSubfolders = false;
                        if (folder.TryGetProperty("includeSubfolders", out var flag))
                        {
                            includeSubfolders = flag.ValueKind switch
                            {
                                JsonValueKind.True => true,
                                JsonValueKind.False => false,
                                _ => throw new ProfileDocumentException("includeSubfolders must be a boolean.")
                            };
                        }

                        folders.Add(new ProfileFolderRule(GetString(folder, "folderPath"), includeSubfolders));
                    }
                }
            }

            return new ProfileRules
            {
                ProfileId = profile.ProfileId,
                Mode = profile.Mode,
                Applications = applications,
                Websites = websites,
                Folders = folders
            };
        }
    }

    private static List<string> ReadList(JsonElement root, string section, string list, string property)
    {
        return TryGetObject(root, section, out var sectionElement)
            ? ReadStrings(sectionElement, list, property, section)
            : [];
    }

    private static List<string> ReadStrings(JsonElement parent, string list, string property, string where)
    {
        var result = new List<string>();
        foreach (var item in ReadObjects(parent, list, where))
        {
            result.Add(GetString(item, property));
        }

        return result;
    }

    private static IEnumerable<JsonElement> ReadObjects(JsonElement parent, string list, string where)
    {
        if (!parent.TryGetProperty(list, out var array) || array.ValueKind == JsonValueKind.Null)
        {
            yield break;
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            throw new ProfileDocumentException($"{where}.{list} must be an array.");
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                throw new ProfileDocumentException($"Entries of {where}.{list} must be objects.");
            }

            yield return item;
        }
    }

    private static bool TryGetObject(JsonElement parent, string name, out JsonElement value)
    {
        if (parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        if (value.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
        {
            throw new ProfileDocumentException($"Property \"{name}\" must be an object.");
        }

        return false;
    }

    private static string GetString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new ProfileDocumentException($"Rule entry property \"{name}\" must be a string.");
        }

        return value.GetString()!;
    }
}
