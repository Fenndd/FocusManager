using FocusManager.Core.Tests.Triggers.Timers;
using FocusManager.Core.Triggers.Timers;
using FocusManager.Persistence.Sqlite.Triggers.Timers;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests.Triggers.Timers;

/// <summary>
/// Device-local timer storage (T088) on synthetic temp databases: the shared timer vectors through
/// SQLite with a new store per simulated process, row validation, and schema version 2 upgrades that
/// keep T029 profile data.
/// </summary>
public sealed class SqliteSessionTimerStoreTests
{
    private static readonly int LatestVersion = SqliteProfileStoreMigrations.All.Count;

    public static IEnumerable<object[]> Cases() => TimerVectorRunner.CaseIds();

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task VectorCase_PassesWithSqliteStoreAcrossRestarts(string caseId)
    {
        using var database = new TempDatabase();
        await TimerVectorRunner.RunAsync(caseId, new SqliteTimerVectorHost(database));
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData("boot-7", true, true)]
    public async Task SavedState_RoundTripsExactly(string? bootId, bool hasMonotonic, bool flags)
    {
        using var database = new TempDatabase();
        var state = new SessionTimerState
        {
            TimerId = "session-1",
            Protection = SessionTimerProtection.Password,
            Phase = SessionTimerPhase.Paused,
            Duration = TimeSpan.FromTicks(36_000_000_123),
            Consumed = TimeSpan.FromTicks(1_234_567),
            CheckpointBootId = bootId,
            CheckpointHasMonotonic = hasMonotonic,
            CheckpointMonotonic = hasMonotonic ? TimeSpan.FromTicks(987_654_321) : TimeSpan.Zero,
            CheckpointWallClockUtc = new DateTimeOffset(2026, 12, 14, 8, 0, 0, 123, TimeSpan.Zero).AddTicks(4567),
            CheckpointWallClockTrusted = flags,
            ElapsedUnverified = flags,
            ExpiryReported = false
        };

        await using (var store = new SqliteSessionTimerStore(Options(database)))
        {
            await store.SaveAsync(state);
        }

        await using (var store = new SqliteSessionTimerStore(Options(database)))
        {
            Assert.Equal(new SessionTimerRecord("session-1", SessionTimerRecordStatus.Valid, state), await store.LoadAsync("session-1"));
            Assert.Equal([new SessionTimerRecord("session-1", SessionTimerRecordStatus.Valid, state)], await store.LoadAllAsync());
        }
    }

    [Theory]
    [InlineData("phase = 'bogus'")]
    [InlineData("protection = 'locked'")]
    [InlineData("duration_ticks = 'abc'")]
    [InlineData("duration_ticks = 0")]
    [InlineData("consumed_ticks = -1")]
    [InlineData("consumed_ticks = duration_ticks + 1")]
    [InlineData("expiry_reported = 2")]
    [InlineData("expiry_reported = 1")]
    [InlineData("checkpoint_wall_trusted = 'yes'")]
    [InlineData("checkpoint_boot_id = x'00'")]
    [InlineData("checkpoint_monotonic_ticks = -5")]
    [InlineData("checkpoint_wall_utc_ticks = 9223372036854775807")]
    [InlineData("state_version = 0")]
    [InlineData("state_version = 'one'")]
    [InlineData("phase = 'expired'")]
    public async Task CorruptRow_IsReportedAndKept_WhileOtherTimersContinue(string damage)
    {
        using var database = new TempDatabase();
        var clock = new Core.Tests.Time.FakeProtectedClock("boot-1", TimeSpan.FromHours(1), DateTimeOffset.UnixEpoch);
        await using (var store = new SqliteSessionTimerStore(Options(database)))
        {
            var engine = new SessionTimerEngine(clock, store, new CountingListener());
            await engine.StartAsync("damaged", TimeSpan.FromMinutes(10), SessionTimerProtection.Strict);
            await engine.StartAsync("healthy", TimeSpan.FromMinutes(10), SessionTimerProtection.Strict);
        }

        database.Execute($"UPDATE session_timers SET {damage} WHERE timer_id = 'damaged';");
        var damagedRow = DamagedRow(database);

        var listener = new CountingListener();
        await using (var store = new SqliteSessionTimerStore(Options(database)))
        {
            Assert.Equal(SessionTimerRecordStatus.Corrupt, (await store.LoadAsync("damaged"))!.Status);

            var engine = new SessionTimerEngine(clock, store, listener);
            clock.Advance(TimeSpan.FromMinutes(20));
            await engine.TickAsync();

            Assert.Equal(SessionTimerStatusKind.Unavailable, (await engine.GetStatusAsync("damaged")).Kind);
            Assert.Equal(SessionTimerStatusKind.Expired, (await engine.GetStatusAsync("healthy")).Kind);
            Assert.Equal(SessionTimerCommandResult.Unavailable, await engine.ExtendAsync("damaged", TimeSpan.FromMinutes(5), confirmed: true));
        }

        Assert.Equal(["healthy"], listener.Reported);
        Assert.Equal(damagedRow, DamagedRow(database));
    }

    [Fact]
    public async Task NewerRowVersion_IsReportedAndKept()
    {
        using var database = new TempDatabase();
        var clock = new Core.Tests.Time.FakeProtectedClock("boot-1", TimeSpan.Zero, DateTimeOffset.UnixEpoch);
        await using (var store = new SqliteSessionTimerStore(Options(database)))
        {
            await new SessionTimerEngine(clock, store, new CountingListener()).StartAsync("t", TimeSpan.FromMinutes(5), SessionTimerProtection.Normal);
        }

        database.Execute("UPDATE session_timers SET state_version = 2, phase = 'future-phase' WHERE timer_id = 't';");
        var row = DamagedRow(database, "t");

        await using (var store = new SqliteSessionTimerStore(Options(database)))
        {
            Assert.Equal(SessionTimerRecordStatus.UnsupportedVersion, (await store.LoadAsync("t"))!.Status);
            clock.Advance(TimeSpan.FromHours(1));
            await new SessionTimerEngine(clock, store, new CountingListener()).TickAsync();
        }

        Assert.Equal(row, DamagedRow(database, "t"));
    }

    [Fact]
    public async Task InvalidState_IsNotSaved()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteSessionTimerStore(Options(database));
        var state = new SessionTimerState
        {
            TimerId = "t",
            Protection = SessionTimerProtection.Normal,
            Phase = SessionTimerPhase.Running,
            Duration = TimeSpan.FromMinutes(1),
            Consumed = TimeSpan.FromMinutes(2),
            CheckpointBootId = null,
            CheckpointHasMonotonic = false,
            CheckpointMonotonic = TimeSpan.Zero,
            CheckpointWallClockUtc = DateTimeOffset.UnixEpoch,
            CheckpointWallClockTrusted = false,
            ElapsedUnverified = false,
            ExpiryReported = false
        };

        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(state));
        Assert.Empty(await store.LoadAllAsync());
    }

    [Fact]
    public async Task VersionOneProfileDatabase_UpgradesAndKeepsProfiles()
    {
        using var database = new TempDatabase();
        var study = ProfileFixtures.Create("study", "Study", revision: 4);
        using (var v1 = database.CreateProfileStore(SqliteProfileStoreMigrations.All[0]))
        {
            await v1.SaveProfileAsync(study);
        }

        Assert.Equal(1, database.UserVersion());
        var profileRows = ProfileRows(database);

        await using (var timers = new SqliteSessionTimerStore(Options(database)))
        {
            Assert.Empty(await timers.LoadAllAsync());
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(profileRows, ProfileRows(database));
        using (var profiles = database.CreateProfileStore())
        {
            Assert.Equal([study], await profiles.ListProfilesAsync());
        }
    }

    [Fact]
    public async Task LegacyTestBuildDatabase_UpgradesWithoutProfilesOrLegacyChanges()
    {
        using var database = new TempDatabase();
        database.Execute(LegacySchemas.WithAllowSubfolders);
        database.Execute(ProfileFixtures.LegacyTestBuildRows);
        var legacyRows = database.Snapshot().Where(line => line.Contains(" row: ", StringComparison.Ordinal)).ToList();

        await using (var timers = new SqliteSessionTimerStore(Options(database)))
        {
            Assert.Empty(await timers.LoadAllAsync());
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM emergency_exit_settings;"));
        Assert.Equal(legacyRows, database.Snapshot().Where(line => line.Contains(" row: ", StringComparison.Ordinal)
            && !line.StartsWith("emergency_exit_settings row:", StringComparison.Ordinal)).ToList());
        using var profiles = database.CreateProfileStore();
        Assert.Empty(await profiles.ListProfilesAsync());
    }

    [Theory]
    [InlineData(99)]
    [InlineData(-1)]
    public async Task UnsupportedDatabaseVersion_IsRefusedWithoutChanges(int version)
    {
        using var database = new TempDatabase();
        await using (var timers = new SqliteSessionTimerStore(Options(database)))
        {
            await timers.LoadAllAsync();
        }

        database.Execute($"PRAGMA user_version = {version};");
        var before = database.Snapshot();

        await using (var timers = new SqliteSessionTimerStore(Options(database)))
        {
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => timers.LoadAllAsync());
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => timers.DeleteAsync("t"));
        }

        Assert.Equal(before, database.Snapshot());
    }

    [Fact]
    public async Task OpenStore_RefusesWritesAfterAnotherBuildUpgrades()
    {
        using var database = new TempDatabase();
        var clock = new Core.Tests.Time.FakeProtectedClock("boot-1", TimeSpan.Zero, DateTimeOffset.UnixEpoch);
        await using var timers = new SqliteSessionTimerStore(Options(database));
        var engine = new SessionTimerEngine(clock, timers, new CountingListener());
        await engine.StartAsync("t", TimeSpan.FromMinutes(5), SessionTimerProtection.Normal);

        database.Execute($"PRAGMA user_version = {LatestVersion + 1};");
        var before = database.Snapshot();

        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => engine.ExtendAsync("t", TimeSpan.FromMinutes(1), confirmed: true));
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => engine.TickAsync());
        Assert.Equal(before, database.Snapshot());
    }

    private static SqliteProfileStoreOptions Options(TempDatabase database) => new() { DatabasePath = database.DatabasePath };

    private static List<string> ProfileRows(TempDatabase database) =>
        database.Snapshot().Where(line => line.StartsWith("profiles row:", StringComparison.Ordinal)).ToList();

    private static string DamagedRow(TempDatabase database, string timerId = "damaged") =>
        database.Snapshot().Single(line => line.StartsWith($"session_timers row: {timerId} ", StringComparison.Ordinal));

    private sealed class CountingListener : ISessionTimerExpiryListener
    {
        public List<string> Reported { get; } = [];

        public Task OnTimerExpiredAsync(string timerId, CancellationToken cancellationToken = default)
        {
            Reported.Add(timerId);
            return Task.CompletedTask;
        }
    }
}

/// <summary>Runs timer vectors on a temp SQLite file; each opened store stands for one process.</summary>
internal sealed class SqliteTimerVectorHost(TempDatabase database) : ITimerVectorHost
{
    public ISessionTimerStore OpenStore() =>
        new SqliteSessionTimerStore(new SqliteProfileStoreOptions { DatabasePath = database.DatabasePath });

    public void CloseStore(ISessionTimerStore store) => ((SqliteSessionTimerStore)store).Dispose();

    public void CorruptRow(string timerId) => Update(timerId, "phase = 'bogus'");

    public void MarkRowNewerVersion(string timerId) => Update(timerId, "state_version = 2");

    public void DeleteRow(string timerId) =>
        database.Execute($"DELETE FROM session_timers WHERE timer_id = '{timerId}';");

    private void Update(string timerId, string assignment) =>
        database.Execute($"UPDATE session_timers SET {assignment} WHERE timer_id = '{timerId}';");
}
