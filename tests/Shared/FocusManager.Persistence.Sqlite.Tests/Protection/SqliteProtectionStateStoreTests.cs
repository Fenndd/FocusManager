using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Protection.Levels;
using FocusManager.Persistence.Sqlite.Protection;
using Xunit;
using static FocusManager.Persistence.Sqlite.Tests.Protection.ProtectionStateTestData;

namespace FocusManager.Persistence.Sqlite.Tests.Protection;

/// <summary>
/// Device-local protection state (T098) on disposable temp databases: round trips across restarts, missing, corrupt and
/// newer-version outcomes, interrupted writes, the allowance ledger and two-handle consumption.
/// </summary>
public sealed class SqliteProtectionStateStoreTests
{
    private static readonly string[] Tables = ["emergency_exit_uses", "started_with_protection", "resumable_exit_waits"];

    [Fact]
    public async Task LedgerEntries_RoundTripAcrossReopen()
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveEmergencyExitSettingsAsync(DayConfig(10));
            Assert.Equal(EmergencyExitConsumeOutcome.Consumed, (await store.TryConsumeEmergencyExitAsync(Monday, DayConfig(10))).Outcome);
            Assert.Equal(EmergencyExitConsumeOutcome.Consumed, (await store.TryConsumeEmergencyExitAsync(Monday, DayConfig(10))).Outcome);
            Assert.Equal(EmergencyExitConsumeOutcome.Consumed, (await store.TryConsumeEmergencyExitAsync(Monday.AddDays(1), DayConfig(10))).Outcome);
        }

        await using (var store = Open(database))
        {
            var record = await store.LoadEmergencyExitLedgerAsync();
            Assert.Equal(ProtectionRecordStatus.Valid, record.Status);
            Assert.Equal(
                new[] { (Monday, 2), (Monday.AddDays(1), 1) },
                record.Value!.UsesByDate.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value)));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task StartedWithProtection_RoundTripsEveryLevelAcrossReopen(int kind)
    {
        using var database = new TempDatabase();
        var config = Config(kind);
        await using (var store = Open(database))
        {
            await store.SaveStartedWithProtectionAsync("session-1", config);
        }

        await using (var store = Open(database))
        {
            var record = await store.LoadStartedWithProtectionAsync("session-1");
            Assert.Equal(new ProtectionRecord<ProtectionConfig>(ProtectionRecordStatus.Valid, config), record);
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(60, 45)]
    [InlineData(300, 300)]
    public async Task ResumableWait_RoundTripsAcrossReopen(int requiredSeconds, int creditedSeconds)
    {
        using var database = new TempDatabase();
        var required = TimeSpan.FromSeconds(Math.Max(requiredSeconds, 1));
        var credited = TimeSpan.FromSeconds(creditedSeconds);
        await using (var store = Open(database))
        {
            await store.SaveExitWaitAsync("session-1", required, new VisibleWaitSnapshot(credited));
        }

        await using (var store = Open(database))
        {
            var record = await store.LoadExitWaitAsync("session-1");
            Assert.Equal(ProtectionRecordStatus.Valid, record.Status);
            Assert.Equal(new ResumableExitWait("session-1", required, new VisibleWaitSnapshot(credited)), record.Value);
        }
    }

    [Fact]
    public async Task ResumableWait_SaveReplacesTheSameSession_AndDeleteRemovesIt()
    {
        using var database = new TempDatabase();
        await using var store = Open(database);
        await store.SaveExitWaitAsync("session-1", TimeSpan.FromMinutes(5), new VisibleWaitSnapshot(TimeSpan.FromMinutes(1)));
        await store.SaveExitWaitAsync("session-1", TimeSpan.FromMinutes(5), new VisibleWaitSnapshot(TimeSpan.FromMinutes(3)));

        Assert.Equal(
            new VisibleWaitSnapshot(TimeSpan.FromMinutes(3)),
            (await store.LoadExitWaitAsync("session-1")).Value!.Snapshot);
        Assert.True(await store.DeleteExitWaitAsync("session-1"));
        Assert.False(await store.DeleteExitWaitAsync("session-1"));
        Assert.Equal(ProtectionRecordStatus.Missing, (await store.LoadExitWaitAsync("session-1")).Status);
    }

    [Fact]
    public async Task RepeatedOpen_KeepsDataAndVersion_WithoutMigratingAgain()
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveStartedWithProtectionAsync("session-1", Config(3));
        }

        var hashAfterFirstOpen = database.ComputeFileHash();
        for (var round = 0; round < 3; round++)
        {
            await using var store = Open(database);
            Assert.Equal(ProtectionRecordStatus.Valid, (await store.LoadStartedWithProtectionAsync("session-1")).Status);
            Assert.Equal(ProtectionRecordStatus.Valid, (await store.LoadEmergencyExitLedgerAsync()).Status);
        }

        Assert.Equal(SqliteProfileStoreMigrations.All.Count, database.UserVersion());
        Assert.Equal(hashAfterFirstOpen, database.ComputeFileHash());
    }

    [Fact]
    public async Task MissingRecords_ReportMissing_AndAnEmptyLedgerIsValidWithNoUses()
    {
        using var database = new TempDatabase();
        await using var store = Open(database);

        Assert.Equal(ProtectionRecordStatus.Missing, (await store.LoadStartedWithProtectionAsync("unknown")).Status);
        Assert.Equal(ProtectionRecordStatus.Missing, (await store.LoadExitWaitAsync("unknown")).Status);
        Assert.False(await store.DeleteStartedWithProtectionAsync("unknown"));

        var ledger = await store.LoadEmergencyExitLedgerAsync();
        Assert.Equal(ProtectionRecordStatus.Valid, ledger.Status);
        Assert.Empty(ledger.Value!.UsesByDate);
    }

    [Fact]
    public async Task StartedWithProtection_DeleteRemovesOnlyTheRequestedSession()
    {
        using var database = new TempDatabase();
        await using var store = Open(database);
        await store.SaveStartedWithProtectionAsync("session-1", Config(1));
        await store.SaveStartedWithProtectionAsync("session-2", Config(2));

        Assert.True(await store.DeleteStartedWithProtectionAsync("session-1"));
        Assert.Equal(ProtectionRecordStatus.Missing, (await store.LoadStartedWithProtectionAsync("session-1")).Status);
        Assert.Equal(ProtectionRecordStatus.Valid, (await store.LoadStartedWithProtectionAsync("session-2")).Status);
    }

    [Theory]
    [InlineData("protection_json = 'not json'")]
    [InlineData("protection_json = '{\"Level\":9}'")]
    [InlineData("protection_json = '{\"Level\":2}'")]
    [InlineData("state_version = 'one'")]
    public async Task CorruptStartedWithRecord_ReportsCorrupt_AndLeavesTheRowAsItIs(string damage)
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveStartedWithProtectionAsync("session-1", Config(1));
        }

        database.Execute($"UPDATE started_with_protection SET {damage} WHERE session_id = 'session-1';");
        var before = Dump(database, "started_with_protection");

        await using var reopened = Open(database);
        var record = await reopened.LoadStartedWithProtectionAsync("session-1");

        Assert.Equal(ProtectionRecordStatus.Corrupt, record.Status);
        Assert.Null(record.Value);
        Assert.Equal(before, Dump(database, "started_with_protection"));
    }

    // Complete, well-typed documents that fail one rule each. Each must load as Corrupt without an exception.
    private const string NoFriction = "\"Friction\":null";
    private const string NoPassword = "\"Password\":null";
    private const string NoStrict = "\"Strict\":null";
    private const string Tail = "\"WindowsAccountSwitchRestriction\":false";
    private const string EmergencyExitOk = "\"EmergencyExit\":{\"Enabled\":true,\"MaxUsesPerPeriod\":2,\"Period\":1,\"DelayMinutes\":10}";
    private const string StrictFlags = "\"UninstallProtectionConsent\":false,\"BlockSystemSettings\":false";

    public static IEnumerable<object[]> CorruptProtectionJson() =>
    [
        ["{}"],
        ["[]"],
        ["null"],
        ["3"],
        ["\"strict\""],
        ["not json"],
        // Missing members: the defaults the serializer would fill in must not be accepted.
        [$"{{{NoFriction},{NoPassword},{NoStrict},{Tail}}}"],
        ["{\"Level\":0,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":0,\"Friction\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":0,\"Friction\":null,\"Password\":null,\"Strict\":null}"],
        // Null where a value is required, including the probe case of a strict level without its sub-object.
        ["{\"Level\":3,\"Strict\":{\"EmergencyExit\":null}}"],
        [$"{{\"Level\":3,{NoFriction},{NoPassword},\"Strict\":{{\"EmergencyExit\":null,{StrictFlags}}},{Tail}}}"],
        [$"{{\"Level\":0,{NoFriction},{NoPassword},\"Strict\":{{{StrictFlags}}},{Tail}}}"],
        [$"{{\"Level\":0,{NoFriction},{NoPassword},\"Strict\":{{{EmergencyExitOk},\"UninstallProtectionConsent\":null,\"BlockSystemSettings\":false}},{Tail}}}"],
        [$"{{\"Level\":0,{NoFriction},{NoPassword},\"Strict\":{{\"EmergencyExit\":{{\"Enabled\":null,\"MaxUsesPerPeriod\":2,\"Period\":1,\"DelayMinutes\":10}},{StrictFlags}}},{Tail}}}"],
        [$"{{\"Level\":0,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":null}}"],
        // Wrong types.
        ["{\"Level\":\"normal\",\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":1.5,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":0,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":1}"],
        ["{\"Level\":1,\"Friction\":{\"WaitSeconds\":\"30\",\"RequiredPhrase\":null},\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":1,\"Friction\":{\"WaitSeconds\":30,\"RequiredPhrase\":5},\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":2,\"Friction\":null,\"Password\":{\"CodeHash\":5,\"HashAlgorithm\":\"pbkdf2-sha256\",\"Salt\":\"abc\"},\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        [$"{{\"Level\":3,{NoFriction},{NoPassword},\"Strict\":{{\"EmergencyExit\":{{\"Enabled\":\"yes\",\"MaxUsesPerPeriod\":2,\"Period\":1,\"DelayMinutes\":10}},{StrictFlags}}},{Tail}}}"],
        // Values outside the enumerations or the validators' ranges.
        ["{\"Level\":9,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        [$"{{\"Level\":3,{NoFriction},{NoPassword},\"Strict\":{{\"EmergencyExit\":{{\"Enabled\":true,\"MaxUsesPerPeriod\":2,\"Period\":7,\"DelayMinutes\":10}},{StrictFlags}}},{Tail}}}"],
        [$"{{\"Level\":3,{NoFriction},{NoPassword},\"Strict\":{{\"EmergencyExit\":{{\"Enabled\":true,\"MaxUsesPerPeriod\":99,\"Period\":1,\"DelayMinutes\":10}},{StrictFlags}}},{Tail}}}"],
        ["{\"Level\":1,\"Friction\":{\"WaitSeconds\":1,\"RequiredPhrase\":null},\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":2,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":2,\"Friction\":null,\"Password\":{\"CodeHash\":\"\",\"HashAlgorithm\":\"pbkdf2-sha256\",\"Salt\":\"abc\"},\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":2,\"Friction\":null,\"Password\":{\"CodeHash\":\"abc\",\"HashAlgorithm\":\"md5\",\"Salt\":\"abc\"},\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        // Unknown and duplicate members.
        ["{\"Level\":0,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false,\"Extra\":1}"],
        ["{\"Level\":0,\"Level\":0,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
    ];

    [Theory]
    [MemberData(nameof(CorruptProtectionJson))]
    public async Task CorruptStartedWithJson_ReportsCorrupt_WithoutThrowing_AndLeavesTheRowAsItIs(string json)
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveStartedWithProtectionAsync("session-1", Config(0));
        }

        database.Execute("UPDATE started_with_protection SET state_version = 1;");
        SetProtectionJson(database, json);
        var before = Dump(database, "started_with_protection");

        await using var reopened = Open(database);
        var record = await reopened.LoadStartedWithProtectionAsync("session-1");

        Assert.Equal(ProtectionRecordStatus.Corrupt, record.Status);
        Assert.Null(record.Value);
        Assert.Equal(before, Dump(database, "started_with_protection"));
    }

    public static IEnumerable<object[]> ValidHandWrittenProtectionJson() =>
    [
        ["{\"Level\":0,\"Friction\":null,\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        ["{\"Level\":1,\"Friction\":{\"WaitSeconds\":30,\"RequiredPhrase\":null},\"Password\":null,\"Strict\":null,\"WindowsAccountSwitchRestriction\":false}"],
        [$"{{\"Level\":3,{NoFriction},{NoPassword},\"Strict\":{{{EmergencyExitOk},{StrictFlags}}},{Tail}}}"],
    ];

    [Theory]
    [MemberData(nameof(ValidHandWrittenProtectionJson))]
    public async Task CompleteWellTypedJson_IsAccepted(string json)
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveStartedWithProtectionAsync("session-1", Config(0));
        }

        database.Execute("UPDATE started_with_protection SET state_version = 1;");
        SetProtectionJson(database, json);

        await using var reopened = Open(database);
        Assert.Equal(ProtectionRecordStatus.Valid, (await reopened.LoadStartedWithProtectionAsync("session-1")).Status);
    }

    [Fact]
    public async Task SaveStartedWith_RejectsAMissingStrictConfigWithArgumentException()
    {
        using var database = new TempDatabase();
        await using var store = Open(database);
        var config = new ProtectionConfig(ProtectionLevel.Strict, Strict: null);

        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveStartedWithProtectionAsync("session-1", config));
        Assert.Equal(ProtectionRecordStatus.Missing, (await store.LoadStartedWithProtectionAsync("session-1")).Status);
    }

    [Theory]
    [InlineData("credited_ticks = required_ticks + 1")]
    [InlineData("credited_ticks = -1")]
    [InlineData("required_ticks = 0, credited_ticks = 0")]
    [InlineData("required_ticks = -5")]
    [InlineData("credited_ticks = 'abc'")]
    public async Task CorruptResumableWait_ReportsCorrupt_AndLeavesTheRowAsItIs(string damage)
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveExitWaitAsync("session-1", TimeSpan.FromMinutes(5), new VisibleWaitSnapshot(TimeSpan.FromMinutes(2)));
        }

        database.Execute($"UPDATE resumable_exit_waits SET {damage} WHERE session_id = 'session-1';");
        var before = Dump(database, "resumable_exit_waits");

        await using var reopened = Open(database);
        var record = await reopened.LoadExitWaitAsync("session-1");

        Assert.Equal(ProtectionRecordStatus.Corrupt, record.Status);
        Assert.Null(record.Value);
        Assert.Equal(before, Dump(database, "resumable_exit_waits"));
    }

    [Theory]
    [InlineData("use_count = -1")]
    [InlineData("use_count = 10001")]
    [InlineData("use_count = 'x'")]
    [InlineData("device_date = '2026-1-5'")]
    [InlineData("device_date = 'not a date'")]
    public async Task CorruptLedgerRow_MakesTheWholeLedgerCorrupt_AndConsumptionChargesNothing(string damage)
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveEmergencyExitSettingsAsync(DayConfig(5));
            await store.TryConsumeEmergencyExitAsync(Monday, DayConfig(5));
        }

        database.Execute($"UPDATE emergency_exit_uses SET {damage} WHERE device_date = '2026-12-14';");
        var before = Dump(database, "emergency_exit_uses");

        await using (var store = Open(database))
        {
            var ledger = await store.LoadEmergencyExitLedgerAsync();
            Assert.Equal(ProtectionRecordStatus.Corrupt, ledger.Status);
            Assert.Null(ledger.Value);

            var consume = await store.TryConsumeEmergencyExitAsync(Monday, DayConfig(5));
            Assert.Equal(EmergencyExitConsumeOutcome.LedgerCorrupt, consume.Outcome);
            Assert.Null(consume.Allowance);
        }

        Assert.Equal(before, Dump(database, "emergency_exit_uses"));
    }

    [Fact]
    public async Task NewerRowVersions_ReportUnsupportedVersion_WithoutChanges()
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveStartedWithProtectionAsync("session-1", Config(1));
            await store.SaveExitWaitAsync("session-1", TimeSpan.FromMinutes(5), new VisibleWaitSnapshot(TimeSpan.Zero));
            await store.SaveEmergencyExitSettingsAsync(DayConfig(5));
            await store.TryConsumeEmergencyExitAsync(Monday, DayConfig(5));
        }

        database.Execute("UPDATE started_with_protection SET state_version = 3, protection_json = 'future format';");
        database.Execute("UPDATE resumable_exit_waits SET state_version = 2;");
        database.Execute("UPDATE emergency_exit_uses SET state_version = 2;");
        var before = Tables.Select(table => Dump(database, table)).ToList();

        await using var reopened = Open(database);
        Assert.Equal(ProtectionRecordStatus.UnsupportedVersion, (await reopened.LoadStartedWithProtectionAsync("session-1")).Status);
        Assert.Equal(ProtectionRecordStatus.UnsupportedVersion, (await reopened.LoadExitWaitAsync("session-1")).Status);

        var ledger = await reopened.LoadEmergencyExitLedgerAsync();
        Assert.Equal(ProtectionRecordStatus.UnsupportedVersion, ledger.Status);
        Assert.Null(ledger.Value);

        var consume = await reopened.TryConsumeEmergencyExitAsync(Monday, DayConfig(5));
        Assert.Equal(EmergencyExitConsumeOutcome.LedgerUnsupportedVersion, consume.Outcome);

        Assert.Equal(before, Tables.Select(table => Dump(database, table)).ToList());
    }

    private static void SetProtectionJson(TempDatabase database, string json)
    {
        using var connection = database.OpenRawConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE started_with_protection SET protection_json = $json WHERE session_id = 'session-1';";
        command.Parameters.AddWithValue("$json", json);
        command.ExecuteNonQuery();
    }

    [Fact]
    public async Task InterruptedWrite_LeavesTheEarlierCompleteState()
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveExitWaitAsync("session-1", TimeSpan.FromMinutes(5), new VisibleWaitSnapshot(TimeSpan.FromMinutes(1)));
        }

        // A write that is never committed, as after a crash: the connection closes and SQLite rolls it back.
        using (var connection = database.OpenRawConnection())
        {
            using var transaction = connection.BeginTransaction(deferred: false);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE resumable_exit_waits SET credited_ticks = required_ticks;";
            command.ExecuteNonQuery();
        }

        await using var reopened = Open(database);
        var record = await reopened.LoadExitWaitAsync("session-1");
        Assert.Equal(ProtectionRecordStatus.Valid, record.Status);
        Assert.Equal(new VisibleWaitSnapshot(TimeSpan.FromMinutes(1)), record.Value!.Snapshot);
    }

    [Fact]
    public async Task TryConsume_ChargesOnlyWithinTheDailyAllowance_AndCountsByDeviceDate()
    {
        using var database = new TempDatabase();
        await using var store = Open(database);
        var config = DayConfig(2);
        await store.SaveEmergencyExitSettingsAsync(config);

        var first = await store.TryConsumeEmergencyExitAsync(Monday, config);
        var second = await store.TryConsumeEmergencyExitAsync(Monday, config);
        var third = await store.TryConsumeEmergencyExitAsync(Monday, config);
        var nextDay = await store.TryConsumeEmergencyExitAsync(Monday.AddDays(1), config);

        Assert.Equal(EmergencyExitConsumeOutcome.Consumed, first.Outcome);
        Assert.Equal(1, first.Allowance!.UsedInPeriod);
        Assert.Equal(EmergencyExitConsumeOutcome.Consumed, second.Outcome);
        Assert.Equal(2, second.Allowance!.UsedInPeriod);
        Assert.Equal(EmergencyExitConsumeOutcome.AllowanceExhausted, third.Outcome);
        Assert.Equal(2, third.Allowance!.UsedInPeriod);
        Assert.Equal(EmergencyExitConsumeOutcome.Consumed, nextDay.Outcome);
        Assert.Equal(1, nextDay.Allowance!.UsedInPeriod);
        Assert.Equal(1, nextDay.Allowance.RemainingUses);

        // The charges are stored per device date, not per period, so Monday's count is still two on disk.
        Assert.Equal("2", QueryText(database, "SELECT use_count FROM emergency_exit_uses WHERE device_date = '2026-12-14';"));
        Assert.Equal("1", QueryText(database, "SELECT use_count FROM emergency_exit_uses WHERE device_date = '2026-12-15';"));
    }

    [Fact]
    public async Task TryConsume_WeeklyAllowance_SumsMondayToSunday_AndRestoresAClockRollback()
    {
        using var database = new TempDatabase();
        await using var store = Open(database);
        var config = WeekConfig(2);
        await store.SaveEmergencyExitSettingsAsync(config);

        Assert.Equal(EmergencyExitConsumeOutcome.Consumed, (await store.TryConsumeEmergencyExitAsync(Monday, config)).Outcome);
        Assert.Equal(EmergencyExitConsumeOutcome.Consumed, (await store.TryConsumeEmergencyExitAsync(Monday.AddDays(6), config)).Outcome);

        // Sunday is still in the same Monday-to-Sunday week, which is now exhausted.
        Assert.Equal(EmergencyExitConsumeOutcome.AllowanceExhausted, (await store.TryConsumeEmergencyExitAsync(Monday.AddDays(6), config)).Outcome);

        // The following Monday starts a fresh week.
        var nextWeek = await store.TryConsumeEmergencyExitAsync(Monday.AddDays(7), config);
        Assert.Equal(EmergencyExitConsumeOutcome.Consumed, nextWeek.Outcome);
        Assert.Equal(1, nextWeek.Allowance!.UsedInPeriod);

        // Moving the device clock back to the exhausted week restores its consumption (C9).
        var rolledBack = await store.TryConsumeEmergencyExitAsync(Monday, config);
        Assert.Equal(EmergencyExitConsumeOutcome.AllowanceExhausted, rolledBack.Outcome);
        Assert.Equal(2, rolledBack.Allowance!.UsedInPeriod);
    }

    [Fact]
    public async Task TryConsume_RejectsAnInvalidConfiguration_WithoutChargingAnything()
    {
        using var database = new TempDatabase();
        await using var store = Open(database);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            store.TryConsumeEmergencyExitAsync(Monday, new EmergencyExitConfig(MaxUsesPerPeriod: 11)));
        Assert.Equal(ProtectionRecordStatus.Valid, (await store.LoadEmergencyExitLedgerAsync()).Status);
        Assert.Empty((await store.LoadEmergencyExitLedgerAsync()).Value!.UsesByDate);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(10)]
    public async Task TwoHandles_CannotGrantTheSameEmergencyExitTwice(int allowance)
    {
        using var database = new TempDatabase();
        await using var first = Open(database);
        await using var second = Open(database);
        var config = DayConfig(allowance);
        await first.SaveEmergencyExitSettingsAsync(config);

        // Each handle has its own connection pool and gate, so only the BEGIN IMMEDIATE transaction serializes them.
        var attempts = Enumerable.Range(0, 30)
            .Select(index => Task.Run(() => (index % 2 == 0 ? first : second).TryConsumeEmergencyExitAsync(Monday, config)))
            .ToArray();
        var results = await Task.WhenAll(attempts);

        Assert.Equal(allowance, results.Count(result => result.Outcome == EmergencyExitConsumeOutcome.Consumed));
        Assert.Equal(30 - allowance, results.Count(result => result.Outcome == EmergencyExitConsumeOutcome.AllowanceExhausted));
        Assert.Equal(allowance.ToString(System.Globalization.CultureInfo.InvariantCulture), QueryText(database, "SELECT SUM(use_count) FROM emergency_exit_uses;"));
    }
}
