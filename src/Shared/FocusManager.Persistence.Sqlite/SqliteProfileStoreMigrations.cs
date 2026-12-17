using System.Globalization;
using FocusManager.Core.Statistics;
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
/// legacy study mode flag untouched and unread (N3). Version 2 adds device-local timer state (T088). Version 3
/// adds device-local session, Default Exceptions override and startup selection state (T130); it creates
/// empty tables and never derives a session, override or selection from legacy data (N3). Version 4 adds
/// device-local protection state (T098): the emergency-exit ledger, started-with protection and resumable exit waits. Version 5 adds
/// device-local daily limit counters and launch anchors (T090); it creates empty tables. Version 6 adds
/// the local personal statistics tables (T104); they are empty on upgrade and never derived from legacy data (N3). Version 7 adds
/// the device-local charged-usage coverage table of the daily time budgets (T090); it creates the table when it is absent
/// and converts the first layout (build 628ddf6) in place when it is present.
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

    // Device-local timed session timers (T088, PROT-010); never synchronized. Columns are validated on
    // read by SqliteSessionTimerStore, so a damaged row is reported instead of failing the whole table.
    private const string CreateSessionTimersTableSql = @"
CREATE TABLE session_timers (
    timer_id TEXT PRIMARY KEY NOT NULL,
    state_version INTEGER NOT NULL,
    protection TEXT NOT NULL,
    phase TEXT NOT NULL,
    duration_ticks INTEGER NOT NULL,
    consumed_ticks INTEGER NOT NULL,
    checkpoint_boot_id TEXT NULL,
    checkpoint_has_monotonic INTEGER NOT NULL,
    checkpoint_monotonic_ticks INTEGER NOT NULL,
    checkpoint_wall_utc_ticks INTEGER NOT NULL,
    checkpoint_wall_trusted INTEGER NOT NULL,
    elapsed_unverified INTEGER NOT NULL,
    expiry_reported INTEGER NOT NULL
);";

    // Device-local state of the shared session set (T130): active sessions (PRF-005, SM-002), ordinary
    // Default Exceptions overrides keyed by the platform's stable entry key (APP-007) and the startup profile
    // selection as a single row (PRF-007). None of it is synchronized. Columns are validated on read by
    // SqliteDeviceLocalStateStore, so a damaged row is reported instead of failing the whole table. The tables
    // start empty: no row is created from legacy tables or the legacy study mode flag (N3).
    private const string CreateDeviceLocalSessionStateTablesSql = @"
CREATE TABLE active_sessions (
    session_id TEXT PRIMARY KEY NOT NULL,
    state_version INTEGER NOT NULL,
    profile_id TEXT NOT NULL,
    trigger_kind TEXT NOT NULL,
    started_at_utc_ticks INTEGER NOT NULL,
    planned_end_at_utc_ticks INTEGER NULL
);
CREATE INDEX ix_active_sessions_profile_id ON active_sessions(profile_id);
CREATE TABLE default_exception_overrides (
    entry_key TEXT PRIMARY KEY NOT NULL,
    state_version INTEGER NOT NULL,
    enabled INTEGER NOT NULL
);
CREATE TABLE startup_selection (
    selection_id INTEGER PRIMARY KEY NOT NULL CHECK (selection_id = 1),
    state_version INTEGER NOT NULL,
    auto_start_on_launch INTEGER NOT NULL,
    selection_mode TEXT NOT NULL,
    explicit_profile_ids TEXT NOT NULL,
    last_used_profile_ids TEXT NOT NULL
);";

    // Device-local protection state (T098, SM-002, PROT-005, PROT-006, OB B3/B6/B7, OC C9): the emergency-exit
    // allowance ledger keyed by device date, the protection each session started with (JSON, validated on read by
    // SqliteProtectionStateStore) and the resumable exit wait. None of it is synchronized. The tables start empty;
    // no row is derived from legacy data or from the profile tables (N3).
    private const string CreateProtectionStateTablesSql = @"
CREATE TABLE emergency_exit_uses (
    device_date TEXT PRIMARY KEY NOT NULL,
    state_version INTEGER NOT NULL,
    use_count INTEGER NOT NULL
);
CREATE TABLE started_with_protection (
    session_id TEXT PRIMARY KEY NOT NULL,
    state_version INTEGER NOT NULL,
    protection_json TEXT NOT NULL
);
CREATE TABLE resumable_exit_waits (
    session_id TEXT PRIMARY KEY NOT NULL,
    state_version INTEGER NOT NULL,
    required_ticks INTEGER NOT NULL,
    credited_ticks INTEGER NOT NULL
);";

    // Device-local daily limit counters (TRG-003, TRG-004, C9, C10) and launch coalescing anchors (C8); never
    // synchronized. Counters are keyed by limit and device date; a row is read by SqliteTriggerLimitLedgerStore,
    // which reports a damaged or newer row instead of failing the table. The tables start empty (N3).
    private const string CreateTriggerLimitTablesSql = @"
CREATE TABLE trigger_limit_counters (
    limit_id TEXT NOT NULL,
    device_date TEXT NOT NULL,
    counter TEXT NOT NULL,
    state_version INTEGER NOT NULL,
    counter_value INTEGER NOT NULL,
    PRIMARY KEY (limit_id, device_date, counter)
);
CREATE TABLE trigger_limit_anchors (
    limit_id TEXT NOT NULL,
    target_id TEXT NOT NULL,
    state_version INTEGER NOT NULL,
    boot_id TEXT NULL,
    monotonic_ticks INTEGER NOT NULL,
    PRIMARY KEY (limit_id, target_id)
);";

    // Device-local personal statistics (T104, STAT-001 to STAT-005): session records, usage totals, blocked
    // attempts and a single write counter. Nothing here is synchronized by this schema (T037 owns merging). The
    // tables start empty and are never derived from legacy data (N3). Session and attempt rows keep UTC ticks;
    // device dates are computed when statistics are read. Attempts are keyed by event identifier (G5).
    private const string CreateStatisticsTablesSql = @"
CREATE TABLE statistics_sessions (
    session_id TEXT PRIMARY KEY NOT NULL,
    profile_id TEXT NOT NULL,
    started_at_utc_ticks INTEGER NOT NULL,
    ended_at_utc_ticks INTEGER NOT NULL,
    actual_duration_seconds INTEGER NOT NULL CHECK (actual_duration_seconds >= 0),
    planned_duration_seconds INTEGER NULL CHECK (planned_duration_seconds IS NULL OR planned_duration_seconds >= 0),
    outcome TEXT NOT NULL CHECK (outcome IN ('completed', 'endedEarly', 'emergencyExit', 'interrupted'))
);
CREATE INDEX ix_statistics_sessions_started_at ON statistics_sessions(started_at_utc_ticks);
CREATE TABLE statistics_usage (
    usage_date TEXT NOT NULL,
    category TEXT NOT NULL CHECK (category IN ('app', 'website')),
    target TEXT NOT NULL CHECK (length(target) BETWEEN 1 AND 255),
    duration_seconds INTEGER NOT NULL CHECK (duration_seconds >= 0),
    PRIMARY KEY (usage_date, category, target)
);
CREATE TABLE statistics_blocked_attempts (
    event_id TEXT PRIMARY KEY NOT NULL,
    category TEXT NOT NULL CHECK (category IN ('app', 'website', 'folder', 'content')),
    target TEXT NOT NULL CHECK (length(target) BETWEEN 1 AND 255),
    attempted_at_utc_ticks INTEGER NOT NULL
);
CREATE INDEX ix_statistics_blocked_attempts_attempted_at ON statistics_blocked_attempts(attempted_at_utc_ticks);
CREATE TABLE statistics_state (
    state_id INTEGER PRIMARY KEY NOT NULL CHECK (state_id = 1),
    write_revision INTEGER NOT NULL CHECK (write_revision >= 0),
    last_write_utc_ticks INTEGER NULL
);";

    // Device-local charged usage spans of daily time budgets (TRG-003): per limit and boot, the monotonic spans that
    // are already charged, so overlapping usage counts once across ticks, restarts and late delivery. Rows are ordered
    // by position (boot recency, then start), so pruning needs no wall clock. Never
    // synchronized; read by SqliteTriggerLimitLedgerStore, which reports a damaged or newer row. Starts empty (N3).
    private const string CreateTriggerLimitCoverageTableSql = @"
CREATE TABLE trigger_limit_coverage (
    limit_id TEXT NOT NULL,
    position INTEGER NOT NULL,
    state_version INTEGER NOT NULL,
    boot_id TEXT NOT NULL,
    start_monotonic_ticks INTEGER NOT NULL,
    start_wall_utc_ticks INTEGER NOT NULL,
    end_monotonic_ticks INTEGER NOT NULL,
    end_wall_utc_ticks INTEGER NOT NULL,
    PRIMARY KEY (limit_id, position)
);";

    // T149 keeps v7 rule-owned tables intact. New target-based history never copies a group union
    // into the histories of its members. Dated geometry is compacted, not pruned by boot or wall time.
    private const string CreateTargetLimitTablesSql = """
        CREATE TABLE trigger_target_usage (
            kind TEXT NOT NULL CHECK(kind IN ('app', 'website')),
            target_id TEXT NOT NULL,
            device_date TEXT NOT NULL,
            boot_id TEXT NOT NULL,
            start_ticks INTEGER NOT NULL,
            end_ticks INTEGER NOT NULL,
            state_version INTEGER NOT NULL,
            PRIMARY KEY (kind, target_id, device_date, boot_id, start_ticks),
            CHECK (start_ticks >= 0 AND end_ticks > start_ticks)
        );
        CREATE INDEX ix_trigger_target_usage_overlap ON trigger_target_usage(kind, target_id, boot_id, start_ticks, end_ticks);
        CREATE TABLE trigger_target_launch_counts (
            target_id TEXT NOT NULL,
            device_date TEXT NOT NULL,
            state_version INTEGER NOT NULL,
            launches INTEGER NOT NULL CHECK(launches >= 0),
            denied INTEGER NOT NULL CHECK(denied >= 0),
            PRIMARY KEY (target_id, device_date)
        );
        CREATE TABLE trigger_launch_receipts (
            event_id TEXT PRIMARY KEY NOT NULL,
            target_id TEXT NOT NULL,
            device_date TEXT NOT NULL,
            state_version INTEGER NOT NULL,
            outcome TEXT NOT NULL CHECK(outcome IN ('counted', 'denied'))
        );
        CREATE INDEX ix_trigger_limit_anchors_target ON trigger_limit_anchors(target_id, limit_id);
        """;

    public static IReadOnlyList<SqliteProfileStoreMigration> All { get; } =
    [
        new(1, "Create the profiles table", (connection, transaction, cancellationToken) =>
            ExecuteAsync(connection, transaction, CreateProfilesTableSql, cancellationToken)),
        new(2, "Create the session timers table", (connection, transaction, cancellationToken) =>
            ExecuteAsync(connection, transaction, CreateSessionTimersTableSql, cancellationToken)),
        new(3, "Create the device-local session, override and startup selection tables", (connection, transaction, cancellationToken) =>
            ExecuteAsync(connection, transaction, CreateDeviceLocalSessionStateTablesSql, cancellationToken)),
        new(4, "Create the device-local protection state tables", (connection, transaction, cancellationToken) =>
            ExecuteAsync(connection, transaction, CreateProtectionStateTablesSql, cancellationToken)),
        new(5, "Create the device-local daily limit counter and launch anchor tables", (connection, transaction, cancellationToken) =>
            ExecuteAsync(connection, transaction, CreateTriggerLimitTablesSql, cancellationToken)),
        new(6, "Create the local personal statistics tables", (connection, transaction, cancellationToken) =>
            ExecuteAsync(connection, transaction, CreateStatisticsTablesSql, cancellationToken)),
        new(7, "Create the device-local limit coverage table", (connection, transaction, cancellationToken) =>
            UpgradeTriggerLimitCoverageAsync(connection, transaction, cancellationToken)),
        new(8, "Move the shared emergency allowance out of profiles", UpgradeProtectionAsync),
        new(9, "Pin statistics calendars and introduce profile rest weekdays", UpgradeStatisticsAsync),
        new(10, "Keep device-local daily usage and attempts by target", (connection, transaction, cancellationToken) =>
            ExecuteAsync(connection, transaction, CreateTargetLimitTablesSql, cancellationToken)),
        new(11, "Use device-local schedules with explicit all-day windows", SqliteProfileScheduleMigration.ApplyAsync)
    ];

    /// <summary>
    /// Brings every schema shape that existed to the version 7 layout of <c>trigger_limit_coverage</c>, chosen by what the
    /// database contains and not by its version number: the table is absent (builds up to fb46997 and b97c509, at version 5
    /// or 6) and is created; it has the first layout without a <c>position</c> column (build 628ddf6, at version 5 or 6;
    /// primary key limit, boot, start) and is converted in place keeping every row; or it already has the position
    /// layout and is left alone.
    /// </summary>
    private static async Task UpgradeTriggerLimitCoverageAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        if (!await TableExistsAsync(connection, transaction, "trigger_limit_coverage", cancellationToken))
        {
            await ExecuteAsync(connection, transaction, CreateTriggerLimitCoverageTableSql, cancellationToken);
            return;
        }

        if (await ColumnExistsAsync(connection, transaction, "trigger_limit_coverage", "position", cancellationToken))
        {
            return;
        }

        // The old layout stored no boot recency. As a best effort a boot is ranked by the latest end wall-clock reading of
        // its spans (ties by boot identifier), so the most recently used boot comes last, as the engine expects; spans of
        // one boot follow by start. Wall clock readings can be wrong, so this only decides which boots are pruned first.
        await ExecuteAsync(
            connection,
            transaction,
            @"ALTER TABLE trigger_limit_coverage RENAME TO trigger_limit_coverage_v5;" + "\n"
            + CreateTriggerLimitCoverageTableSql + "\n"
            + @"INSERT INTO trigger_limit_coverage(limit_id, position, state_version, boot_id, start_monotonic_ticks, start_wall_utc_ticks, end_monotonic_ticks, end_wall_utc_ticks)
SELECT c.limit_id,
       ROW_NUMBER() OVER (PARTITION BY c.limit_id ORDER BY b.latest_end, c.boot_id, c.start_monotonic_ticks) - 1,
       c.state_version, c.boot_id, c.start_monotonic_ticks, c.start_wall_utc_ticks, c.end_monotonic_ticks, c.end_wall_utc_ticks
FROM trigger_limit_coverage_v5 AS c
JOIN (SELECT limit_id, boot_id, MAX(end_wall_utc_ticks) AS latest_end
      FROM trigger_limit_coverage_v5 GROUP BY limit_id, boot_id) AS b
  ON b.limit_id = c.limit_id AND b.boot_id = c.boot_id;
DROP TABLE trigger_limit_coverage_v5;",
            cancellationToken);
    }

    // Q2. Migrate only known v1 profiles. Never copy a profile, password or hash into the allowance archive.
    // The existing per-device ledger is deliberately untouched (not recomputed from per-profile values).
    private static async Task UpgradeProtectionAsync(
        SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, transaction, """
            CREATE TABLE IF NOT EXISTS emergency_exit_settings (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                settings_json TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS legacy_protection_limits (
                profile_id TEXT PRIMARY KEY NOT NULL,
                enabled INTEGER, max_uses INTEGER, period TEXT, delay_minutes INTEGER, friction_seconds INTEGER
            );
            """, cancellationToken);

        if (await TableExistsAsync(connection, transaction, "profiles", cancellationToken))
        {
            await ExecuteAsync(connection, transaction, """
                WITH legacy AS MATERIALIZED (
                    SELECT profile_id,
                        CASE WHEN json_type(document_json, '$.protection.strict.emergencyExit') = 'object'
                             THEN json_extract(document_json, '$.protection.strict.emergencyExit') END AS e,
                        json_extract(document_json, '$.protection.friction.waitSeconds') AS seconds
                    FROM profiles
                    WHERE document_schema_version = 1 AND CASE WHEN json_valid(document_json) THEN
                        json_extract(document_json, '$.documentKind') = 'profile'
                        AND json_type(document_json, '$.schemaVersion') = 'integer'
                        AND json_extract(document_json, '$.schemaVersion') = 1 END
                )
                INSERT OR IGNORE INTO legacy_protection_limits
                SELECT profile_id,
                    CASE WHEN json_type(e,'$.enabled') IN ('true','false') THEN e ->> '$.enabled' END,
                    CASE WHEN json_type(e,'$.maxUsesPerPeriod') = 'integer' THEN e ->> '$.maxUsesPerPeriod' END,
                    CASE WHEN (e ->> '$.period') IN ('day','week') THEN e ->> '$.period' END,
                    CASE WHEN json_type(e,'$.delayMinutes') = 'integer' THEN e ->> '$.delayMinutes' END,
                    CASE WHEN typeof(seconds) = 'integer' THEN seconds END
                FROM legacy WHERE CASE WHEN json_valid(e) THEN json_type(e) = 'object'
                    ELSE e IS NULL AND typeof(seconds) = 'integer' AND seconds > 1800 END;

                INSERT OR IGNORE INTO emergency_exit_settings
                SELECT 1, json_object('Enabled', json(CASE enabled WHEN 1 THEN 'true' ELSE 'false' END),
                    'MaxUsesPerPeriod', min(max_uses, 10), 'Period', CASE period WHEN 'week' THEN 1 ELSE 0 END,
                    'DelayMinutes', min(delay_minutes, 60))
                FROM legacy_protection_limits JOIN profiles USING(profile_id)
                WHERE deleted = 0 AND CASE WHEN json_valid(document_json)
                    THEN json_extract(document_json, '$.protection.level') = 'strict' ELSE 0 END
                    AND enabled IN (0,1) AND period IN ('day','week')
                    AND typeof(max_uses) = 'integer' AND max_uses BETWEEN 1 AND 100
                    AND typeof(delay_minutes) = 'integer' AND delay_minutes BETWEEN 1 AND 1440
                ORDER BY enabled DESC, delay_minutes, profile_id LIMIT 1;

                UPDATE profiles SET document_json = json_set(document_json, '$.protection.password.recoveryWaitMinutes', 5)
                WHERE document_schema_version = 1 AND CASE WHEN json_valid(document_json) THEN
                    json_extract(document_json, '$.documentKind') = 'profile' AND json_type(document_json, '$.schemaVersion') = 'integer'
                    AND json_extract(document_json, '$.schemaVersion') = 1
                    AND json_type(document_json, '$.protection.password') = 'object' END;
                UPDATE profiles SET document_json = json_set(document_json, '$.protection.friction.waitSeconds', 1800)
                WHERE document_schema_version = 1 AND profile_id IN
                    (SELECT profile_id FROM legacy_protection_limits WHERE friction_seconds > 1800);
                UPDATE profiles SET document_schema_version = 2,
                    document_json = json_set(json_remove(document_json, '$.protection.strict.emergencyExit'), '$.schemaVersion', 2)
                WHERE document_schema_version = 1 AND CASE WHEN json_valid(document_json) THEN
                    json_extract(document_json, '$.documentKind') = 'profile' AND json_type(document_json, '$.schemaVersion') = 'integer'
                    AND json_extract(document_json, '$.schemaVersion') = 1 END;
                """, cancellationToken);
        }

        await ExecuteAsync(connection, transaction, """
            INSERT OR IGNORE INTO emergency_exit_settings VALUES (1,
                '{"Enabled":true,"MaxUsesPerPeriod":1,"Period":0,"DelayMinutes":5}');
            """, cancellationToken);
    }

    // Q3. The old schema retained no zone. Use this device's zone once, resolving its offset separately
    // for every historical instant rather than using today's offset for both sides of a DST boundary.
    private static async Task UpgradeStatisticsAsync(
        SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, transaction, """
            UPDATE profiles SET document_schema_version = 3,
                document_json = json_set(document_json, '$.schemaVersion', 3, '$.restWeekdays', json('[]'))
            WHERE document_schema_version = 2 AND CASE WHEN json_valid(document_json) THEN
                json_extract(document_json, '$.documentKind') = 'profile'
                AND json_type(document_json, '$.schemaVersion') = 'integer'
                AND json_extract(document_json, '$.schemaVersion') = 2 END;
            CREATE TABLE IF NOT EXISTS statistics_rest_calendar (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                open_date TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS statistics_rest_history (
                profile_id TEXT NOT NULL,
                effective_date TEXT NOT NULL,
                rest_mask INTEGER NULL CHECK (rest_mask BETWEEN 0 AND 127),
                recorded_at_utc_ticks INTEGER NOT NULL,
                zone_id TEXT NOT NULL,
                offset_minutes INTEGER NOT NULL CHECK (offset_minutes BETWEEN -840 AND 840),
                PRIMARY KEY (profile_id, effective_date)
            );
            """, cancellationToken);

        var zone = TimeZoneInfo.Local;
        connection.CreateFunction<long, int>("fm_offset_at", ticks =>
            RecordingZone.At(zone, new DateTimeOffset(ticks, TimeSpan.Zero)).OffsetMinutes);
        // Keep malformed legacy dates/ticks unchanged, without blocking unrelated profile upgrades.
        connection.CreateFunction<string, int>("fm_offset_on", date =>
            DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? RecordingZone.OnDate(zone, day).OffsetMinutes
                : (int)zone.BaseUtcOffset.TotalMinutes);
        try
        {
            foreach (var (table, instant) in new[]
                     {
                         ("statistics_sessions", "started_at_utc_ticks"),
                         ("statistics_blocked_attempts", "attempted_at_utc_ticks")
                     })
            {
                if (await HasRecordedZoneAsync(connection, transaction, table, cancellationToken))
                {
                    continue;
                }

                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"""
                    ALTER TABLE {table} ADD COLUMN zone_id TEXT NOT NULL DEFAULT 'UTC';
                    ALTER TABLE {table} ADD COLUMN offset_minutes INTEGER NOT NULL DEFAULT 0 CHECK(offset_minutes BETWEEN -840 AND 840);
                    UPDATE {table} SET zone_id = $zone,
                        offset_minutes = CASE WHEN typeof({instant}) = 'integer' AND {instant} BETWEEN 0 AND $maxTicks
                            THEN fm_offset_at({instant}) ELSE $baseOffset END;
                    """;
                command.Parameters.AddWithValue("$zone", zone.Id);
                command.Parameters.AddWithValue("$maxTicks", DateTimeOffset.MaxValue.UtcTicks);
                command.Parameters.AddWithValue("$baseOffset", (int)zone.BaseUtcOffset.TotalMinutes);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            // The previous primary key merged the same target/date even if two recording zones differed.
            if (!await HasRecordedZoneAsync(connection, transaction, "statistics_usage", cancellationToken))
            {
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    ALTER TABLE statistics_usage RENAME TO statistics_usage_v8;
                    CREATE TABLE statistics_usage (
                        usage_date TEXT NOT NULL,
                        category TEXT NOT NULL CHECK (category IN ('app', 'website')),
                        target TEXT NOT NULL CHECK (length(target) BETWEEN 1 AND 255),
                        duration_seconds INTEGER NOT NULL CHECK (duration_seconds >= 0),
                        zone_id TEXT NOT NULL,
                        offset_minutes INTEGER NOT NULL CHECK (offset_minutes BETWEEN -840 AND 840),
                        PRIMARY KEY (usage_date, category, target, zone_id, offset_minutes)
                    );
                    INSERT INTO statistics_usage
                    SELECT usage_date, category, target, duration_seconds, $zone, fm_offset_on(usage_date)
                    FROM statistics_usage_v8;
                    DROP TABLE statistics_usage_v8;
                    """;
                command.Parameters.AddWithValue("$zone", zone.Id);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        finally
        {
            connection.CreateFunction<long, int>("fm_offset_at", null);
            connection.CreateFunction<string, int>("fm_offset_on", null);
        }
    }

    // A previous whole layout may already exist in a restored fixture. Never certify a half-upgraded table.
    private static async Task<bool> HasRecordedZoneAsync(
        SqliteConnection connection, SqliteTransaction transaction, string table, CancellationToken token)
    {
        var id = await ColumnExistsAsync(connection, transaction, table, "zone_id", token);
        var offset = await ColumnExistsAsync(connection, transaction, table, "offset_minutes", token);
        if (id != offset)
        {
            throw new InvalidDataException("Incomplete statistics zone columns.");
        }

        if (id && table == "statistics_usage")
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                SELECT group_concat(name, ',') FROM
                    (SELECT name FROM pragma_table_info('statistics_usage') WHERE pk > 0 ORDER BY pk);
                """;
            if (await command.ExecuteScalarAsync(token) is not "usage_date,category,target,zone_id,offset_minutes")
            {
                throw new InvalidDataException("Incompatible statistics usage key.");
            }
        }

        return id;
    }

    private static async Task<bool> TableExistsAsync(
        SqliteConnection connection, SqliteTransaction transaction, string table, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";
        command.Parameters.AddWithValue("$name", table);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    private static async Task<bool> ColumnExistsAsync(
        SqliteConnection connection, SqliteTransaction transaction, string table, string column, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info($table) WHERE name = $column;";
        command.Parameters.AddWithValue("$table", table);
        command.Parameters.AddWithValue("$column", column);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    private static async Task ExecuteAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
