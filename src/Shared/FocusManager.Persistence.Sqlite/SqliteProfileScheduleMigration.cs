using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using FocusManager.Core.Profiles;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite;

/// <summary>Q1/S17: upgrade only readable v3 schedules, preserving removed data locally.</summary>
internal static class SqliteProfileScheduleMigration
{
    public static async Task ApplyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken token)
    {
        await using var schema = Command(connection, transaction, """
            CREATE TABLE profile_schedule_legacy_archive (
                profile_id TEXT NOT NULL,
                position INTEGER NOT NULL,
                reason TEXT NOT NULL CHECK(reason IN ('equal-endpoints', 'obsolete-time-zone')),
                schedule_json TEXT NOT NULL,
                PRIMARY KEY(profile_id, position)
            );
            """);
        await schema.ExecuteNonQueryAsync(token);

        // Materialize rows before writing to the table being read. Old timestamps and active-session
        // ledgers are not touched: the v3 evaluator already interpreted the times on the device.
        var candidates = new List<(string Id, string Json)>();
        await using (var select = Command(connection, transaction, """
            SELECT profile_id, document_json FROM profiles
            WHERE typeof(document_schema_version) = 'integer' AND document_schema_version = 3
                AND typeof(profile_id) = 'text' AND typeof(document_json) = 'text'
            ORDER BY profile_id;
            """))
        await using (var reader = await select.ExecuteReaderAsync(token))
        {
            while (await reader.ReadAsync(token)) candidates.Add((reader.GetString(0), reader.GetString(1)));
        }

        foreach (var row in candidates)
        {
            token.ThrowIfCancellationRequested();
            if (Upgrade(row.Id, row.Json) is not { } converted) continue;
            foreach (var archive in converted.Archive)
            {
                await using var insert = Command(connection, transaction, """
                    INSERT INTO profile_schedule_legacy_archive(profile_id, position, reason, schedule_json)
                    VALUES ($id, $position, $reason, $json);
                    """);
                insert.Parameters.AddWithValue("$id", row.Id);
                insert.Parameters.AddWithValue("$position", archive.Position);
                insert.Parameters.AddWithValue("$reason", archive.Reason);
                insert.Parameters.AddWithValue("$json", archive.Original);
                await insert.ExecuteNonQueryAsync(token);
            }

            await using var update = Command(connection, transaction, """
                UPDATE profiles SET document_schema_version = 4, document_json = $json WHERE profile_id = $id;
                """);
            update.Parameters.AddWithValue("$id", row.Id);
            update.Parameters.AddWithValue("$json", converted.Json);
            await update.ExecuteNonQueryAsync(token);
        }
    }

    private static Conversion? Upgrade(string id, string original)
    {
        try
        {
            if (JsonNode.Parse(original) is not JsonObject profile || profile["schemaVersion"] is not JsonValue version
                || !version.TryGetValue<int>(out var v) || v != 3 || profile["triggers"] is not JsonObject triggers)
            {
                return null;
            }

            var archived = new List<ArchivedSchedule>();
            if (triggers.TryGetPropertyValue("schedules", out var schedules))
            {
                if (schedules is not JsonArray old) return null;
                var next = new JsonArray();
                for (var index = 0; index < old.Count; index++)
                {
                    if (old[index] is not JsonObject window || !IsRecognizedLegacyWindow(window)
                        || !ReadTime(window["startTime"], out var start) || !ReadTime(window["endTime"], out var end))
                        return null;

                    // Equal endpoints were inert in the old evaluator. Archive instead of creating a
                    // disabled all-day entry another operation might enable inadvertently.
                    if (start == end)
                    {
                        archived.Add(new(index, "equal-endpoints", window.ToJsonString()));
                        continue;
                    }

                    var migrated = (JsonObject)window.DeepClone();
                    if (migrated.Remove("timeZone"))
                        archived.Add(new(index, "obsolete-time-zone", window.ToJsonString()));
                    migrated["allDay"] = false;
                    next.Add(migrated);
                }
                triggers["schedules"] = next;
            }

            profile["schemaVersion"] = 4;
            var json = profile.ToJsonString();
            var mapped = ProfileDocumentMapper.FromJson(json);
            return mapped.ProfileId == id ? new Conversion(json, archived) : null;
        }
        catch (Exception error) when (error is JsonException or ProfileDocumentException or ArgumentException or InvalidOperationException)
        {
            // An unrecognized/damaged row is not converted. Preserve both its version and bytes.
            return null;
        }
    }

    private static bool IsRecognizedLegacyWindow(JsonObject window)
    {
        if (window.Any(property => property.Key is not ("id" or "enabled" or "daysOfWeek" or "startTime" or "endTime" or "timeZone"))
            || window["id"] is not JsonValue id || !id.TryGetValue<string>(out var name) || name is not { Length: >= 1 and <= 128 }
            || window["enabled"] is not JsonValue enabled || !enabled.TryGetValue<bool>(out _)
            || window["daysOfWeek"] is not JsonArray days || days.Count == 0)
            return false;

        var observed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var day in days)
        {
            if (day is not JsonValue node || !node.TryGetValue<string>(out var dayName)
                || dayName is not ("mon" or "tue" or "wed" or "thu" or "fri" or "sat" or "sun") || !observed.Add(dayName))
                return false;
        }

        return window["timeZone"] is null || window["timeZone"] is JsonValue zone
            && zone.TryGetValue<string>(out var identifier) && identifier is { Length: >= 1 and <= 64 };
    }

    private static bool ReadTime(JsonNode? node, out TimeOnly parsed)
    {
        parsed = default;
        return node is JsonValue value && value.TryGetValue<string>(out var s) && s is { Length: 5 }
            && s[2] == ':' && char.IsAsciiDigit(s[0]) && char.IsAsciiDigit(s[1])
            && char.IsAsciiDigit(s[3]) && char.IsAsciiDigit(s[4])
            && TimeOnly.TryParseExact(s, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed);
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }

    private sealed record ArchivedSchedule(int Position, string Reason, string Original);
    private sealed record Conversion(string Json, IReadOnlyList<ArchivedSchedule> Archive);
}
