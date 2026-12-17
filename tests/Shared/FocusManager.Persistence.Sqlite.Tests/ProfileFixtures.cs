using FocusManager.Core.Models;
using FocusManager.Core.Profiles;

namespace FocusManager.Persistence.Sqlite.Tests;

/// <summary>Synthetic profile documents and database snapshots for the profile store tests (T029).</summary>
internal static class ProfileFixtures
{
    /// <summary>
    /// A synthetic T021 <c>ProfileDocument</c> with entries in every list and non-default options, so a
    /// round trip that lost any part would change the text.
    /// </summary>
    public static StoredProfile Create(
        string profileId,
        string name,
        string mode = "allowlist",
        int sortOrder = 0,
        long revision = 1,
        bool deleted = false)
    {
        var deletedAt = deleted ? "\"2026-12-02T10:00:00Z\"" : "null";
        var json = $$"""
{
  "schemaVersion": {{ProfileDocumentMapper.SupportedSchemaVersion}},
  "restWeekdays": [],
  "documentKind": "profile",
  "profileId": "{{profileId}}",
  "name": "{{name}}",
  "mode": "{{mode}}",
  "sortOrder": {{sortOrder}},
  "createdAtUtc": "2026-12-01T08:00:00Z",
  "sharedRules": {
    "websites": [ { "displayName": "Docs", "hostPattern": "docs.example.test" } ],
    "keywords": [ { "keyword": "puzzle", "scopes": ["address", "searchQuery"] } ],
    "contentSections": [],
    "blockNotificationsForBlockedApps": true
  },
  "platformRules": {
    "windows": {
      "apps": [ { "displayName": "Editor", "executablePath": "C:\\Synthetic\\Editor.exe" } ],
      "folders": [ { "displayName": "Notes", "folderPath": "C:\\Synthetic\\Notes", "includeSubfolders": true } ]
    },
    "android": { "apps": [ { "displayName": "Cards", "packageName": "test.synthetic.cards" } ] },
    "linux": { "apps": [], "folders": [] }
  },
  "triggers": {
    "manual": { "enabled": true, "defaultDurationMinutes": 50 },
    "schedules": [],
    "timeLimits": [],
    "launchLimits": [],
    "networkOrLocation": []
  },
  "protection": {
    "level": "friction",
    "friction": { "waitSeconds": 45 },
    "password": null,
    "strict": null,
    "windowsAccountSwitchRestriction": false
  },
  "sync": {
    "revision": {{revision}},
    "updatedAtUtc": "2026-12-01T09:00:00Z",
    "serverUpdatedAtUtc": null,
    "lastModifiedByDeviceId": "synthetic-device",
    "deleted": {{(deleted ? "true" : "false")}},
    "deletedAtUtc": {{deletedAt}}
  }
}
""";

        return ProfileDocumentMapper.FromJson(json);
    }

    public static SqliteProfileStore CreateProfileStore(this TempDatabase database)
    {
        return new SqliteProfileStore(new SqliteProfileStoreOptions { DatabasePath = database.DatabasePath });
    }

    public static SqliteProfileStore CreateProfileStore(
        this TempDatabase database,
        params SqliteProfileStoreMigration[] migrations)
    {
        return new SqliteProfileStore(
            new SqliteProfileStoreOptions { DatabasePath = database.DatabasePath },
            migrations);
    }

    /// <summary>Migrations 1..N: the shipped steps, then the given synthetic later steps.</summary>
    public static SqliteProfileStoreMigration[] WithLaterSteps(params SqliteProfileStoreMigration[] laterSteps)
    {
        return [.. SqliteProfileStoreMigrations.All, .. laterSteps];
    }

    public static SqliteProfileStoreMigration Step(int targetVersion, string sql, Exception? failAfterSql = null)
    {
        return new SqliteProfileStoreMigration(targetVersion, $"Synthetic step {targetVersion}", async (connection, transaction, cancellationToken) =>
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(cancellationToken);

            if (failAfterSql is not null)
            {
                throw failAfterSql;
            }
        });
    }

    public static long UserVersion(this TempDatabase database)
    {
        return database.QueryLong("PRAGMA user_version;");
    }

    /// <summary>
    /// The schema version, every schema object and every row of every table, one line each, for
    /// before-and-after comparisons of a transition.
    /// </summary>
    public static IReadOnlyList<string> Snapshot(this TempDatabase database)
    {
        using var connection = database.OpenRawConnection();
        var lines = new List<string> { $"user_version={database.UserVersion()}" };
        var tables = new List<string>();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT type, name, sql FROM sqlite_master ORDER BY type, name;";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                lines.Add($"{reader.GetString(0)} {reader.GetString(1)}: {(reader.IsDBNull(2) ? "" : reader.GetString(2))}");
                if (reader.GetString(0) == "table" && reader.GetString(1) != "sqlite_sequence")
                {
                    tables.Add(reader.GetString(1));
                }
            }
        }

        foreach (var table in tables)
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM \"{table}\" ORDER BY 1;";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var values = Enumerable.Range(0, reader.FieldCount)
                    .Select(i => reader.IsDBNull(i) ? "NULL" : Convert.ToString(reader.GetValue(i)));
                lines.Add($"{table} row: {string.Join(" | ", values)}");
            }
        }

        return lines;
    }

    /// <summary>Legacy test-build lists from N3: Word, wikipedia.org and a Study folder, study mode on.</summary>
    public const string LegacyTestBuildRows = @"
INSERT INTO allowed_apps(display_name, executable_path)
VALUES ('Word', 'C:\Synthetic\Office\WINWORD.EXE');
INSERT INTO allowed_sites(display_name, host_pattern)
VALUES ('Wikipedia', 'wikipedia.org');
INSERT INTO allowed_folders(display_name, folder_path)
VALUES ('Study', 'C:\Synthetic\Study');
UPDATE settings SET value = '1' WHERE key = 'study_mode_enabled';";
}
