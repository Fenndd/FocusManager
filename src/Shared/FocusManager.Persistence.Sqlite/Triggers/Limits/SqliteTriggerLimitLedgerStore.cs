using System.Globalization;
using FocusManager.Core.Triggers.Limits;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Triggers.Limits;

/// <summary>
/// Device-local daily limit counters, launch anchors and charged usage spans in the profile database (TRG-003, TRG-004,
/// C9, C10), in the <c>trigger_limit_counters</c>, <c>trigger_limit_anchors</c> and <c>trigger_limit_coverage</c> tables
/// that schema versions 5 (counters, anchors) and 7 (coverage) of <see cref="SqliteProfileStoreMigrations"/> create. Nothing here is synchronized.
/// </summary>
/// <remarks>
/// Every operation checks the schema version inside its own transaction, as <see cref="Timers.SqliteSessionTimerStore"/>
/// does: an older database is upgraded through the shared migration list, and a newer or negative one is refused with
/// <see cref="ProfileStoreVersionException"/> without changes. A row with a newer <c>state_version</c> or unreadable values
/// is reported as <see cref="LimitRowStatus.UnsupportedVersion"/> or <see cref="LimitRowStatus.Corrupt"/>, is left as it is,
/// and makes an <see cref="ExecuteAsync{T}"/> step that would overwrite it throw without writing anything.
/// <see cref="ExecuteAsync{T}"/> runs the whole read-decide-write step in one <c>BEGIN IMMEDIATE</c> transaction, so a second
/// handle (another store instance or process) on the same file waits for the first step to finish and then reads its result.
/// </remarks>
public sealed partial class SqliteTriggerLimitLedgerStore : ILimitLedgerStore, IAsyncDisposable, IDisposable
{
    /// <summary>The row format this build reads and writes.</summary>
    public const int RowVersion = 1;

    private const int BusyTimeoutSeconds = 30;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SqliteProfileStoreOptions _options;
    private readonly string _databasePath;
    private readonly string _connectionString;

    // Guarded by _gate.
    private bool _disposed;

    public SqliteTriggerLimitLedgerStore(SqliteProfileStoreOptions options)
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

    public Task<LimitCounterRead> ReadCounterAsync(LimitCounterKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        return RunAsync(write: false, cancellationToken, (connection, transaction) =>
            Task.FromResult(ReadCounterRow(connection, transaction, key)));
    }

    public Task<LimitAnchorRead> ReadAnchorAsync(string limitId, string targetId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(limitId);
        ArgumentException.ThrowIfNullOrEmpty(targetId);

        return RunAsync(write: false, cancellationToken, (connection, transaction) =>
            Task.FromResult(ReadAnchorRow(connection, transaction, limitId, targetId)));
    }

    public Task<T> ExecuteAsync<T>(Func<ILimitLedgerTransaction, T> work, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);

        // An exception from the work leaves the transaction uncommitted, which rolls it back.
        return RunAsync(write: true, cancellationToken, (connection, transaction) =>
            Task.FromResult(work(new LedgerTransaction(connection, transaction))));
    }

    public Task DeleteLimitAsync(string limitId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(limitId);

        return RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using (var counters = CreateCommand(connection, transaction, "DELETE FROM trigger_limit_counters WHERE limit_id = $limit_id;"))
            {
                counters.Parameters.AddWithValue("$limit_id", limitId);
                await counters.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var anchors = CreateCommand(connection, transaction, "DELETE FROM trigger_limit_anchors WHERE limit_id = $limit_id;"))
            {
                anchors.Parameters.AddWithValue("$limit_id", limitId);
                await anchors.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var coverage = CreateCommand(connection, transaction, "DELETE FROM trigger_limit_coverage WHERE limit_id = $limit_id;"))
            {
                coverage.Parameters.AddWithValue("$limit_id", limitId);
                await coverage.ExecuteNonQueryAsync(cancellationToken);
            }

            return true;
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
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    private static LimitCounterRead ReadCounterRow(SqliteConnection connection, SqliteTransaction transaction, LimitCounterKey key)
    {
        using var command = CreateCommand(connection, transaction, @"
SELECT state_version, counter_value FROM trigger_limit_counters
WHERE limit_id = $limit_id AND device_date = $device_date AND counter = $counter;");
        command.Parameters.AddWithValue("$limit_id", key.LimitId);
        command.Parameters.AddWithValue("$device_date", DateText(key.DeviceDate));
        command.Parameters.AddWithValue("$counter", CounterText(key.Counter));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return LimitCounterRead.Missing;
        }

        if (reader.GetFieldType(0) != typeof(long))
        {
            return new LimitCounterRead(LimitRowStatus.Corrupt, 0);
        }

        var version = reader.GetInt64(0);
        if (version > RowVersion)
        {
            return new LimitCounterRead(LimitRowStatus.UnsupportedVersion, 0);
        }

        if (version != RowVersion || reader.GetFieldType(1) != typeof(long) || reader.GetInt64(1) < 0)
        {
            return new LimitCounterRead(LimitRowStatus.Corrupt, 0);
        }

        return new LimitCounterRead(LimitRowStatus.Valid, reader.GetInt64(1));
    }

    private static LimitAnchorRead ReadAnchorRow(SqliteConnection connection, SqliteTransaction transaction, string limitId, string targetId)
    {
        using var command = CreateCommand(connection, transaction, @"
SELECT state_version, boot_id, monotonic_ticks FROM trigger_limit_anchors
WHERE limit_id = $limit_id AND target_id = $target_id;");
        command.Parameters.AddWithValue("$limit_id", limitId);
        command.Parameters.AddWithValue("$target_id", targetId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return LimitAnchorRead.Missing;
        }

        if (reader.GetFieldType(0) != typeof(long))
        {
            return new LimitAnchorRead(LimitRowStatus.Corrupt, null);
        }

        var version = reader.GetInt64(0);
        if (version > RowVersion)
        {
            return new LimitAnchorRead(LimitRowStatus.UnsupportedVersion, null);
        }

        var bootIdValid = reader.IsDBNull(1) || reader.GetFieldType(1) == typeof(string);
        if (version != RowVersion || !bootIdValid || reader.GetFieldType(2) != typeof(long))
        {
            return new LimitAnchorRead(LimitRowStatus.Corrupt, null);
        }

        var bootId = reader.IsDBNull(1) ? null : reader.GetString(1);
        var anchor = new LimitAnchor(limitId, targetId, bootId, TimeSpan.FromTicks(reader.GetInt64(2)));
        return new LimitAnchorRead(LimitRowStatus.Valid, anchor);
    }

    private static LimitCoverageRead ReadCoverageRows(SqliteConnection connection, SqliteTransaction transaction, string limitId)
    {
        using var command = CreateCommand(connection, transaction, @"
SELECT boot_id, start_monotonic_ticks, state_version, start_wall_utc_ticks, end_monotonic_ticks, end_wall_utc_ticks, position
FROM trigger_limit_coverage WHERE limit_id = $limit_id ORDER BY position;");
        command.Parameters.AddWithValue("$limit_id", limitId);
        using var reader = command.ExecuteReader();

        var segments = new List<LimitCoverageSegment>();
        var corrupt = false;
        var newer = false;
        var any = false;
        while (reader.Read())
        {
            any = true;
            if (reader.GetFieldType(2) != typeof(long))
            {
                corrupt = true;
                continue;
            }

            var version = reader.GetInt64(2);
            if (version > RowVersion)
            {
                newer = true;
                continue;
            }

            if (version != RowVersion
                || reader.GetFieldType(0) != typeof(string)
                || reader.GetFieldType(1) != typeof(long)
                || reader.GetFieldType(3) != typeof(long)
                || reader.GetFieldType(4) != typeof(long)
                || reader.GetFieldType(5) != typeof(long)
                || reader.GetFieldType(6) != typeof(long))
            {
                corrupt = true;
                continue;
            }

            var startMonotonic = reader.GetInt64(1);
            var endMonotonic = reader.GetInt64(4);
            var startWall = reader.GetInt64(3);
            var endWall = reader.GetInt64(5);
            if (endMonotonic <= startMonotonic || !IsWallTicks(startWall) || !IsWallTicks(endWall))
            {
                corrupt = true;
                continue;
            }

            segments.Add(new LimitCoverageSegment(
                reader.GetString(0),
                new LimitCoveragePoint(TimeSpan.FromTicks(startMonotonic), new DateTimeOffset(startWall, TimeSpan.Zero)),
                new LimitCoveragePoint(TimeSpan.FromTicks(endMonotonic), new DateTimeOffset(endWall, TimeSpan.Zero))));
        }

        if (!any)
        {
            return LimitCoverageRead.Missing;
        }

        if (newer)
        {
            return new LimitCoverageRead(LimitRowStatus.UnsupportedVersion, []);
        }

        return corrupt ? new LimitCoverageRead(LimitRowStatus.Corrupt, []) : new LimitCoverageRead(LimitRowStatus.Valid, segments);
    }

    private static bool IsWallTicks(long ticks) => ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks;

    /// <summary>The step handed to <see cref="ExecuteAsync{T}"/>: it works on the connection that already holds the write lock.</summary>
    private sealed class LedgerTransaction(SqliteConnection connection, SqliteTransaction transaction) : ILimitLedgerTransaction
    {
        public LimitCounterRead ReadCounter(LimitCounterKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return ReadCounterRow(connection, transaction, key);
        }

        public LimitAnchorRead ReadAnchor(string limitId, string targetId)
        {
            ArgumentException.ThrowIfNullOrEmpty(limitId);
            ArgumentException.ThrowIfNullOrEmpty(targetId);
            return ReadAnchorRow(connection, transaction, limitId, targetId);
        }

        public LimitCoverageRead ReadCoverage(string limitId)
        {
            ArgumentException.ThrowIfNullOrEmpty(limitId);
            return ReadCoverageRows(connection, transaction, limitId);
        }

        public void WriteCounter(LimitCounterKey key, long value)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            RequireWritable(ReadCounterRow(connection, transaction, key).Status);

            using var command = CreateCommand(connection, transaction, @"
INSERT INTO trigger_limit_counters(limit_id, device_date, counter, state_version, counter_value)
VALUES ($limit_id, $device_date, $counter, $state_version, $value)
ON CONFLICT(limit_id, device_date, counter) DO UPDATE SET
    state_version = excluded.state_version,
    counter_value = excluded.counter_value;");
            command.Parameters.AddWithValue("$limit_id", key.LimitId);
            command.Parameters.AddWithValue("$device_date", DateText(key.DeviceDate));
            command.Parameters.AddWithValue("$counter", CounterText(key.Counter));
            command.Parameters.AddWithValue("$state_version", RowVersion);
            command.Parameters.AddWithValue("$value", value);
            command.ExecuteNonQuery();
        }

        public void WriteAnchor(LimitAnchor anchor)
        {
            ArgumentNullException.ThrowIfNull(anchor);
            RequireWritable(ReadAnchorRow(connection, transaction, anchor.LimitId, anchor.TargetId).Status);

            using var command = CreateCommand(connection, transaction, @"
INSERT INTO trigger_limit_anchors(limit_id, target_id, state_version, boot_id, monotonic_ticks)
VALUES ($limit_id, $target_id, $state_version, $boot_id, $monotonic)
ON CONFLICT(limit_id, target_id) DO UPDATE SET
    state_version = excluded.state_version,
    boot_id = excluded.boot_id,
    monotonic_ticks = excluded.monotonic_ticks;");
            command.Parameters.AddWithValue("$limit_id", anchor.LimitId);
            command.Parameters.AddWithValue("$target_id", anchor.TargetId);
            command.Parameters.AddWithValue("$state_version", RowVersion);
            command.Parameters.AddWithValue("$boot_id", (object?)anchor.BootId ?? DBNull.Value);
            command.Parameters.AddWithValue("$monotonic", anchor.Monotonic.Ticks);
            command.ExecuteNonQuery();
        }

        public void WriteCoverage(string limitId, IReadOnlyList<LimitCoverageSegment> segments)
        {
            ArgumentException.ThrowIfNullOrEmpty(limitId);
            ArgumentNullException.ThrowIfNull(segments);
            RequireWritable(ReadCoverageRows(connection, transaction, limitId).Status);

            using (var delete = CreateCommand(connection, transaction, "DELETE FROM trigger_limit_coverage WHERE limit_id = $limit_id;"))
            {
                delete.Parameters.AddWithValue("$limit_id", limitId);
                delete.ExecuteNonQuery();
            }

            var position = 0;
            foreach (var segment in segments)
            {
                using var insert = CreateCommand(connection, transaction, @"
INSERT INTO trigger_limit_coverage(limit_id, position, state_version, boot_id, start_monotonic_ticks, start_wall_utc_ticks, end_monotonic_ticks, end_wall_utc_ticks)
VALUES ($limit_id, $position, $state_version, $boot_id, $start_monotonic, $start_wall, $end_monotonic, $end_wall);");
                insert.Parameters.AddWithValue("$limit_id", limitId);
                insert.Parameters.AddWithValue("$position", position++);
                insert.Parameters.AddWithValue("$boot_id", segment.BootId);
                insert.Parameters.AddWithValue("$start_monotonic", segment.Start.Monotonic.Ticks);
                insert.Parameters.AddWithValue("$state_version", RowVersion);
                insert.Parameters.AddWithValue("$start_wall", segment.Start.WallClockUtc.UtcTicks);
                insert.Parameters.AddWithValue("$end_monotonic", segment.End.Monotonic.Ticks);
                insert.Parameters.AddWithValue("$end_wall", segment.End.WallClockUtc.UtcTicks);
                insert.ExecuteNonQuery();
            }
        }

        public TargetUsageRead ReadTargetUsage(LimitTarget target, DateOnly date) =>
            ReadUsageRows(connection, transaction, target, date, null, 0, 0);

        public TargetUsageRead ReadTouches(LimitTarget target, string bootId, long startTicks, long endTicks) =>
            ReadUsageRows(connection, transaction, target, null, bootId, startTicks, endTicks);

        public void UpdateTargetUsage(LimitTarget target, IReadOnlyList<TargetUsageSpan> before, IReadOnlyList<TargetUsageSpan> after) =>
            WriteUsageRows(connection, transaction, target, before, after);

        public TargetLaunchRead ReadTargetLaunches(LimitTarget target, DateOnly date) =>
            ReadLaunchCounts(connection, transaction, target, date);

        public void WriteTargetLaunches(LimitTarget target, DateOnly date, TargetLaunchCounts counts)
        {
            RequireWritable(ReadTargetLaunches(target, date).Status);
            WriteLaunchCounts(connection, transaction, target, date, counts);
        }

        public LaunchReceiptRead ReadLaunchReceipt(Guid eventId) =>
            ReadReceipt(connection, transaction, eventId);

        public void WriteLaunchReceipt(LaunchReceipt receipt) =>
            WriteReceipt(connection, transaction, receipt);

        public LegacyLaunchRead ReadLegacyLaunches(LimitTarget target, DateOnly date) =>
            ReadAttributedLegacyLaunches(connection, transaction, target, date);

        private static void RequireWritable(LimitRowStatus status)
        {
            if (status is not (LimitRowStatus.Missing or LimitRowStatus.Valid))
            {
                throw new InvalidOperationException($"A stored limit row is {status}; it is left unchanged and the step is not stored.");
            }
        }
    }

    private static SqliteCommand CreateCommand(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }

    private static string DateText(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string CounterText(LimitCounter counter) => counter switch
    {
        LimitCounter.UsageTicks => "usage_ticks",
        LimitCounter.Launches => "launches",
        LimitCounter.DeniedAttempts => "denied_attempts",
        _ => throw new ArgumentOutOfRangeException(nameof(counter))
    };
}
