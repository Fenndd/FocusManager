using System.Globalization;
using FocusManager.Core.Statistics;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Statistics;

/// <summary>
/// Device-local personal statistics (T104, STAT-001 to STAT-005) in the profile database, created by schema version 6 of
/// <see cref="SqliteProfileStoreMigrations"/>. Records are offline and never leave the device here; the export is local only.
/// </summary>
/// <remarks>
/// Every operation checks the schema version inside its own transaction, as the device-local session store does: an older
/// database is upgraded through the shared migration list, and a newer or negative one is refused with
/// <see cref="ProfileStoreVersionException"/> without changes. Nothing is expired by age (P5). Only
/// <see cref="DeleteAllStatisticsAsync"/>, an explicit user deletion, removes records. Reads load the whole local data set and
/// apply the pure rules in <see cref="StatisticsCalculator"/>.
/// </remarks>
public sealed class SqliteStatisticsStore :
    IStatisticsRecorder,
    IStatisticsReader,
    IAsyncDisposable,
    IDisposable
{
    private const int BusyTimeoutSeconds = 30;
    private const string DateFormat = "yyyy-MM-dd";
    // Whole seconds, as in the contract example; sub-second precision is kept in storage only.
    private const string UtcFormat = "yyyy-MM-dd'T'HH':'mm':'ss'Z'";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SqliteStatisticsStoreOptions _options;
    private readonly SqliteProfileStoreOptions _profileOptions;
    private readonly string _databasePath;
    private readonly string _connectionString;

    // Guarded by _gate.
    private bool _disposed;

    public SqliteStatisticsStore(SqliteStatisticsStoreOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        _options = options;
        _profileOptions = new SqliteProfileStoreOptions { DatabasePath = options.DatabasePath };
        _databasePath = Path.GetFullPath(options.DatabasePath.Trim());
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            DefaultTimeout = BusyTimeoutSeconds
        }.ToString();
    }

    private static int LatestSchemaVersion => SqliteProfileStoreMigrations.All.Count;

    // ---- Recording -------------------------------------------------------------------------------------------------

    public async Task RecordSessionAsync(SessionRecord session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ValidateIdentifier(session.SessionId, nameof(session.SessionId));
        ValidateIdentifier(session.ProfileId, nameof(session.ProfileId));
        ValidateDuration(session.ActualDurationSeconds, nameof(session.ActualDurationSeconds));
        if (session.PlannedDurationSeconds is { } planned)
        {
            ValidateDuration(planned, nameof(session.PlannedDurationSeconds));
        }

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            var zone = session.Zone ?? RecordingZone.At(_options.Clock.LocalTimeZone, session.StartedAtUtc);
            await SqliteRestHistory.CaptureFirstSessionAsync(connection, transaction, session.ProfileId,
                _options.Clock, cancellationToken);
            await using var command = CreateCommand(connection, transaction, """
                INSERT INTO statistics_sessions (
                    session_id, profile_id, started_at_utc_ticks, ended_at_utc_ticks,
                    actual_duration_seconds, planned_duration_seconds, outcome, zone_id, offset_minutes)
                VALUES ($sessionId, $profileId, $startedTicks, $endedTicks, $actual, $planned, $outcome, $zone, $offset)
                ON CONFLICT (session_id) DO UPDATE SET
                    profile_id = excluded.profile_id,
                    started_at_utc_ticks = excluded.started_at_utc_ticks,
                    ended_at_utc_ticks = excluded.ended_at_utc_ticks,
                    actual_duration_seconds = excluded.actual_duration_seconds,
                    planned_duration_seconds = excluded.planned_duration_seconds,
                    outcome = excluded.outcome;
                """);
            // Recovering the same session after travel must retain its original zone.
            BindZone(command, zone);
            command.Parameters.AddWithValue("$sessionId", session.SessionId);
            command.Parameters.AddWithValue("$profileId", session.ProfileId);
            command.Parameters.AddWithValue("$startedTicks", session.StartedAtUtc.UtcTicks);
            command.Parameters.AddWithValue("$endedTicks", session.EndedAtUtc.UtcTicks);
            command.Parameters.AddWithValue("$actual", session.ActualDurationSeconds);
            command.Parameters.AddWithValue("$planned", (object?)session.PlannedDurationSeconds ?? DBNull.Value);
            command.Parameters.AddWithValue("$outcome", OutcomeToText(session.Outcome));
            await command.ExecuteNonQueryAsync(cancellationToken);
            await BumpRevisionAsync(connection, transaction, cancellationToken);
            return 0;
        });
    }

    public async Task AddUsageAsync(UsageRecord usage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(usage);
        ValidateTarget(usage.Target, nameof(usage.Target));
        ValidateDuration(usage.DurationSeconds, nameof(usage.DurationSeconds));

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, """
                INSERT INTO statistics_usage (usage_date, category, target, duration_seconds, zone_id, offset_minutes)
                VALUES ($date, $category, $target, $duration, $zone, $offset)
                ON CONFLICT (usage_date, category, target, zone_id, offset_minutes) DO UPDATE SET
                    duration_seconds = duration_seconds + excluded.duration_seconds;
                """);
            BindZone(command, usage.Zone ?? RecordingZone.OnDate(_options.Clock.LocalTimeZone, usage.Date));
            command.Parameters.AddWithValue("$date", usage.Date.ToString(DateFormat, CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$category", UsageCategoryToText(usage.Category));
            command.Parameters.AddWithValue("$target", usage.Target);
            command.Parameters.AddWithValue("$duration", usage.DurationSeconds);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await BumpRevisionAsync(connection, transaction, cancellationToken);
            return 0;
        });
    }

    public async Task<bool> RecordBlockedAttemptAsync(BlockedAttemptRecord attempt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ValidateIdentifier(attempt.EventId, nameof(attempt.EventId));
        ValidateTarget(attempt.Target, nameof(attempt.Target));

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, """
                INSERT OR IGNORE INTO statistics_blocked_attempts (event_id, category, target, attempted_at_utc_ticks, zone_id, offset_minutes)
                VALUES ($eventId, $category, $target, $ticks, $zone, $offset);
                """);
            BindZone(command, attempt.Zone ?? RecordingZone.At(_options.Clock.LocalTimeZone, attempt.AttemptedAtUtc));
            command.Parameters.AddWithValue("$eventId", attempt.EventId);
            command.Parameters.AddWithValue("$category", AttemptCategoryToText(attempt.Category));
            command.Parameters.AddWithValue("$target", attempt.Target);
            command.Parameters.AddWithValue("$ticks", attempt.AttemptedAtUtc.UtcTicks);
            var inserted = await command.ExecuteNonQueryAsync(cancellationToken) == 1;
            if (inserted)
            {
                await BumpRevisionAsync(connection, transaction, cancellationToken);
            }

            return inserted;
        });
    }

    // ---- Reading ---------------------------------------------------------------------------------------------------

    public async Task<DayStatistics> GetDayAsync(DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var data = await LoadDataAsync(cancellationToken);
        return StatisticsCalculator.Day(data, day, zone);
    }

    public async Task<PeriodComparison> GetDayComparisonAsync(DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var data = await LoadDataAsync(cancellationToken);
        return StatisticsCalculator.DayComparison(data, day, zone);
    }

    public async Task<PeriodComparison> GetWeekComparisonAsync(DateOnly anyDayInWeek, TimeZoneInfo zone, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var data = await LoadDataAsync(cancellationToken);
        return StatisticsCalculator.WeekComparison(data, anyDayInWeek, zone);
    }

    public async Task<IReadOnlyList<SessionRecord>> GetSessionHistoryAsync(CancellationToken cancellationToken = default)
    {
        var data = await LoadDataAsync(cancellationToken);
        return data.Sessions;
    }

    public async Task<ProgressSummary> GetProgressAsync(
        DateOnly asOf,
        TimeZoneInfo zone,
        IReadOnlySet<DateOnly> restDays,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(restDays);
        var today = DateOnly.FromDateTime(_options.Clock.GetLocalNow().DateTime);
        var data = await LoadDataAsync(cancellationToken, asOf == today ? today : null);
        return StatisticsCalculator.Progress(data, asOf, zone, restDays);
    }

    /// <summary>
    /// The local <c>StatisticsDocument</c> of one device date (bucket <c>{date}_{deviceId}</c>), as a read-only export.
    /// Sessions are those completing on the date; the progress counts follow <see cref="StatisticsCalculator.Day"/>.
    /// </summary>
    public async Task<StatisticsDailyDocument> ExportDayAsync(DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zone);
        // A concurrent write (including explicit deletion) must not stamp older rows with its newer revision.
        var (data, revision) = await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
            (await ReadDataAsync(connection, transaction, null, cancellationToken),
             await ReadRevisionAsync(connection, transaction, cancellationToken)));
        var stats = StatisticsCalculator.Day(data, day, zone);
        var dateText = day.ToString(DateFormat, CultureInfo.InvariantCulture);

        return new StatisticsDailyDocument(
            SchemaVersion: 1,
            DocumentKind: "statistics",
            BucketId: $"{dateText}_{_options.DeviceId}",
            Date: dateText,
            DeviceId: _options.DeviceId,
            Platform: _options.Platform,
            Usage: stats.Usage
                .Select(total => new UsageEntryDocument(UsageCategoryToText(total.Category), total.Target, total.DurationSeconds))
                .ToList(),
            Sessions: stats.Sessions
                .Select(session => new SessionHistoryEntryDocument(
                    session.SessionId,
                    session.ProfileId,
                    FormatUtc(session.StartedAtUtc),
                    FormatUtc(session.EndedAtUtc),
                    session.PlannedDurationSeconds,
                    session.ActualDurationSeconds,
                    OutcomeToText(session.Outcome)))
                .ToList(),
            BlockedAttempts: stats.BlockedAttempts
                .Select(total => new BlockedAttemptEntryDocument(
                    AttemptCategoryToText(total.Category),
                    total.Target,
                    total.Count,
                    FormatUtc(total.LastAttemptAtUtc)))
                .ToList(),
            Progress: new DailyProgressSummaryDocument(
                stats.FocusedSeconds,
                stats.CompletedSessionCount,
                stats.EndedEarlySessionCount),
            Sync: new SyncMetadataDocument(
                Revision: revision.Revision,
                UpdatedAtUtc: FormatUtc(revision.UpdatedAtUtc),
                ServerUpdatedAtUtc: null,
                LastModifiedByDeviceId: _options.DeviceId,
                Deleted: false,
                DeletedAtUtc: null));
    }

    /// <summary>
    /// Explicit user deletion of all local personal statistics. No other operation removes records, and technical cleanup
    /// never calls this (P5, STAT-005).
    /// </summary>
    public async Task DeleteAllStatisticsAsync(CancellationToken cancellationToken = default)
    {
        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            foreach (var table in new[] { "statistics_sessions", "statistics_usage", "statistics_blocked_attempts", "statistics_rest_history", "statistics_rest_calendar" })
            {
                await using var command = CreateCommand(connection, transaction, $"DELETE FROM {table};");
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await BumpRevisionAsync(connection, transaction, cancellationToken);
            return 0;
        });
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _gate.Wait();
            try
            {
                _disposed = true;
            }
            finally
            {
                _gate.Release();
            }

            _gate.Dispose();
            using var connection = new SqliteConnection(_connectionString);
            SqliteConnection.ClearPool(connection);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            await _gate.WaitAsync();
            try
            {
                _disposed = true;
            }
            finally
            {
                _gate.Release();
            }

            _gate.Dispose();
            await using var connection = new SqliteConnection(_connectionString);
            SqliteConnection.ClearPool(connection);
        }
    }

    // ---- Data loading ----------------------------------------------------------------------------------------------

    private Task<StatisticsData> LoadDataAsync(CancellationToken cancellationToken, DateOnly? observedDay = null) =>
        RunAsync(write: observedDay.HasValue, cancellationToken,
            (connection, transaction) => ReadDataAsync(connection, transaction, observedDay, cancellationToken));

    private static async Task<StatisticsData> ReadDataAsync(
        SqliteConnection connection, SqliteTransaction transaction, DateOnly? observedDay, CancellationToken cancellationToken)
    {
        var floor = observedDay is { } today
            ? await SqliteRestHistory.ObserveAsync(connection, transaction, today, cancellationToken)
            : null;

        var sessions = new List<SessionRecord>();
        await using (var command = CreateCommand(connection, transaction, """
            SELECT session_id, profile_id, started_at_utc_ticks, ended_at_utc_ticks,
                   actual_duration_seconds, planned_duration_seconds, outcome, zone_id, offset_minutes
            FROM statistics_sessions
            ORDER BY started_at_utc_ticks, session_id;
            """))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                sessions.Add(new SessionRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    new DateTimeOffset(reader.GetInt64(2), TimeSpan.Zero),
                    new DateTimeOffset(reader.GetInt64(3), TimeSpan.Zero),
                    reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    OutcomeFromText(reader.GetString(6)),
                    new RecordingZone(reader.GetString(7), reader.GetInt32(8))));
            }
        }

        var usage = new List<UsageRecord>();
        await using (var command = CreateCommand(connection, transaction,
            "SELECT usage_date, category, target, duration_seconds, zone_id, offset_minutes FROM statistics_usage;"))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                usage.Add(new UsageRecord(
                    DateOnly.ParseExact(reader.GetString(0), DateFormat, CultureInfo.InvariantCulture),
                    UsageCategoryFromText(reader.GetString(1)),
                    reader.GetString(2),
                    reader.GetInt32(3),
                    new RecordingZone(reader.GetString(4), reader.GetInt32(5))));
            }
        }

        var attempts = new List<BlockedAttemptRecord>();
        await using (var command = CreateCommand(connection, transaction,
            "SELECT event_id, category, target, attempted_at_utc_ticks, zone_id, offset_minutes FROM statistics_blocked_attempts;"))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                attempts.Add(new BlockedAttemptRecord(
                    reader.GetString(0),
                    AttemptCategoryFromText(reader.GetString(1)),
                    reader.GetString(2),
                    new DateTimeOffset(reader.GetInt64(3), TimeSpan.Zero),
                    new RecordingZone(reader.GetString(4), reader.GetInt32(5))));
            }
        }

        var history = await SqliteRestHistory.ReadAsync(connection, transaction, cancellationToken);
        return new StatisticsData(sessions, usage, attempts, history, floor);
    }

    private async Task<(long Revision, DateTimeOffset UpdatedAtUtc)> ReadRevisionAsync(
        SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction,
            "SELECT write_revision, last_write_utc_ticks FROM statistics_state WHERE state_id = 1;");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        // The row is created by the first write. Before that there is no revision and no write time.
        if (!await reader.ReadAsync(cancellationToken))
        {
            return (1, _options.Clock.GetUtcNow());
        }

        var revision = Math.Max(1, reader.GetInt64(0));
        var updated = new DateTimeOffset(reader.GetInt64(1), TimeSpan.Zero);
        return (revision, updated);
    }

    // ---- Shared helpers -------------------------------------------------------------------------------------------

    private async Task BumpRevisionAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction, """
            INSERT INTO statistics_state (state_id, write_revision, last_write_utc_ticks)
            VALUES (1, 1, $now)
            ON CONFLICT (state_id) DO UPDATE SET
                write_revision = write_revision + 1,
                last_write_utc_ticks = excluded.last_write_utc_ticks;
            """);
        command.Parameters.AddWithValue("$now", _options.Clock.GetUtcNow().UtcTicks);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void BindZone(SqliteCommand command, RecordingZone zone)
    {
        command.Parameters.AddWithValue("$zone", zone.Id);
        command.Parameters.AddWithValue("$offset", zone.OffsetMinutes);
    }

    private static SqliteCommand CreateCommand(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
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
                await using var profileStore = new SqliteProfileStore(_profileOptions);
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

    private static void ValidateIdentifier(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128)
        {
            throw new ArgumentException("The identifier must be 1 to 128 characters.", name);
        }
    }

    private static void ValidateTarget(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 255)
        {
            throw new ArgumentException("The target must be 1 to 255 characters.", name);
        }
    }

    private static void ValidateDuration(int value, string name)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(name, "A duration cannot be negative.");
        }
    }

    private static string FormatUtc(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture);

    private static string OutcomeToText(SessionOutcome outcome) => outcome switch
    {
        SessionOutcome.Completed => "completed",
        SessionOutcome.EndedEarly => "endedEarly",
        SessionOutcome.EmergencyExit => "emergencyExit",
        SessionOutcome.Interrupted => "interrupted",
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };

    private static SessionOutcome OutcomeFromText(string text) => text switch
    {
        "completed" => SessionOutcome.Completed,
        "endedEarly" => SessionOutcome.EndedEarly,
        "emergencyExit" => SessionOutcome.EmergencyExit,
        "interrupted" => SessionOutcome.Interrupted,
        _ => throw new InvalidDataException("A stored session outcome is not recognized.")
    };

    private static string UsageCategoryToText(UsageCategory category) => category switch
    {
        UsageCategory.App => "app",
        UsageCategory.Website => "website",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    private static UsageCategory UsageCategoryFromText(string text) => text switch
    {
        "app" => UsageCategory.App,
        "website" => UsageCategory.Website,
        _ => throw new InvalidDataException("A stored usage category is not recognized.")
    };

    private static string AttemptCategoryToText(BlockedAttemptCategory category) => category switch
    {
        BlockedAttemptCategory.App => "app",
        BlockedAttemptCategory.Website => "website",
        BlockedAttemptCategory.Folder => "folder",
        BlockedAttemptCategory.Content => "content",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    private static BlockedAttemptCategory AttemptCategoryFromText(string text) => text switch
    {
        "app" => BlockedAttemptCategory.App,
        "website" => BlockedAttemptCategory.Website,
        "folder" => BlockedAttemptCategory.Folder,
        "content" => BlockedAttemptCategory.Content,
        _ => throw new InvalidDataException("A stored attempt category is not recognized.")
    };
}
