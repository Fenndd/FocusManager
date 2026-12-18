using System.Text.Json;
using System.Text.RegularExpressions;
using FocusManager.Core.Models;
using FocusManager.Core.Statistics;
using FocusManager.Core.Triggers.Schedule;

namespace FocusManager.Core.Profiles;

/// <summary>
/// Maps <c>ProfileDocument</c> JSON (T021, <c>schemaVersion</c> 4) to <see cref="StoredProfile"/>.
/// </summary>
/// <remarks>
/// This is a structural check for storage: the document kind and version, the identity, name, mode
/// and ordering fields, the presence of the rule, trigger and protection sections, the protection
/// level with its configuration object, and the sync revision and tombstone fields. It is not a full
/// JSON Schema validation; <c>contracts/validate-profile-model.mjs</c> remains the contract check.
/// </remarks>
public static partial class ProfileDocumentMapper
{
    /// <summary>The profile document <c>schemaVersion</c> this build reads and writes.</summary>
    public const int SupportedSchemaVersion = 4;

    private const int MaxNameLength = 120;

    private static readonly string[] RequiredSections = ["sharedRules", "platformRules", "triggers", "protection", "sync"];

    /// <exception cref="ProfileDocumentException">The text is not a supported profile document.</exception>
    public static StoredProfile FromJson(string documentJson)
    {
        ArgumentNullException.ThrowIfNull(documentJson);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(documentJson);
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

            var schemaVersion = GetInt32(root, "schemaVersion");
            if (schemaVersion != SupportedSchemaVersion)
            {
                throw new ProfileDocumentException(
                    $"Profile document schemaVersion {schemaVersion} is not supported; expected {SupportedSchemaVersion}.");
            }

            if (GetString(root, "documentKind") != "profile")
            {
                throw new ProfileDocumentException("documentKind must be \"profile\".");
            }

            var profileId = GetString(root, "profileId");
            if (!ProfileIdPattern().IsMatch(profileId))
            {
                throw new ProfileDocumentException("profileId has an invalid format.");
            }

            var name = GetString(root, "name");
            if (!ProfileNameFitsContractLength(name))
            {
                throw new ProfileDocumentException($"name must have 1 to {MaxNameLength} characters.");
            }

            var mode = GetString(root, "mode") switch
            {
                "allowlist" => ProfileMode.Allowlist,
                "blocklist" => ProfileMode.Blocklist,
                _ => throw new ProfileDocumentException("mode must be \"allowlist\" or \"blocklist\".")
            };

            var sortOrder = root.TryGetProperty("sortOrder", out _) ? GetInt32(root, "sortOrder") : 0;
            if (sortOrder < 0)
            {
                throw new ProfileDocumentException("sortOrder must not be negative.");
            }

            GetString(root, "createdAtUtc");

            foreach (var section in RequiredSections)
            {
                GetObject(root, section);
            }

            ScheduleProfileReader.ReadTriggers(GetObject(root, "triggers"));
            CheckProtection(GetObject(root, "protection"));
            try
            {
                ProfileRestSchedule.ReadMask(GetProperty(root, "restWeekdays"));
            }
            catch (FormatException error)
            {
                throw new ProfileDocumentException("Invalid restWeekdays.", error);
            }

            var sync = GetObject(root, "sync");
            var revision = GetInt64(sync, "revision");
            if (revision < 1)
            {
                throw new ProfileDocumentException("sync.revision must be at least 1.");
            }

            var deleted = GetBoolean(sync, "deleted");
            var hasDeletedAt = sync.TryGetProperty("deletedAtUtc", out var deletedAt)
                && deletedAt.ValueKind != JsonValueKind.Null;
            if (deleted != hasDeletedAt)
            {
                throw new ProfileDocumentException(
                    "sync.deletedAtUtc must be set for a deleted profile and null otherwise.");
            }

            if (hasDeletedAt
                && (deletedAt.ValueKind != JsonValueKind.String || !UtcTimestampPattern().IsMatch(deletedAt.GetString()!)))
            {
                throw new ProfileDocumentException("sync.deletedAtUtc must be an RFC 3339 timestamp string.");
            }

            return new StoredProfile
            {
                ProfileId = profileId,
                SchemaVersion = schemaVersion,
                Name = name,
                Mode = mode,
                SortOrder = sortOrder,
                Revision = revision,
                Deleted = deleted,
                DocumentJson = documentJson
            };
        }
    }

    private static bool ProfileNameFitsContractLength(string name)
    {
        if (name.Length <= MaxNameLength)
        {
            return name.Length > 0;
        }

        // JSON Schema counts code points, not UTF-16 code units or grapheme clusters.
        var codePoints = 0;
        foreach (var _ in name.EnumerateRunes())
        {
            if (++codePoints > MaxNameLength)
            {
                return false;
            }
        }

        return true;
    }

    private static void CheckProtection(JsonElement protection)
    {
        if (protection.TryGetProperty("strict", out var strict) && strict.ValueKind == JsonValueKind.Object
            && strict.TryGetProperty("emergencyExit", out _))
        {
            throw new ProfileDocumentException("The emergency allowance is device-local.");
        }

        if (protection.TryGetProperty("password", out var password) && password.ValueKind == JsonValueKind.Object
            && GetInt32(password, "recoveryWaitMinutes") is < 1 or > 30)
        {
            throw new ProfileDocumentException("Invalid password recovery wait.");
        }

        if (protection.TryGetProperty("friction", out var friction) && friction.ValueKind == JsonValueKind.Object
            && GetInt32(friction, "waitSeconds") is < 0 or > 1800)
        {
            throw new ProfileDocumentException("Invalid friction wait.");
        }

        var level = GetString(protection, "level");
        switch (level)
        {
            case "normal":
                return;
            case "friction":
            case "password":
            case "strict":
                // The schema requires the configuration object named after the level.
                GetObject(protection, level);
                return;
            default:
                throw new ProfileDocumentException("protection.level is not a known level.");
        }
    }

    private static JsonElement GetProperty(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            throw new ProfileDocumentException($"Required property \"{name}\" is missing.");
        }

        return value;
    }

    private static JsonElement GetObject(JsonElement parent, string name)
    {
        var value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ProfileDocumentException($"Property \"{name}\" must be an object.");
        }

        return value;
    }

    private static string GetString(JsonElement parent, string name)
    {
        var value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ProfileDocumentException($"Property \"{name}\" must be a string.");
        }

        return value.GetString()!;
    }

    private static int GetInt32(JsonElement parent, string name)
    {
        var value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new ProfileDocumentException($"Property \"{name}\" must be an integer.");
        }

        return result;
    }

    private static long GetInt64(JsonElement parent, string name)
    {
        var value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var result))
        {
            throw new ProfileDocumentException($"Property \"{name}\" must be an integer.");
        }

        return result;
    }

    private static bool GetBoolean(JsonElement parent, string name)
    {
        var value = GetProperty(parent, name);
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new ProfileDocumentException($"Property \"{name}\" must be a boolean.")
        };
    }

    // ProfileDocument.profileId in contracts/profile-data-model.schema.json. \z, unlike $, rejects a
    // trailing newline, matching the ECMAScript meaning of the schema's $.
    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,127}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProfileIdPattern();

    // UtcTimestamp in contracts/profile-data-model.schema.json, with ASCII digits only (.NET \d also
    // matches other Unicode digits) and \z for the end.
    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\.[0-9]{1,9})?(Z|[+-][0-9]{2}:[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex UtcTimestampPattern();
}

/// <summary>A profile document that this build cannot read or store.</summary>
public sealed class ProfileDocumentException : Exception
{
    public ProfileDocumentException(string message)
        : base(message)
    {
    }

    public ProfileDocumentException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
