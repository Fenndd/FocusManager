using System.Text.Json;
using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles;
using FocusManager.Core.Statistics;
using FocusManager.Persistence.Sqlite.Statistics;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite;

/// <summary>
/// Stores user profiles in a local SQLite database with a versioned schema (T029, ADR-0006).
/// </summary>
/// <remarks>
/// The schema version is SQLite's <c>user_version</c>. Each migration step runs in its own write
/// transaction together with the version update, so an interrupted or failed step leaves the database
/// at the previous version and the next open resumes from there. A database with a version newer than
/// this build supports, or a negative one, is refused without changes. Every operation checks the
/// version inside the transaction that reads or writes profiles, so a store that opened the file earlier
/// cannot write over, or read as current, a database that another build has upgraded since. The store may share a file with
/// <see cref="SqliteWhitelistStore"/>: it never reads, imports or changes the legacy tables or the
/// legacy study mode flag, so a database from the pre-profile test build yields no profiles (N3).
/// Operations on one instance are serialized; other connections wait up to 30 seconds for SQLite locks.
/// </remarks>
public sealed class SqliteProfileStore : IProfileStore, IAsyncDisposable, IDisposable
{
    private const int BusyTimeoutSeconds = 30;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TimeProvider _clock;
    private readonly string _databasePath;
    private readonly string _connectionString;
    private readonly IReadOnlyList<SqliteProfileStoreMigration> _migrations;

    // At most this many upgrade attempts per operation; more means another writer keeps changing the version.
    private const int MaxMigrationAttempts = 3;

    // Guarded by _gate.
    private bool _directoryCreated;
    private bool _disposed;

    public SqliteProfileStore(SqliteProfileStoreOptions options)
        : this(options, SqliteProfileStoreMigrations.All)
    {
    }

    internal SqliteProfileStore(SqliteProfileStoreOptions options, IReadOnlyList<SqliteProfileStoreMigration> migrations)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DatabasePath);
        ArgumentNullException.ThrowIfNull(migrations);

        for (var i = 0; i < migrations.Count; i++)
        {
            if (migrations[i].TargetVersion != i + 1)
            {
                throw new ArgumentException("Migrations must target versions 1, 2, 3 and so on, in order.", nameof(migrations));
            }
        }

        ArgumentNullException.ThrowIfNull(options.Clock);
        _clock = options.Clock;
        _migrations = [.. migrations];
        _databasePath = Path.GetFullPath(options.DatabasePath.Trim());
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            DefaultTimeout = BusyTimeoutSeconds
        }.ToString();
    }

    /// <summary>The schema version this store creates and upgrades to.</summary>
    public int LatestSchemaVersion => _migrations.Count;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenConnectionAsync(cancellationToken);
            await using var transaction = await BeginCurrentVersionTransactionAsync(connection, write: false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<StoredProfile>> ListProfilesAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenConnectionAsync(cancellationToken);
            await using var transaction = await BeginCurrentVersionTransactionAsync(connection, write: false, cancellationToken);
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"
SELECT profile_id, document_json
FROM profiles
ORDER BY sort_order, profile_id;";

            var result = new List<StoredProfile>();
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    result.Add(ReadProfile(reader.GetString(0), reader.GetString(1)));
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<StoredProfile?> GetProfileAsync(string profileId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profileId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenConnectionAsync(cancellationToken);
            await using var transaction = await BeginCurrentVersionTransactionAsync(connection, write: false, cancellationToken);
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT profile_id, document_json FROM profiles WHERE profile_id = $profile_id;";
            command.Parameters.AddWithValue("$profile_id", profileId);

            StoredProfile? result = null;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                if (await reader.ReadAsync(cancellationToken))
                {
                    result = ReadProfile(reader.GetString(0), reader.GetString(1));
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveProfileAsync(StoredProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        // The indexed columns must describe the stored document.
        if (ProfileDocumentMapper.FromJson(profile.DocumentJson) != profile)
        {
            throw new ArgumentException(
                "The profile fields do not match its document; create it with ProfileDocumentMapper.FromJson.",
                nameof(profile));
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenConnectionAsync(cancellationToken);

            // The version check and the write share one write transaction, so no upgrade can come between.
            await using var transaction = await BeginCurrentVersionTransactionAsync(connection, write: true, cancellationToken);
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"
INSERT INTO profiles(profile_id, document_schema_version, name, mode, sort_order, revision, deleted, document_json)
VALUES ($profile_id, $schema_version, $name, $mode, $sort_order, $revision, $deleted, $document_json)
ON CONFLICT(profile_id) DO UPDATE SET
    document_schema_version = excluded.document_schema_version,
    name = excluded.name,
    mode = excluded.mode,
    sort_order = excluded.sort_order,
    revision = excluded.revision,
    deleted = excluded.deleted,
    document_json = excluded.document_json;";
            command.Parameters.AddWithValue("$profile_id", profile.ProfileId);
            command.Parameters.AddWithValue("$schema_version", profile.SchemaVersion);
            command.Parameters.AddWithValue("$name", profile.Name);
            command.Parameters.AddWithValue("$mode", profile.Mode == ProfileMode.Allowlist ? "allowlist" : "blocklist");
            command.Parameters.AddWithValue("$sort_order", profile.SortOrder);
            command.Parameters.AddWithValue("$revision", profile.Revision);
            command.Parameters.AddWithValue("$deleted", profile.Deleted ? 1 : 0);
            command.Parameters.AddWithValue("$document_json", profile.DocumentJson);

            await command.ExecuteNonQueryAsync(cancellationToken);
            if (LatestSchemaVersion >= 9)
            {
                using var document = JsonDocument.Parse(profile.DocumentJson);
                int? mask = profile.Deleted ? null : ProfileRestSchedule.ReadMask(document.RootElement.GetProperty("restWeekdays"));
                await SqliteRestHistory.WriteAsync(connection, transaction, profile.ProfileId,
                    _clock, mask, firstSession: false, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _gate.Wait();
        try
        {
            ReleaseDatabaseFile();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            ReleaseDatabaseFile();
        }
        finally
        {
            _gate.Release();
        }
    }

    // A stored row that no longer maps is reported, never skipped, so damaged data is not hidden.
    private static StoredProfile ReadProfile(string profileId, string documentJson)
    {
        StoredProfile profile;
        try
        {
            profile = ProfileDocumentMapper.FromJson(documentJson);
        }
        catch (ProfileDocumentException ex)
        {
            throw new InvalidDataException($"Stored profile '{profileId}' cannot be read.", ex);
        }

        if (profile.ProfileId != profileId)
        {
            throw new InvalidDataException($"Stored profile '{profileId}' contains a document for another profile.");
        }

        return profile;
    }

    // Must be called while holding _gate.
    private void ReleaseDatabaseFile()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Pooled connections keep the file open; clearing the pool lets it be moved, deleted or backed up.
        using var connection = new SqliteConnection(_connectionString);
        SqliteConnection.ClearPool(connection);
    }

    // Must be called while holding _gate.
    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_directoryCreated)
        {
            // SQLite creates a missing database file, but not its directory.
            var directory = Path.GetDirectoryName(_databasePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            _directoryCreated = true;
        }

        var connection = new SqliteConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Begins a transaction in which the database is at <see cref="LatestSchemaVersion"/>, upgrading it
    /// first when it is older. A read transaction holds the version it checked for its whole snapshot;
    /// a write (IMMEDIATE) transaction also excludes other writers until it ends.
    /// </summary>
    private async Task<SqliteTransaction> BeginCurrentVersionTransactionAsync(
        SqliteConnection connection,
        bool write,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var transaction = connection.BeginTransaction(deferred: !write);
            try
            {
                var version = await ReadSchemaVersionAsync(connection, transaction, cancellationToken);
                if (version == LatestSchemaVersion)
                {
                    return transaction;
                }

                ThrowIfUnsupported(version);
            }
            catch
            {
                await transaction.DisposeAsync();
                throw;
            }

            // An older version: end this transaction and upgrade, then check again.
            await transaction.DisposeAsync();

            if (attempt == MaxMigrationAttempts)
            {
                throw new InvalidOperationException("The profile database schema version kept changing during the upgrade.");
            }

            await MigrateAsync(connection, cancellationToken);
        }
    }

    private void ThrowIfUnsupported(int version)
    {
        if (version < 0 || version > LatestSchemaVersion)
        {
            throw new ProfileStoreVersionException(version, LatestSchemaVersion);
        }
    }

    private async Task MigrateAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        while (true)
        {
            // A write (IMMEDIATE) transaction serializes concurrent upgrades from other connections or
            // processes; the version is read again inside it because another one may have upgraded first.
            await using var transaction = connection.BeginTransaction(deferred: false);

            var version = await ReadSchemaVersionAsync(connection, transaction, cancellationToken);
            ThrowIfUnsupported(version);

            if (version == LatestSchemaVersion)
            {
                await transaction.CommitAsync(cancellationToken);
                return;
            }

            var migration = _migrations[version];
            await migration.ApplyAsync(connection, transaction, cancellationToken);

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                // PRAGMA arguments cannot be parameters; the value is an integer from the migration list.
                command.CommandText = $"PRAGMA user_version = {migration.TargetVersion};";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
    }

    private static async Task<int> ReadSchemaVersionAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }
}

/// <summary>
/// The profile database has a schema version this build does not support: one written by a newer
/// FocusManager build, or a negative (invalid) one. It is left unchanged.
/// </summary>
public sealed class ProfileStoreVersionException : Exception
{
    public ProfileStoreVersionException(int databaseVersion, int supportedVersion)
        : base($"The profile database has schema version {databaseVersion}; this build supports 0 to {supportedVersion}.")
    {
        DatabaseVersion = databaseVersion;
        SupportedVersion = supportedVersion;
    }

    public int DatabaseVersion { get; }

    public int SupportedVersion { get; }
}
