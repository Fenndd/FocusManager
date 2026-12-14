using FocusManager.Core.Triggers.Timers;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Triggers.Timers;

/// <summary>
/// Device-local timer state in the profile database (T088, PROT-010), in the <c>session_timers</c> table
/// that schema version 2 of <see cref="SqliteProfileStoreMigrations"/> creates. Nothing here is synchronized.
/// </summary>
/// <remarks>
/// Every operation checks the schema version inside its own transaction, as <see cref="SqliteProfileStore"/>
/// does: an older database is upgraded through the shared migration list, and a newer or negative one
/// is refused with <see cref="ProfileStoreVersionException"/> without changes. A row with a newer
/// <c>state_version</c> or unreadable values is returned as <see cref="SessionTimerRecordStatus.UnsupportedVersion"/>
/// or <see cref="SessionTimerRecordStatus.Corrupt"/> and left as it is.
/// </remarks>
public sealed class SqliteSessionTimerStore : ISessionTimerStore, IAsyncDisposable, IDisposable
{
    /// <summary>The row format this build reads and writes.</summary>
    public const int StateVersion = 1;

    private const int BusyTimeoutSeconds = 30;

    private const string SelectColumns = @"
SELECT timer_id, state_version, protection, phase, duration_ticks, consumed_ticks, checkpoint_boot_id,
       checkpoint_has_monotonic, checkpoint_monotonic_ticks, checkpoint_wall_utc_ticks,
       checkpoint_wall_trusted, elapsed_unverified, expiry_reported
FROM session_timers";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SqliteProfileStoreOptions _options;
    private readonly string _databasePath;
    private readonly string _connectionString;

    // Guarded by _gate.
    private bool _disposed;

    public SqliteSessionTimerStore(SqliteProfileStoreOptions options)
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

    public async Task<IReadOnlyList<SessionTimerRecord>> LoadAllAsync(CancellationToken cancellationToken = default)
    {
        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, SelectColumns + " ORDER BY timer_id;");
            var result = new List<SessionTimerRecord>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                result.Add(ReadRecord(reader));
            }

            return (IReadOnlyList<SessionTimerRecord>)result;
        });
    }

    public async Task<SessionTimerRecord?> LoadAsync(string timerId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(timerId);

        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, SelectColumns + " WHERE timer_id = $timer_id;");
            command.Parameters.AddWithValue("$timer_id", timerId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken) ? ReadRecord(reader) : null;
        });
    }

    public async Task SaveAsync(SessionTimerState state, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!IsValid(state))
        {
            throw new ArgumentException("The timer state is not valid.", nameof(state));
        }

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, @"
INSERT INTO session_timers(timer_id, state_version, protection, phase, duration_ticks, consumed_ticks,
    checkpoint_boot_id, checkpoint_has_monotonic, checkpoint_monotonic_ticks, checkpoint_wall_utc_ticks,
    checkpoint_wall_trusted, elapsed_unverified, expiry_reported)
VALUES ($timer_id, $state_version, $protection, $phase, $duration, $consumed, $boot_id, $has_monotonic,
    $monotonic, $wall, $wall_trusted, $unverified, $reported)
ON CONFLICT(timer_id) DO UPDATE SET
    state_version = excluded.state_version,
    protection = excluded.protection,
    phase = excluded.phase,
    duration_ticks = excluded.duration_ticks,
    consumed_ticks = excluded.consumed_ticks,
    checkpoint_boot_id = excluded.checkpoint_boot_id,
    checkpoint_has_monotonic = excluded.checkpoint_has_monotonic,
    checkpoint_monotonic_ticks = excluded.checkpoint_monotonic_ticks,
    checkpoint_wall_utc_ticks = excluded.checkpoint_wall_utc_ticks,
    checkpoint_wall_trusted = excluded.checkpoint_wall_trusted,
    elapsed_unverified = excluded.elapsed_unverified,
    expiry_reported = excluded.expiry_reported;");
            command.Parameters.AddWithValue("$timer_id", state.TimerId);
            command.Parameters.AddWithValue("$state_version", StateVersion);
            command.Parameters.AddWithValue("$protection", ProtectionText(state.Protection));
            command.Parameters.AddWithValue("$phase", PhaseText(state.Phase));
            command.Parameters.AddWithValue("$duration", state.Duration.Ticks);
            command.Parameters.AddWithValue("$consumed", state.Consumed.Ticks);
            command.Parameters.AddWithValue("$boot_id", (object?)state.CheckpointBootId ?? DBNull.Value);
            command.Parameters.AddWithValue("$has_monotonic", state.CheckpointHasMonotonic ? 1 : 0);
            command.Parameters.AddWithValue("$monotonic", state.CheckpointMonotonic.Ticks);
            command.Parameters.AddWithValue("$wall", state.CheckpointWallClockUtc.UtcTicks);
            command.Parameters.AddWithValue("$wall_trusted", state.CheckpointWallClockTrusted ? 1 : 0);
            command.Parameters.AddWithValue("$unverified", state.ElapsedUnverified ? 1 : 0);
            command.Parameters.AddWithValue("$reported", state.ExpiryReported ? 1 : 0);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        });
    }

    public async Task<bool> DeleteAsync(string timerId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(timerId);

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, "DELETE FROM session_timers WHERE timer_id = $timer_id;");
            command.Parameters.AddWithValue("$timer_id", timerId);
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        });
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

    // Must be called while holding _gate.
    private void ReleaseDatabaseFile()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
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

    private static SessionTimerRecord ReadRecord(SqliteDataReader reader)
    {
        var timerId = reader.GetString(0);

        if (reader.GetFieldType(1) == typeof(long))
        {
            var version = reader.GetInt64(1);
            if (version > StateVersion)
            {
                return new SessionTimerRecord(timerId, SessionTimerRecordStatus.UnsupportedVersion, null);
            }

            if (version == StateVersion && TryReadState(reader, timerId, out var state))
            {
                return new SessionTimerRecord(timerId, SessionTimerRecordStatus.Valid, state);
            }
        }

        return new SessionTimerRecord(timerId, SessionTimerRecordStatus.Corrupt, null);
    }

    private static bool TryReadState(SqliteDataReader reader, string timerId, out SessionTimerState state)
    {
        state = null!;
        try
        {
            if (!TryText(reader, 2, out var protectionText) || ParseProtection(protectionText) is not { } protection
                || !TryText(reader, 3, out var phaseText) || ParsePhase(phaseText) is not { } phase
                || !TryLong(reader, 4, out var duration)
                || !TryLong(reader, 5, out var consumed)
                || !TryOptionalText(reader, 6, out var bootId)
                || !TryFlag(reader, 7, out var hasMonotonic)
                || !TryLong(reader, 8, out var monotonic)
                || !TryLong(reader, 9, out var wall)
                || !TryFlag(reader, 10, out var wallTrusted)
                || !TryFlag(reader, 11, out var unverified)
                || !TryFlag(reader, 12, out var reported)
                || wall < DateTimeOffset.MinValue.UtcTicks || wall > DateTimeOffset.MaxValue.UtcTicks)
            {
                return false;
            }

            state = new SessionTimerState
            {
                TimerId = timerId,
                Protection = protection,
                Phase = phase,
                Duration = TimeSpan.FromTicks(duration),
                Consumed = TimeSpan.FromTicks(consumed),
                CheckpointBootId = bootId,
                CheckpointHasMonotonic = hasMonotonic,
                CheckpointMonotonic = TimeSpan.FromTicks(monotonic),
                CheckpointWallClockUtc = new DateTimeOffset(wall, TimeSpan.Zero),
                CheckpointWallClockTrusted = wallTrusted,
                ElapsedUnverified = unverified,
                ExpiryReported = reported
            };

            return IsValid(state);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            return false;
        }
    }

    private static bool IsValid(SessionTimerState state)
    {
        return state.TimerId.Length > 0
            && state.Duration > TimeSpan.Zero
            && state.Consumed >= TimeSpan.Zero
            && state.Consumed <= state.Duration
            && state.CheckpointMonotonic >= TimeSpan.Zero
            && (state.Phase == SessionTimerPhase.Expired) == (state.Consumed == state.Duration)
            && (!state.ExpiryReported || state.Phase == SessionTimerPhase.Expired);
    }

    private static bool TryText(SqliteDataReader reader, int ordinal, out string value)
    {
        value = reader.GetFieldType(ordinal) == typeof(string) ? reader.GetString(ordinal) : null!;
        return value is not null;
    }

    private static bool TryOptionalText(SqliteDataReader reader, int ordinal, out string? value)
    {
        value = null;
        if (reader.IsDBNull(ordinal))
        {
            return true;
        }

        return TryText(reader, ordinal, out value!);
    }

    private static bool TryLong(SqliteDataReader reader, int ordinal, out long value)
    {
        value = reader.GetFieldType(ordinal) == typeof(long) ? reader.GetInt64(ordinal) : -1;
        return reader.GetFieldType(ordinal) == typeof(long);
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

    private static string ProtectionText(SessionTimerProtection protection) => protection switch
    {
        SessionTimerProtection.Normal => "normal",
        SessionTimerProtection.Friction => "friction",
        SessionTimerProtection.Password => "password",
        SessionTimerProtection.Strict => "strict",
        _ => throw new ArgumentOutOfRangeException(nameof(protection))
    };

    private static SessionTimerProtection? ParseProtection(string text) => text switch
    {
        "normal" => SessionTimerProtection.Normal,
        "friction" => SessionTimerProtection.Friction,
        "password" => SessionTimerProtection.Password,
        "strict" => SessionTimerProtection.Strict,
        _ => null
    };

    private static string PhaseText(SessionTimerPhase phase) => phase switch
    {
        SessionTimerPhase.Running => "running",
        SessionTimerPhase.Paused => "paused",
        SessionTimerPhase.Expired => "expired",
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };

    private static SessionTimerPhase? ParsePhase(string text) => text switch
    {
        "running" => SessionTimerPhase.Running,
        "paused" => SessionTimerPhase.Paused,
        "expired" => SessionTimerPhase.Expired,
        _ => null
    };
}
