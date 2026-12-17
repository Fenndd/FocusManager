using System.Globalization;
using System.Text.Json;
using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Protection.Levels;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Protection;

/// <summary>
/// Device-local protection state in the profile database (T098, SM-002, OB B3/B6/B7, OC C9): the emergency-exit
/// allowance ledger, the protection each session started with and the resumable exit wait. The tables are created by
/// schema version 4 of <see cref="SqliteProfileStoreMigrations"/>. Nothing here is synchronized or exported.
/// </summary>
/// <remarks>
/// Every operation checks the schema version inside its own transaction, as <see cref="Triggers.Timers.SqliteSessionTimerStore"/>
/// does: an older database is upgraded through the shared migration list; a newer or negative one is refused with
/// <see cref="ProfileStoreVersionException"/> without changes. A row whose <c>state_version</c> is newer than this build,
/// or whose values cannot be read or fail validation, is reported through <see cref="ProtectionRecordStatus"/> and left as
/// it is; the store never resets it. Emergency-exit consumption runs as one <c>BEGIN IMMEDIATE</c> transaction, so two
/// store handles on the same file cannot charge the same use twice.
/// </remarks>
public sealed class SqliteProtectionStateStore : IAsyncDisposable, IDisposable
{
    /// <summary>The row format this build reads and writes.</summary>
    public const int StateVersion = 1;
    private const int StartedWithVersion = 2;

    private const string DeviceDateFormat = "yyyy-MM-dd";
    private const int BusyTimeoutSeconds = 30;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SqliteProfileStoreOptions _options;
    private readonly string _databasePath;
    private readonly string _connectionString;

    // Guarded by _gate.
    private bool _disposed;

    public SqliteProtectionStateStore(SqliteProfileStoreOptions options)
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

    /// <summary>
    /// Loads the allowance ledger. A database without ledger rows is <see cref="ProtectionRecordStatus.Valid"/> with no uses
    /// recorded. Any corrupt row makes the whole ledger <see cref="ProtectionRecordStatus.Corrupt"/>; the value is then null.
    /// </summary>
    public async Task<ProtectionRecord<EmergencyExitLedgerSnapshot>> LoadEmergencyExitLedgerAsync(CancellationToken cancellationToken = default)
    {
        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            var (status, uses) = await ReadLedgerAsync(connection, transaction, cancellationToken);
            return status == ProtectionRecordStatus.Valid
                ? new ProtectionRecord<EmergencyExitLedgerSnapshot>(status, new EmergencyExitLedgerSnapshot(uses!))
                : new ProtectionRecord<EmergencyExitLedgerSnapshot>(status, null);
        });
    }

    /// <summary>Settings are shared by every profile in this OS user's local database.</summary>
    public Task<ProtectionRecord<EmergencyExitConfig>> LoadEmergencyExitSettingsAsync(CancellationToken cancellationToken = default) =>
        RunAsync(write: false, cancellationToken, (connection, transaction) =>
            ReadSettingsAsync(connection, transaction, cancellationToken));

    public async Task SaveEmergencyExitSettingsAsync(EmergencyExitConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (EmergencyExitConfigValidator.Validate(config).Count != 0)
        {
            throw new ArgumentException("Invalid emergency exit setting.", nameof(config));
        }

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction,
                "INSERT OR REPLACE INTO emergency_exit_settings(id, settings_json) VALUES (1, $settings);");
            command.Parameters.AddWithValue("$settings", JsonSerializer.Serialize(config));
            return await command.ExecuteNonQueryAsync(cancellationToken);
        });
    }

    private static async Task<ProtectionRecord<EmergencyExitConfig>> ReadSettingsAsync(
        SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction, "SELECT settings_json FROM emergency_exit_settings WHERE id = 1;");
        if (await command.ExecuteScalarAsync(cancellationToken) is string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                if (TryReadEmergencyExit(document.RootElement, out var settings) && EmergencyExitConfigValidator.Validate(settings).Count == 0)
                {
                    return new(ProtectionRecordStatus.Valid, settings);
                }
            }
            catch (JsonException)
            {
                // A missing or unreadable setting is state loss, not permission to spend a fresh quota.
            }
        }

        return new(ProtectionRecordStatus.Corrupt, null);
    }

    /// <summary>
    /// Called only on final confirmation; config is the setting presented during the wait, not an override.
    /// Charges one emergency exit to <paramref name="deviceDate"/> if the allowance for its period has a use left (B6, C9).
    /// The check and the charge share one <c>BEGIN IMMEDIATE</c> transaction across all handles on the file. A ledger that is
    /// corrupt or newer than this build is never charged or reset here.
    /// </summary>
    public async Task<EmergencyExitConsumeResult> TryConsumeEmergencyExitAsync(
        DateOnly deviceDate,
        EmergencyExitConfig config,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (EmergencyExitConfigValidator.Validate(config) is { Count: > 0 } issues)
        {
            throw new ArgumentException($"Invalid emergency exit configuration: {string.Join(", ", issues)}.", nameof(config));
        }

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            var (status, uses) = await ReadLedgerAsync(connection, transaction, cancellationToken);
            if (status == ProtectionRecordStatus.Corrupt)
            {
                return new EmergencyExitConsumeResult(EmergencyExitConsumeOutcome.LedgerCorrupt, null);
            }

            if (status == ProtectionRecordStatus.UnsupportedVersion)
            {
                return new EmergencyExitConsumeResult(EmergencyExitConsumeOutcome.LedgerUnsupportedVersion, null);
            }

            var current = await ReadSettingsAsync(connection, transaction, cancellationToken);
            if (current.Value is null)
            {
                return new EmergencyExitConsumeResult(EmergencyExitConsumeOutcome.SettingsCorrupt, null);
            }

            if (current.Value != config || !current.Value.Enabled)
            {
                return new EmergencyExitConsumeResult(EmergencyExitConsumeOutcome.SettingsChangedOrDisabled, null);
            }

            var ledger = EmergencyExitAllowanceLedger.Restore(new EmergencyExitLedgerSnapshot(uses!), current.Value);
            if (!ledger.TryConsume(deviceDate, out var statusAfter))
            {
                return new EmergencyExitConsumeResult(EmergencyExitConsumeOutcome.AllowanceExhausted, statusAfter);
            }

            var newCount = ledger.Snapshot().UsesByDate[deviceDate];
            await using var command = CreateCommand(connection, transaction, @"
INSERT INTO emergency_exit_uses(device_date, state_version, use_count)
VALUES ($device_date, $state_version, $use_count)
ON CONFLICT(device_date) DO UPDATE SET
    state_version = excluded.state_version,
    use_count = excluded.use_count;");
            command.Parameters.AddWithValue("$device_date", FormatDate(deviceDate));
            command.Parameters.AddWithValue("$state_version", StateVersion);
            command.Parameters.AddWithValue("$use_count", newCount);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return new EmergencyExitConsumeResult(EmergencyExitConsumeOutcome.Consumed, statusAfter);
        });
    }

    /// <summary>Stores the protection a session started with. Only a valid configuration is accepted (PROT-006).</summary>
    public async Task SaveStartedWithProtectionAsync(string sessionId, ProtectionConfig config, CancellationToken cancellationToken = default)
    {
        ValidateSessionId(sessionId);
        ArgumentNullException.ThrowIfNull(config);
        if (!IsValidProtection(config))
        {
            throw new ArgumentException("The protection configuration is not valid.", nameof(config));
        }

        var json = JsonSerializer.Serialize(config);
        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, @"
INSERT INTO started_with_protection(session_id, state_version, protection_json)
VALUES ($session_id, $state_version, $protection_json)
ON CONFLICT(session_id) DO UPDATE SET
    state_version = excluded.state_version,
    protection_json = excluded.protection_json;");
            command.Parameters.AddWithValue("$session_id", sessionId);
            command.Parameters.AddWithValue("$state_version", StartedWithVersion);
            command.Parameters.AddWithValue("$protection_json", json);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        });
    }

    public async Task<ProtectionRecord<ProtectionConfig>> LoadStartedWithProtectionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ValidateSessionId(sessionId);

        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction,
                "SELECT state_version, protection_json FROM started_with_protection WHERE session_id = $session_id;");
            command.Parameters.AddWithValue("$session_id", sessionId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ProtectionRecord<ProtectionConfig>(ProtectionRecordStatus.Missing, null);
            }

            if (!TryLong(reader, 0, out var version))
            {
                return new ProtectionRecord<ProtectionConfig>(ProtectionRecordStatus.Corrupt, null);
            }

            if (version > StartedWithVersion)
            {
                return new ProtectionRecord<ProtectionConfig>(ProtectionRecordStatus.UnsupportedVersion, null);
            }

            if (version is 1 or StartedWithVersion && TryText(reader, 1, out var json) && TryParseProtection(json, legacy: version == 1) is { } config)
            {
                return new ProtectionRecord<ProtectionConfig>(ProtectionRecordStatus.Valid, config);
            }

            return new ProtectionRecord<ProtectionConfig>(ProtectionRecordStatus.Corrupt, null);
        });
    }

    /// <summary>Deletes the started-with record of a session that has ended. Returns false when none exists.</summary>
    public async Task<bool> DeleteStartedWithProtectionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ValidateSessionId(sessionId);

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, "DELETE FROM started_with_protection WHERE session_id = $session_id;");
            command.Parameters.AddWithValue("$session_id", sessionId);
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        });
    }

    /// <summary>Saves the resumable wait of a session (B3). Credited time must lie within 0 to <paramref name="required"/>.</summary>
    public async Task SaveExitWaitAsync(
        string sessionId,
        TimeSpan required,
        VisibleWaitSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ValidateSessionId(sessionId);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (required <= TimeSpan.Zero || snapshot.Credited < TimeSpan.Zero || snapshot.Credited > required)
        {
            throw new ArgumentException("The exit wait is not valid.", nameof(snapshot));
        }

        await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, @"
INSERT INTO resumable_exit_waits(session_id, state_version, required_ticks, credited_ticks)
VALUES ($session_id, $state_version, $required, $credited)
ON CONFLICT(session_id) DO UPDATE SET
    state_version = excluded.state_version,
    required_ticks = excluded.required_ticks,
    credited_ticks = excluded.credited_ticks;");
            command.Parameters.AddWithValue("$session_id", sessionId);
            command.Parameters.AddWithValue("$state_version", StateVersion);
            command.Parameters.AddWithValue("$required", required.Ticks);
            command.Parameters.AddWithValue("$credited", snapshot.Credited.Ticks);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        });
    }

    public async Task<ProtectionRecord<ResumableExitWait>> LoadExitWaitAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ValidateSessionId(sessionId);

        return await RunAsync(write: false, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction,
                "SELECT state_version, required_ticks, credited_ticks FROM resumable_exit_waits WHERE session_id = $session_id;");
            command.Parameters.AddWithValue("$session_id", sessionId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ProtectionRecord<ResumableExitWait>(ProtectionRecordStatus.Missing, null);
            }

            if (!TryLong(reader, 0, out var version))
            {
                return new ProtectionRecord<ResumableExitWait>(ProtectionRecordStatus.Corrupt, null);
            }

            if (version > StateVersion)
            {
                return new ProtectionRecord<ResumableExitWait>(ProtectionRecordStatus.UnsupportedVersion, null);
            }

            if (version == StateVersion
                && TryLong(reader, 1, out var required)
                && TryLong(reader, 2, out var credited)
                && required > 0
                && credited >= 0
                && credited <= required)
            {
                var wait = new ResumableExitWait(sessionId, TimeSpan.FromTicks(required), new VisibleWaitSnapshot(TimeSpan.FromTicks(credited)));
                return new ProtectionRecord<ResumableExitWait>(ProtectionRecordStatus.Valid, wait);
            }

            return new ProtectionRecord<ResumableExitWait>(ProtectionRecordStatus.Corrupt, null);
        });
    }

    /// <summary>Deletes the resumable wait of a session, for example after its grant or cancellation. Returns false when none exists.</summary>
    public async Task<bool> DeleteExitWaitAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ValidateSessionId(sessionId);

        return await RunAsync(write: true, cancellationToken, async (connection, transaction) =>
        {
            await using var command = CreateCommand(connection, transaction, "DELETE FROM resumable_exit_waits WHERE session_id = $session_id;");
            command.Parameters.AddWithValue("$session_id", sessionId);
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

    // Reads every ledger row. Corrupt wins over Valid, and UnsupportedVersion wins over Corrupt, so one bad row
    // never lets the rest of the ledger be used as if it were complete.
    private static async Task<(ProtectionRecordStatus Status, Dictionary<DateOnly, int>? Uses)> ReadLedgerAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction, "SELECT device_date, state_version, use_count FROM emergency_exit_uses;");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var status = ProtectionRecordStatus.Valid;
        var uses = new Dictionary<DateOnly, int>();
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!TryLong(reader, 1, out var version))
            {
                status = Worse(status, ProtectionRecordStatus.Corrupt);
                continue;
            }

            if (version > StateVersion)
            {
                status = Worse(status, ProtectionRecordStatus.UnsupportedVersion);
                continue;
            }

            if (version == StateVersion
                && TryText(reader, 0, out var dateText)
                && TryParseDate(dateText, out var date)
                && TryLong(reader, 2, out var count)
                && count >= 0
                && count <= EmergencyExitAllowanceLedger.MaxRestoredUsesPerDate
                && uses.TryAdd(date, (int)count))
            {
                continue;
            }

            status = Worse(status, ProtectionRecordStatus.Corrupt);
        }

        return status == ProtectionRecordStatus.Valid
            ? (status, uses)
            : (status, null);
    }

    private static ProtectionRecordStatus Worse(ProtectionRecordStatus current, ProtectionRecordStatus next)
    {
        if (current == ProtectionRecordStatus.UnsupportedVersion || next == ProtectionRecordStatus.UnsupportedVersion)
        {
            return ProtectionRecordStatus.UnsupportedVersion;
        }

        return next == ProtectionRecordStatus.Corrupt ? ProtectionRecordStatus.Corrupt : current;
    }

    // Structural checks only. The password hash is not re-derived here; PasswordCodeHasher.Verify reports malformed values.
    private static bool IsValidProtection(ProtectionConfig config)
    {
        return Enum.IsDefined(config.Level)
            && ProtectionConfigValidator.Validate(config).Count == 0
            && (config.Password is null || IsStructurallyValidPassword(config.Password));
    }

    private static bool IsStructurallyValidPassword(PasswordProtectionConfig password)
    {
        return password.HashAlgorithm == PasswordCodeHasher.Algorithm
            && !string.IsNullOrEmpty(password.CodeHash)
            && !string.IsNullOrEmpty(password.Salt);
    }

    private static readonly string[] ProtectionMembers = ["Level", "Friction", "Password", "Strict", "WindowsAccountSwitchRestriction"];
    private static readonly string[] FrictionMembers = ["WaitSeconds", "RequiredPhrase"];
    private static readonly string[] PasswordMembers = ["CodeHash", "HashAlgorithm", "Salt", "RecoveryWaitMinutes"];
    private static readonly string[] StrictMembers = ["UninstallProtectionConsent", "BlockSystemSettings"];
    private static readonly string[] EmergencyExitMembers = ["Enabled", "MaxUsesPerPeriod", "Period", "DelayMinutes"];

    private delegate bool TryReadJson<T>(JsonElement element, out T value);

    // Reads a stored started-with protection. The format is exact: every member that the serializer writes must be present
    // with the right JSON type, no other or duplicate member may appear, and only the optional sub-objects may be null.
    // Any deviation is Corrupt. Nothing is defaulted: a default such as Level Normal would weaken restored protection (OB B7).
    private static ProtectionConfig? TryParseProtection(string json, bool legacy)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return TryReadProtection(document.RootElement, legacy, out var config) && IsValidProtection(config) ? config : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryReadProtection(JsonElement element, bool legacy, out ProtectionConfig config)
    {
        bool ReadPassword(JsonElement value, out PasswordProtectionConfig result) => TryReadPassword(value, legacy, out result);
        bool ReadStrict(JsonElement value, out StrictProtectionConfig result) => TryReadStrict(value, legacy, out result);
        config = null!;
        if (!TryReadObject(element, ProtectionMembers, out var members)
            || !TryReadInt32(members["Level"], out var level)
            || !TryReadNullable<FrictionConfig>(members["Friction"], TryReadFriction, out var friction)
            || !TryReadNullable<PasswordProtectionConfig>(members["Password"], ReadPassword, out var password)
            || !TryReadNullable<StrictProtectionConfig>(members["Strict"], ReadStrict, out var strict)
            || !TryReadBoolean(members["WindowsAccountSwitchRestriction"], out var windowsRestriction))
        {
            return false;
        }

        config = new ProtectionConfig((ProtectionLevel)level, friction, password, strict, windowsRestriction);
        return true;
    }

    private static bool TryReadFriction(JsonElement element, out FrictionConfig friction)
    {
        friction = null!;
        if (!TryReadObject(element, FrictionMembers, out var members) || !TryReadInt32(members["WaitSeconds"], out var waitSeconds))
        {
            return false;
        }

        string? requiredPhrase = null;
        if (members["RequiredPhrase"].ValueKind != JsonValueKind.Null)
        {
            if (!TryReadString(members["RequiredPhrase"], out var phrase))
            {
                return false;
            }

            requiredPhrase = phrase;
        }

        friction = new FrictionConfig(waitSeconds, requiredPhrase);
        return true;
    }

    private static bool TryReadPassword(JsonElement element, bool legacy, out PasswordProtectionConfig password)
    {
        password = null!;
        var minutes = ProtectionLimits.RecoveryWaitDefaultMinutes;
        if (!TryReadObject(element, legacy ? ["CodeHash", "HashAlgorithm", "Salt"] : PasswordMembers, out var members)
            || (!legacy && !TryReadInt32(members["RecoveryWaitMinutes"], out minutes))
            || !TryReadString(members["CodeHash"], out var codeHash)
            || !TryReadString(members["HashAlgorithm"], out var algorithm)
            || !TryReadString(members["Salt"], out var salt))
        {
            return false;
        }

        password = new PasswordProtectionConfig(codeHash, algorithm, salt, minutes);
        return true;
    }

    private static bool TryReadStrict(JsonElement element, bool legacy, out StrictProtectionConfig strict)
    {
        strict = null!;
        if (!TryReadObject(element, legacy ? ["EmergencyExit", .. StrictMembers] : StrictMembers, out var members)
            || (legacy && (!TryReadEmergencyExit(members["EmergencyExit"], out var old)
                           || EmergencyExitConfigValidator.Validate(old).Count != 0))
            || !TryReadBoolean(members["UninstallProtectionConsent"], out var uninstallConsent)
            || !TryReadBoolean(members["BlockSystemSettings"], out var blockSystemSettings))
        {
            return false;
        }

        strict = new StrictProtectionConfig(uninstallConsent, blockSystemSettings);
        return true;
    }

    private static bool TryReadEmergencyExit(JsonElement element, out EmergencyExitConfig config)
    {
        config = null!;
        if (!TryReadObject(element, EmergencyExitMembers, out var members)
            || !TryReadBoolean(members["Enabled"], out var enabled)
            || !TryReadInt32(members["MaxUsesPerPeriod"], out var maxUses)
            || !TryReadInt32(members["Period"], out var period)
            || !TryReadInt32(members["DelayMinutes"], out var delayMinutes))
        {
            return false;
        }

        config = new EmergencyExitConfig(enabled, maxUses, (EmergencyExitPeriod)period, delayMinutes);
        return true;
    }

    // Each object must have exactly the allowed member names, each once. Unknown or duplicate names are rejected.
    private static bool TryReadObject(JsonElement element, string[] allowed, out Dictionary<string, JsonElement> members)
    {
        members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (Array.IndexOf(allowed, property.Name) < 0 || !members.TryAdd(property.Name, property.Value))
            {
                return false;
            }
        }

        return members.Count == allowed.Length;
    }

    private static bool TryReadNullable<T>(JsonElement element, TryReadJson<T> read, out T? value) where T : class
    {
        value = null;
        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (!read(element, out var parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }

    private static bool TryReadInt32(JsonElement element, out int value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value);
    }

    private static bool TryReadBoolean(JsonElement element, out bool value)
    {
        value = false;
        if (element.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = element.GetBoolean();
            return true;
        }

        return false;
    }

    private static bool TryReadString(JsonElement element, out string value)
    {
        value = string.Empty;
        if (element.ValueKind == JsonValueKind.String && element.GetString() is { } text)
        {
            value = text;
            return true;
        }

        return false;
    }

    private static bool TryParseDate(string text, out DateOnly date)
    {
        return DateOnly.TryParseExact(text, DeviceDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            && FormatDate(date) == text;
    }

    private static string FormatDate(DateOnly date) => date.ToString(DeviceDateFormat, CultureInfo.InvariantCulture);

    private static void ValidateSessionId(string sessionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
    }

    private static SqliteCommand CreateCommand(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }

    private static bool TryText(SqliteDataReader reader, int ordinal, out string value)
    {
        value = reader.GetFieldType(ordinal) == typeof(string) ? reader.GetString(ordinal) : null!;
        return value is not null;
    }

    private static bool TryLong(SqliteDataReader reader, int ordinal, out long value)
    {
        value = reader.GetFieldType(ordinal) == typeof(long) ? reader.GetInt64(ordinal) : -1;
        return reader.GetFieldType(ordinal) == typeof(long);
    }
}
