using System.Text;
using System.Text.Json;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles;
using FocusManager.Core.Profiles.Composition;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>
/// A profile as the vector files describe it, built into a real <c>ProfileDocument</c> that
/// <see cref="ProfileDocumentMapper"/> accepts, so the vectors also exercise the reader.
/// </summary>
internal sealed record VectorProfile(
    string Id,
    ProfileMode Mode,
    string ProtectionLevel = "normal",
    IReadOnlyList<string>? Applications = null,
    IReadOnlyList<string>? Websites = null,
    IReadOnlyList<ProfileFolderRule>? Folders = null)
{
    public static readonly string[] ProtectionLevels = ["normal", "friction", "password", "strict"];

    /// <summary>Builds the stored profile with the lists written for <paramref name="platform"/>.</summary>
    public StoredProfile Build(ProfilePlatform platform, long revision = 1, bool deleted = false, string name = "Vector profile")
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteNumber("schemaVersion", 1);
            json.WriteString("documentKind", "profile");
            json.WriteString("profileId", Id);
            json.WriteString("name", name);
            json.WriteString("mode", Mode == ProfileMode.Allowlist ? "allowlist" : "blocklist");
            json.WriteNumber("sortOrder", 0);
            json.WriteString("createdAtUtc", "2026-12-01T08:00:00Z");

            json.WriteStartObject("sharedRules");
            json.WriteStartArray("websites");
            foreach (var site in Websites ?? [])
            {
                json.WriteStartObject();
                json.WriteString("hostPattern", site);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("keywords");
            json.WriteEndArray();
            json.WriteStartArray("contentSections");
            json.WriteEndArray();
            json.WriteBoolean("blockNotificationsForBlockedApps", false);
            json.WriteEndObject();

            json.WriteStartObject("platformRules");
            json.WriteStartObject(platform.ToKey());
            json.WriteStartArray("apps");
            foreach (var app in Applications ?? [])
            {
                json.WriteStartObject();
                json.WriteString(platform == ProfilePlatform.Android ? "packageName" : "executablePath", app);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            if (platform != ProfilePlatform.Android)
            {
                json.WriteStartArray("folders");
                foreach (var folder in Folders ?? [])
                {
                    json.WriteStartObject();
                    json.WriteString("folderPath", folder.FolderPath);
                    json.WriteBoolean("includeSubfolders", folder.IncludeSubfolders);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
            }
            else if (Folders is { Count: > 0 })
            {
                throw new InvalidOperationException("Android profiles have no folder rules.");
            }

            json.WriteEndObject();
            json.WriteEndObject();

            json.WriteStartObject("triggers");
            json.WriteStartObject("manual");
            json.WriteBoolean("enabled", true);
            json.WriteEndObject();
            json.WriteStartArray("schedules");
            json.WriteEndArray();
            json.WriteStartArray("timeLimits");
            json.WriteEndArray();
            json.WriteStartArray("launchLimits");
            json.WriteEndArray();
            json.WriteStartArray("networkOrLocation");
            json.WriteEndArray();
            json.WriteEndObject();

            WriteProtection(json);

            json.WriteStartObject("sync");
            json.WriteNumber("revision", revision);
            json.WriteString("updatedAtUtc", "2026-12-11T10:15:00Z");
            json.WriteBoolean("deleted", deleted);
            if (deleted)
            {
                json.WriteString("deletedAtUtc", "2026-12-11T12:00:00Z");
            }
            else
            {
                json.WriteNull("deletedAtUtc");
            }

            json.WriteEndObject();
            json.WriteEndObject();
        }

        return ProfileDocumentMapper.FromJson(Encoding.UTF8.GetString(stream.ToArray()));
    }

    private void WriteProtection(Utf8JsonWriter json)
    {
        json.WriteStartObject("protection");
        json.WriteString("level", ProtectionLevel);
        switch (ProtectionLevel)
        {
            case "friction":
                json.WriteStartObject("friction");
                json.WriteNumber("waitSeconds", 30);
                json.WriteNull("requiredPhrase");
                json.WriteEndObject();
                break;
            case "password":
                json.WriteStartObject("password");
                json.WriteString("codeHash", "synthetic-hash");
                json.WriteString("hashAlgorithm", "argon2id");
                json.WriteString("salt", "synthetic-salt");
                json.WriteEndObject();
                break;
            case "strict":
                json.WriteStartObject("strict");
                json.WriteStartObject("emergencyExit");
                json.WriteBoolean("enabled", true);
                json.WriteNumber("maxUsesPerPeriod", 1);
                json.WriteString("period", "day");
                json.WriteNumber("delayMinutes", 5);
                json.WriteEndObject();
                json.WriteBoolean("uninstallProtectionConsent", false);
                json.WriteBoolean("blockSystemSettings", false);
                json.WriteEndObject();
                break;
        }

        json.WriteBoolean("windowsAccountSwitchRestriction", false);
        json.WriteEndObject();
    }
}
