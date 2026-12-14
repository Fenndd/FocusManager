using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite;

/// <summary>
/// One step of the profile storage schema. <see cref="ApplyAsync"/> upgrades the schema from
/// <c>TargetVersion - 1</c> to <see cref="TargetVersion"/> inside the transaction it receives; the
/// runner records the new version in the same transaction, so a failed step changes nothing.
/// </summary>
internal sealed record SqliteProfileStoreMigration(
    int TargetVersion,
    string Name,
    Func<SqliteConnection, SqliteTransaction, CancellationToken, Task> ApplyAsync);

/// <summary>
/// The ordered profile storage migrations. The schema version is SQLite's <c>user_version</c>;
/// databases of the pre-profile test build and new files have version 0.
/// </summary>
/// <remarks>
/// Add later schema versions (for example for T090, T098 or T104) by appending a step with the next
/// version. Never edit a released step: databases already at its version do not run it again. Steps
/// must keep existing profile rows; version 1 deliberately leaves the legacy whitelist tables and the
/// legacy study mode flag untouched and unread (N3).
/// </remarks>
internal static class SqliteProfileStoreMigrations
{
    private const string CreateProfilesTableSql = @"
CREATE TABLE profiles (
    profile_id TEXT PRIMARY KEY NOT NULL,
    document_schema_version INTEGER NOT NULL,
    name TEXT NOT NULL,
    mode TEXT NOT NULL CHECK (mode IN ('allowlist', 'blocklist')),
    sort_order INTEGER NOT NULL CHECK (sort_order >= 0),
    revision INTEGER NOT NULL CHECK (revision >= 1),
    deleted INTEGER NOT NULL CHECK (deleted IN (0, 1)),
    document_json TEXT NOT NULL
);";

    public static IReadOnlyList<SqliteProfileStoreMigration> All { get; } =
    [
        new(1, "Create the profiles table", async (connection, transaction, cancellationToken) =>
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = CreateProfilesTableSql;
            await command.ExecuteNonQueryAsync(cancellationToken);
        })
    ];
}
