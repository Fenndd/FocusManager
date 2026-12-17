using System.Text.Json;
using FocusManager.Core.Profiles.Sessions;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Profiles;

/// <summary>
/// Device-local state of the shared session set (T130) in the profile database: active sessions
/// (<c>active_sessions</c>), ordinary Default Exceptions overrides (<c>default_exception_overrides</c>) and
/// the startup profile selection (<c>startup_selection</c>), all created by schema version 3 of
/// <see cref="SqliteProfileStoreMigrations"/>. Nothing here is synchronized (L2).
/// </summary>
/// <remarks>
/// Every operation checks the schema version inside its own transaction, as <see cref="SqliteProfileStore"/>
/// does: an older database is upgraded through the shared migration list, and a newer or negative one is
/// refused with <see cref="ProfileStoreVersionException"/> without changes. A row with a newer
/// <c>state_version</c> or unreadable values is reported as such and left as it is; only an explicit save,
/// set or remove replaces it (<see cref="SetLastUsedAsync"/> does not replace a startup selection row it cannot read). A fresh or upgraded database holds no session, override or selection (N3).
/// </remarks>
public sealed class SqliteDeviceLocalStateStore :
    ISessionStoreWithStartupSelection,
    IDefaultExceptionOverrideStore,
    IAsyncDisposable,
    IDisposable
{
    /// <summary>The row format this build reads and writes.</summary>
    public const int StateVersion = 1;

    private const int BusyTimeoutSeconds = 30;

    private const string SessionColumns =
        "CAST(session_id AS TEXT), state_version, profile_id, trigger_kind, started_at_utc_ticks, planned_end_at_utc_ticks";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SqliteProfileStoreOptions _options;
    private readonly string _databasePath;
    private readonly string _connectionString;

    // Guarded by _gate.
    private bool _disposed;

    public SqliteDeviceLocalStateStore(SqliteProfileStoreOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DatabasePath);

        _options = options;
        _databasePath = Path.GetFullPath(options.DatabasePath.Trim());
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            DefaultTimeout = BusyTimeoutSeconds
        }.ToString();
    }

    private static int LatestSchemaVersion => SqliteProfileStoreMigrations.All.Count;

    // ---- Active sessions -------------------------------------------------------------------------------

    public async Task<IReadOnlyList<ActiveSessionRecord>> LoadAllAsync(CancellationToken cancellationToken = default)
    {
        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction,
                $"SELECT {SessionColumns} FROM active_sessions ORDER BY started_at_utc_ticks, session_id;");
            return await ReadSessionsAsync(command, cancellationToken);
        });
    }

    public async Task<StoredSessionAddResult> TryAddAsync(ActiveLocalSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!IsValid(session))
        {
            throw new ArgumentException("The session is not valid.", nameof(session));
        }

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            // The check and the insert share one write transaction, so two callers cannot both add the profile.
            await using (var find = CreateCommand(connection, transaction,
                $"SELECT {SessionColumns} FROM active_sessions WHERE profile_id = $profile_id " +
                "ORDER BY started_at_utc_ticks, session_id LIMIT 1;"))
            {
                find.Parameters.AddWithValue("$profile_id", session.ProfileId);
                var existing = await ReadSessionsAsync(find, cancellationToken);
                if (existing.Count > 0)
                {
                    return new StoredSessionAddResult(StoredSessionAddStatus.ProfileAlreadyActive, existing[0].Session);
                }
            }

            await using var insert = CreateCommand(connection, transaction, @"
INSERT INTO active_sessions(session_id, state_version, profile_id, trigger_kind, started_at_utc_ticks, planned_end_at_utc_ticks)
VALUES ($session_id, $state_version, $profile_id, $trigger_kind, $started, $planned_end);");
            insert.Parameters.AddWithValue("$session_id", session.SessionId);
            insert.Parameters.AddWithValue("$state_version", StateVersion);
            insert.Parameters.AddWithValue("$profile_id", session.ProfileId);
            insert.Parameters.AddWithValue("$trigger_kind", session.TriggerKind.ToKey());
            insert.Parameters.AddWithValue("$started", session.StartedAtUtc.UtcTicks);
            insert.Parameters.AddWithValue("$planned_end", (object?)session.PlannedEndAtUtc?.UtcTicks ?? DBNull.Value);
            await insert.ExecuteNonQueryAsync(cancellationToken);
            if (session.TriggerKind == SessionTriggerKind.Manual)
            {
                await RefreshLastUsedFromSessionsAsync(connection, transaction, cancellationToken);
            }

            return new StoredSessionAddResult(StoredSessionAddStatus.Added, null);
        });
    }

    public async Task<bool> RemoveAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sessionId);

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction,
                $"DELETE FROM active_sessions WHERE CAST(session_id AS TEXT) = $session_id RETURNING {SessionColumns};");
            command.Parameters.AddWithValue("$session_id", sessionId);
            var removed = await ReadSessionsAsync(command, cancellationToken);
            if (removed.Any(x => x.Session is null || x.Session.TriggerKind == SessionTriggerKind.Manual))
            {
                await RefreshLastUsedFromSessionsAsync(connection, transaction, cancellationToken);
            }

            return removed.Count > 0;
        });
    }

    // ---- Default Exceptions overrides ------------------------------------------------------------------

    public async Task<DefaultExceptionOverrideState> LoadOverridesAsync(CancellationToken cancellationToken = default)
    {
        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction,
                "SELECT CAST(entry_key AS TEXT), state_version, enabled FROM default_exception_overrides ORDER BY entry_key;");
            var overrides = new List<DefaultExceptionOverride>();
            var unreadable = new List<string>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var key = reader.GetString(0);
                if (DefaultExceptionEntryKeys.IsFixed(key))
                {
                    // Older builds could store an Explorer override. Keep the row but never expose it as mutable state.
                    continue;
                }

                if (TryLong(reader, 1, out var version) && version == StateVersion
                    && TryFlag(reader, 2, out var enabled) && DefaultExceptionEntryKeys.IsValid(key))
                {
                    overrides.Add(new DefaultExceptionOverride(key, enabled));
                }
                else
                {
                    unreadable.Add(key);
                }
            }

            return new DefaultExceptionOverrideState(overrides, unreadable);
        });
    }

    public async Task SetEnabledAsync(string entryKey, bool enabled, CancellationToken cancellationToken = default)
    {
        if (!DefaultExceptionEntryKeys.IsValid(entryKey))
        {
            throw new ArgumentException("The entry key is not valid.", nameof(entryKey));
        }

        if (DefaultExceptionEntryKeys.IsFixed(entryKey))
        {
            throw new ArgumentException("A fixed default cannot be overridden.", nameof(entryKey));
        }

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, @"
INSERT INTO default_exception_overrides(entry_key, state_version, enabled)
VALUES ($entry_key, $state_version, $enabled)
ON CONFLICT(entry_key) DO UPDATE SET state_version = excluded.state_version, enabled = excluded.enabled;");
            command.Parameters.AddWithValue("$entry_key", entryKey);
            command.Parameters.AddWithValue("$state_version", StateVersion);
            command.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        });
    }

    public async Task<bool> ClearAsync(string entryKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entryKey);

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction,
                "DELETE FROM default_exception_overrides WHERE CAST(entry_key AS TEXT) = $entry_key;");
            command.Parameters.AddWithValue("$entry_key", entryKey);
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        });
    }

    // ---- Startup selection -----------------------------------------------------------------------------

    public async Task<StartupSelectionRecord> LoadSelectionAsync(CancellationToken cancellationToken = default)
    {
        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            var record = await ReadSelectionAsync(connection, transaction, cancellationToken);
            if (record.Status != StartupSelectionStatus.Valid)
            {
                return record;
            }

            // Old T130 snapshots can contain ended profiles. The readable manual rows are authoritative,
            // including when no rows remain. Keep old preferences and raw snapshots unchanged on reads.
            var activeManualIds = await ReadManualLastUsedAsync(connection, transaction, cancellationToken);
            return record with
            {
                Selection = record.Selection with { LastUsedProfileIds = activeManualIds }
            };
        });
    }

    public async Task SaveAsync(StartupProfileSelection selection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (!selection.IsValid())
        {
            throw new ArgumentException("The startup selection is not valid.", nameof(selection));
        }

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await WriteSelectionAsync(connection, transaction, selection, cancellationToken);
            return true;
        });
    }

    public async Task SetLastUsedAsync(IReadOnlyList<string> profileIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profileIds);
        var probe = new StartupProfileSelection { LastUsedProfileIds = profileIds };
        if (!probe.IsValid())
        {
            throw new ArgumentException("The profile IDs are not valid or not unique.", nameof(profileIds));
        }

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await WriteLastUsedIfReadableAsync(connection, transaction, profileIds, cancellationToken);
            return true;
        });
    }

    private static async Task RefreshLastUsedFromSessionsAsync(
        SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        var profileIds = await ReadManualLastUsedAsync(connection, transaction, cancellationToken);
        await WriteLastUsedIfReadableAsync(connection, transaction, profileIds, cancellationToken);
    }

    private static async Task<IReadOnlyList<string>> ReadManualLastUsedAsync(
        SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction,
            $"SELECT {SessionColumns} FROM active_sessions WHERE trigger_kind = 'manual' ORDER BY started_at_utc_ticks, session_id;");
        var rows = await ReadSessionsAsync(command, cancellationToken);
        return StartupSelectionResolver.LastUsedFromActiveSessions(rows);
    }

    private static async Task WriteLastUsedIfReadableAsync(
        SqliteConnection connection, SqliteTransaction transaction, IReadOnlyList<string> profileIds, CancellationToken cancellationToken)
    {
        var current = await ReadSelectionAsync(connection, transaction, cancellationToken);

        // A row written by a newer build or an unreadable one is left unchanged; only SaveAsync replaces it.
        if (current.Status is StartupSelectionStatus.Default or StartupSelectionStatus.Valid)
        {
            await WriteSelectionAsync(connection, transaction,
                current.Selection with { LastUsedProfileIds = [.. profileIds] }, cancellationToken);
        }
    }

    // ---- Lifetime --------------------------------------------------------------------------------------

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

    private async Task<T> RunAsync<T>(
        bool write,
        CancellationToken cancellationToken,
        Func<SqliteConnection, SqliteTransaction, Task<T>> operation)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            for (var upgraded = false; ; upgraded = true)
            {
                await using (var connection = await OpenConnectionAsync(cancellationToken))
                {
                    // The version check and the operation share one transaction (write: IMMEDIATE).
                    await using var transaction = connection.BeginTransaction(deferred: !write);
                    var version = await ReadSchemaVersionAsync(connection, transaction, cancellationToken);
                    if (version == LatestSchemaVersion)
                    {
                        var result = await operation(connection, transaction);
                        await transaction.CommitAsync(cancellationToken);
                        return result;
                    }

                    if (version < 0 || version > LatestSchemaVersion || upgraded)
                    {
                        throw new ProfileStoreVersionException(version, LatestSchemaVersion);
                    }
                }

                // An older database: upgrade it through the shared migration runner, then check again.
                await using var profileStore = new SqliteProfileStore(_options);
                await profileStore.InitializeAsync(cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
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

    private static async Task<int> ReadSchemaVersionAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction, "PRAGMA user_version;");
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static SqliteCommand CreateCommand(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }

    // ---- Row mapping -----------------------------------------------------------------------------------

    private static async Task<IReadOnlyList<ActiveSessionRecord>> ReadSessionsAsync(
        SqliteCommand command,
        CancellationToken cancellationToken)
    {
        var result = new List<ActiveSessionRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(ReadSession(reader));
        }

        return result;
    }

    private static ActiveSessionRecord ReadSession(SqliteDataReader reader)
    {
        var sessionId = reader.GetString(0);

        if (TryLong(reader, 1, out var version))
        {
            if (version > StateVersion)
            {
                return new ActiveSessionRecord(sessionId, ActiveSessionRecordStatus.UnsupportedVersion, null);
            }

            if (version == StateVersion && TryReadSession(reader, sessionId, out var session))
            {
                return new ActiveSessionRecord(sessionId, ActiveSessionRecordStatus.Valid, session);
            }
        }

        return new ActiveSessionRecord(sessionId, ActiveSessionRecordStatus.Corrupt, null);
    }

    private static bool TryReadSession(SqliteDataReader reader, string sessionId, out ActiveLocalSession session)
    {
        session = null!;
        if (!TryText(reader, 2, out var profileId)
            || !TryText(reader, 3, out var triggerText) || !SessionTriggerKinds.TryParse(triggerText, out var trigger)
            || !TryLong(reader, 4, out var started) || !IsTicks(started))
        {
            return false;
        }

        DateTimeOffset? plannedEnd = null;
        if (!reader.IsDBNull(5))
        {
            if (!TryLong(reader, 5, out var planned) || !IsTicks(planned))
            {
                return false;
            }

            plannedEnd = new DateTimeOffset(planned, TimeSpan.Zero);
        }

        session = new ActiveLocalSession
        {
            SessionId = sessionId,
            ProfileId = profileId,
            TriggerKind = trigger,
            StartedAtUtc = new DateTimeOffset(started, TimeSpan.Zero),
            PlannedEndAtUtc = plannedEnd
        };

        return IsValid(session);
    }

    private static bool IsValid(ActiveLocalSession session) =>
        StateIdRules.IsValid(session.SessionId)
        && StateIdRules.IsValid(session.ProfileId)
        && Enum.IsDefined(session.TriggerKind)
        && (session.PlannedEndAtUtc is null || session.PlannedEndAtUtc > session.StartedAtUtc);

    private static bool IsTicks(long ticks) => ticks >= DateTimeOffset.MinValue.UtcTicks && ticks <= DateTimeOffset.MaxValue.UtcTicks;

    private static async Task<StartupSelectionRecord> ReadSelectionAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction, @"
SELECT state_version, auto_start_on_launch, selection_mode, explicit_profile_ids, last_used_profile_ids
FROM startup_selection WHERE selection_id = 1;");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new StartupSelectionRecord(StartupSelectionStatus.Default, StartupProfileSelection.Default);
        }

        if (!TryLong(reader, 0, out var version))
        {
            return Unreadable(StartupSelectionStatus.Corrupt);
        }

        if (version > StateVersion)
        {
            return Unreadable(StartupSelectionStatus.UnsupportedVersion);
        }

        if (version == StateVersion
            && TryFlag(reader, 1, out var autoStart)
            && TryText(reader, 2, out var modeText) && ParseMode(modeText) is { } mode
            && TryIds(reader, 3, out var explicitIds)
            && TryIds(reader, 4, out var lastUsedIds))
        {
            var selection = new StartupProfileSelection
            {
                AutoStartBlockingOnLaunch = autoStart,
                SelectionMode = mode,
                ExplicitProfileIds = explicitIds,
                LastUsedProfileIds = lastUsedIds
            };

            if (selection.IsValid())
            {
                return new StartupSelectionRecord(StartupSelectionStatus.Valid, selection);
            }
        }

        return Unreadable(StartupSelectionStatus.Corrupt);

        static StartupSelectionRecord Unreadable(StartupSelectionStatus status) =>
            new(status, StartupProfileSelection.Default);
    }

    private static async Task WriteSelectionAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        StartupProfileSelection selection,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction, @"
INSERT INTO startup_selection(selection_id, state_version, auto_start_on_launch, selection_mode, explicit_profile_ids, last_used_profile_ids)
VALUES (1, $state_version, $auto_start, $mode, $explicit, $last_used)
ON CONFLICT(selection_id) DO UPDATE SET
    state_version = excluded.state_version,
    auto_start_on_launch = excluded.auto_start_on_launch,
    selection_mode = excluded.selection_mode,
    explicit_profile_ids = excluded.explicit_profile_ids,
    last_used_profile_ids = excluded.last_used_profile_ids;");
        command.Parameters.AddWithValue("$state_version", StateVersion);
        command.Parameters.AddWithValue("$auto_start", selection.AutoStartBlockingOnLaunch ? 1 : 0);
        command.Parameters.AddWithValue("$mode", selection.SelectionMode == StartupSelectionMode.Explicit ? "explicit" : "lastUsed");
        command.Parameters.AddWithValue("$explicit", JsonSerializer.Serialize(selection.ExplicitProfileIds));
        command.Parameters.AddWithValue("$last_used", JsonSerializer.Serialize(selection.LastUsedProfileIds));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static StartupSelectionMode? ParseMode(string text) => text switch
    {
        "lastUsed" => StartupSelectionMode.LastUsed,
        "explicit" => StartupSelectionMode.Explicit,
        _ => null
    };

    private static bool TryIds(SqliteDataReader reader, int ordinal, out IReadOnlyList<string> ids)
    {
        ids = [];
        if (!TryText(reader, ordinal, out var json))
        {
            return false;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<string[]>(json);
            if (parsed is null || parsed.Any(x => x is null))
            {
                return false;
            }

            ids = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryText(SqliteDataReader reader, int ordinal, out string value)
    {
        value = reader.GetFieldType(ordinal) == typeof(string) ? reader.GetString(ordinal) : null!;
        return value is not null;
    }

    private static bool TryLong(SqliteDataReader reader, int ordinal, out long value)
    {
        var isLong = reader.GetFieldType(ordinal) == typeof(long);
        value = isLong ? reader.GetInt64(ordinal) : -1;
        return isLong;
    }

    private static bool TryFlag(SqliteDataReader reader, int ordinal, out bool value)
    {
        value = false;
        if (!TryLong(reader, ordinal, out var raw) || raw is not (0 or 1))
        {
            return false;
        }

        value = raw == 1;
        return true;
    }
}
