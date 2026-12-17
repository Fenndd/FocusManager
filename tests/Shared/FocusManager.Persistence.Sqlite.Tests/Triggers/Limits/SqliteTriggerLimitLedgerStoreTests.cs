using FocusManager.Core.Tests.Time;
using FocusManager.Core.Tests.Triggers.Limits;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Limits;
using FocusManager.Persistence.Sqlite.Triggers.Limits;
using Microsoft.Data.Sqlite;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests.Triggers.Limits;

/// <summary>
/// Device-local daily limit counters and launch anchors (T090) on synthetic temp databases: consumption and anchors across
/// simulated restarts with the shared engines, damaged and newer rows, all-or-nothing commits, deletion and schema version 5.
/// </summary>
public sealed class SqliteTriggerLimitLedgerStoreTests
{
    private static readonly int LatestVersion = SqliteProfileStoreMigrations.All.Count;

    private static readonly DateOnly Monday = new(2026, 3, 10);

    [Fact]
    public async Task BudgetConsumption_SurvivesRestart_WithIdenticalStatus()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava"));
        var port = new QueueUsagePort();
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1800)) };

        var start = clock.Read();
        clock.Advance(TimeSpan.FromSeconds(1800));
        port.Add(new UsageInterval("app-a", start, clock.Read()));

        TimeBudgetStatus before;
        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            before = (await new TimeBudgetEngine(clock, zones, port, store, [LimitTargetKind.App]).TickAsync(limits))[0];
        }

        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            var after = (await new TimeBudgetEngine(clock, zones, port, store, [LimitTargetKind.App]).TickAsync(limits))[0];
            Assert.Equal(before, after);
            Assert.Equal(TimeBudgetState.Exhausted, after.State);
            Assert.Equal(TimeSpan.FromSeconds(1800), after.Consumed);
        }

        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_counters WHERE limit_id = 'L1' AND device_date = '2026-03-10';"));
    }

    [Fact]
    public async Task LaunchCountAndAnchor_SurviveRestart()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava"));
        var port = new QueueLaunchPort();
        var limits = new[] { new LaunchLimit("L1", "p1", "app-a", 5) };

        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            port.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, clock.Read()));
            await new LaunchLimitEngine(clock, zones, port, store).TickAsync(limits);
        }

        clock.Advance(TimeSpan.FromSeconds(2));
        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            // The anchor was stored, so a repeat 2 s after the first open is coalesced after the restart.
            port.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, clock.Read()));
            var result = await new LaunchLimitEngine(clock, zones, port, store).TickAsync(limits);
            Assert.Equal(LaunchOutcome.Coalesced, result.Results.Single().Outcome);
            Assert.Equal(1, result.Statuses.Single().Launches);
        }
    }

    [Fact]
    public async Task ExecuteAsync_WritingADamagedRow_ThrowsAndStoresNothing()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        await store.ReadCounterAsync(new LimitCounterKey("init", Monday, LimitCounter.Launches));
        database.Execute("INSERT INTO trigger_limit_counters VALUES ('L1', '2026-03-10', 'usage_ticks', 2, 5);");
        database.Execute("INSERT INTO trigger_limit_counters VALUES ('L1', '2026-03-10', 'launches', 1, 'many');");

        var healthy = new LimitCounterKey("L2", Monday, LimitCounter.UsageTicks);
        var newer = new LimitCounterKey("L1", Monday, LimitCounter.UsageTicks);
        var damaged = new LimitCounterKey("L1", Monday, LimitCounter.Launches);

        Assert.Equal(LimitRowStatus.UnsupportedVersion, (await store.ReadCounterAsync(newer)).Status);
        Assert.Equal(LimitRowStatus.Corrupt, (await store.ReadCounterAsync(damaged)).Status);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ExecuteAsync(step =>
        {
            step.WriteCounter(healthy, 60_000_000_000);
            step.WriteCounter(newer, 1);
            return true;
        }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ExecuteAsync(step =>
        {
            step.WriteCounter(damaged, 1);
            return true;
        }));

        Assert.Equal(LimitRowStatus.Missing, (await store.ReadCounterAsync(healthy)).Status);
        Assert.Equal(2L, database.QueryLong("SELECT state_version FROM trigger_limit_counters WHERE counter = 'usage_ticks';"));
        Assert.Equal(5L, database.QueryLong("SELECT counter_value FROM trigger_limit_counters WHERE counter = 'usage_ticks';"));
    }

    [Fact]
    public async Task ExecuteAsync_ExceptionFromTheWork_RollsBackEveryWrite()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var key = new LimitCounterKey("L1", Monday, LimitCounter.Launches);

        await Assert.ThrowsAsync<IOException>(() => store.ExecuteAsync<bool>(step =>
        {
            step.WriteCounter(key, 3);
            step.WriteAnchor(new LimitAnchor("L1", "app-a", "boot-1", TimeSpan.FromSeconds(9)));
            step.WriteCoverage("L1", [Segment(0, 60)]);
            throw new IOException("Synthetic failure after the writes.");
        }));

        Assert.Equal(LimitRowStatus.Missing, (await store.ReadCounterAsync(key)).Status);
        Assert.Equal(LimitRowStatus.Missing, (await store.ReadAnchorAsync("L1", "app-a")).Status);
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_coverage;"));
    }

    [Fact]
    public async Task AnchorRows_NewerOrDamaged_AreReportedAndNotOverwritten()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        await store.ReadCounterAsync(new LimitCounterKey("init", Monday, LimitCounter.Launches));
        database.Execute("INSERT INTO trigger_limit_anchors VALUES ('L1', 'app-a', 2, 'boot-1', 100);");
        database.Execute("INSERT INTO trigger_limit_anchors VALUES ('L1', 'app-b', 1, 'boot-1', 'soon');");

        Assert.Equal(LimitRowStatus.UnsupportedVersion, (await store.ReadAnchorAsync("L1", "app-a")).Status);
        Assert.Equal(LimitRowStatus.Corrupt, (await store.ReadAnchorAsync("L1", "app-b")).Status);

        var overwrite = new LimitAnchor("L1", "app-a", "boot-2", TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ExecuteAsync(step =>
        {
            step.WriteAnchor(overwrite);
            return true;
        }));
        Assert.Equal(2L, database.QueryLong("SELECT state_version FROM trigger_limit_anchors WHERE target_id = 'app-a';"));
    }

    [Fact]
    public async Task CoverageRows_RoundTrip_AndNewerOrDamagedAreReportedAndNotOverwritten()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var segments = new[] { Segment(0, 600), Segment(900, 1200) };
        await store.ExecuteAsync(step =>
        {
            step.WriteCoverage("L1", segments);
            return true;
        });

        var read = await store.ExecuteAsync(step => step.ReadCoverage("L1"));
        Assert.Equal(LimitRowStatus.Valid, read.Status);
        Assert.Equal(segments, read.Segments);
        Assert.Equal(LimitRowStatus.Missing, (await store.ExecuteAsync(step => step.ReadCoverage("L2"))).Status);

        database.Execute("UPDATE trigger_limit_coverage SET state_version = 2 WHERE start_monotonic_ticks = 0;");
        Assert.Equal(LimitRowStatus.UnsupportedVersion, (await store.ExecuteAsync(step => step.ReadCoverage("L1"))).Status);
        database.Execute("UPDATE trigger_limit_coverage SET state_version = 1, end_monotonic_ticks = 'soon' WHERE start_monotonic_ticks = 0;");
        Assert.Equal(LimitRowStatus.Corrupt, (await store.ExecuteAsync(step => step.ReadCoverage("L1"))).Status);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ExecuteAsync(step =>
        {
            step.WriteCoverage("L1", []);
            return true;
        }));
        Assert.Equal(2, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_coverage;"));
    }

    [Fact]
    public async Task DeleteLimitAsync_RemovesCountersAnchorsAndCoverage_OfThatLimitOnly()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var key = new LimitCounterKey("L1", Monday, LimitCounter.Launches);
        var other = new LimitCounterKey("L2", Monday, LimitCounter.Launches);
        await store.ExecuteAsync(step =>
        {
            step.WriteCounter(key, 2);
            step.WriteCounter(other, 1);
            step.WriteAnchor(new LimitAnchor("L1", "app-a", "boot-1", TimeSpan.FromSeconds(9)));
            step.WriteCoverage("L1", [Segment(0, 60)]);
            step.WriteCoverage("L2", [Segment(0, 60)]);
            return true;
        });

        await store.DeleteLimitAsync("L1");

        Assert.Equal(LimitRowStatus.Missing, (await store.ReadCounterAsync(key)).Status);
        Assert.Equal(LimitRowStatus.Missing, (await store.ReadAnchorAsync("L1", "app-a")).Status);
        Assert.Equal(LimitRowStatus.Missing, (await store.ExecuteAsync(step => step.ReadCoverage("L1"))).Status);
        Assert.Equal(LimitRowStatus.Valid, (await store.ExecuteAsync(step => step.ReadCoverage("L2"))).Status);
        Assert.Equal(1L, (await store.ReadCounterAsync(other)).Value);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public async Task DatabaseAtVersion5Or6_UpgradesToLatest_KeepsCounters_AndProcessesAnInterval(int version)
    {
        // The exact shapes shipped before the coverage table: version 5 (counters and anchors, T090) and version 6
        // (plus the T104 statistics tables). Dropping the later tables of a fresh database leaves exactly those shapes.
        using var database = new TempDatabase();
        await using (var profiles = new SqliteProfileStore(Options(database)))
        {
            await profiles.InitializeAsync();
        }

        database.Execute("DROP TABLE trigger_limit_coverage;");
        if (version == 5)
        {
            database.Execute("DROP TABLE statistics_sessions; DROP TABLE statistics_usage; DROP TABLE statistics_blocked_attempts; DROP TABLE statistics_state;");
        }

        database.Execute("INSERT INTO trigger_limit_counters VALUES ('L1', '2026-03-10', 'usage_ticks', 1, 6000000000);");
        database.Execute($"PRAGMA user_version = {version};");
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'trigger_limit_coverage';"));

        var clock = Clock();
        var port = new QueueUsagePort();
        var start = clock.Read();
        port.Add(new UsageInterval("app-a", start, start with { Monotonic = start.Monotonic + TimeSpan.FromSeconds(300), WallClockUtc = start.WallClockUtc.AddSeconds(300) }));
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var engine = new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store, [LimitTargetKind.App]);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };

        var status = (await engine.TickAsync(limits))[0];

        Assert.Equal(TimeSpan.FromSeconds(900), status.Consumed);
        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.True(LatestVersion >= 7);
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_coverage;"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_counters;"));
    }

    // The coverage table exactly as build 628ddf6 created it in the version 5 step (first layout, no position column).
    private const string Build628ddf6CoverageTableSql = @"
CREATE TABLE trigger_limit_coverage (
    limit_id TEXT NOT NULL,
    boot_id TEXT NOT NULL,
    start_monotonic_ticks INTEGER NOT NULL,
    state_version INTEGER NOT NULL,
    start_wall_utc_ticks INTEGER NOT NULL,
    end_monotonic_ticks INTEGER NOT NULL,
    end_wall_utc_ticks INTEGER NOT NULL,
    PRIMARY KEY (limit_id, boot_id, start_monotonic_ticks)
);";

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public async Task DatabaseOfBuild628ddf6_ConvertsTheCoverageInPlace_KeepsRowsInRecencyOrder_AndChargesOnlyTheNewPart(int version)
    {
        using var database = new TempDatabase();
        await using (var profiles = new SqliteProfileStore(Options(database)))
        {
            await profiles.InitializeAsync();
        }

        // Rebuild the shape of build 628ddf6: the first coverage layout at version 5 or 6.
        database.Execute("DROP TABLE trigger_limit_coverage;");
        database.Execute(Build628ddf6CoverageTableSql);
        if (version == 5)
        {
            database.Execute("DROP TABLE statistics_sessions; DROP TABLE statistics_usage; DROP TABLE statistics_blocked_attempts; DROP TABLE statistics_state;");
        }

        var baseWall = new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero);
        long Mono(int seconds) => (TimeSpan.FromHours(1) + TimeSpan.FromSeconds(seconds)).Ticks;
        long Wall(int seconds, int dayOffset = 0) => baseWall.AddDays(dayOffset).AddSeconds(seconds).UtcTicks;

        // "z-old" sorts last by name but was used on an earlier day; "boot-1" is the boot of the clock used below.
        database.Execute($"INSERT INTO trigger_limit_coverage VALUES ('L1', 'boot-1', {Mono(0)}, 1, {Wall(0)}, {Mono(600)}, {Wall(600)});");
        database.Execute($"INSERT INTO trigger_limit_coverage VALUES ('L1', 'z-old', {Mono(5000)}, 1, {Wall(5000, -2)}, {Mono(5100)}, {Wall(5100, -2)});");
        database.Execute($"INSERT INTO trigger_limit_coverage VALUES ('L1', 'z-old', {Mono(100)}, 1, {Wall(100, -2)}, {Mono(200)}, {Wall(200, -2)});");
        database.Execute($"INSERT INTO trigger_limit_coverage VALUES ('L2', 'b', {Mono(0)}, 1, {Wall(0)}, {Mono(60)}, {Wall(60)});");
        database.Execute("INSERT INTO trigger_limit_counters VALUES ('L1', '2026-03-10', 'usage_ticks', 1, 6000000000);");
        database.Execute($"PRAGMA user_version = {version};");

        var clock = Clock();
        var port = new QueueUsagePort();
        var start = clock.Read();
        port.Add(new UsageInterval(
            "app-a",
            start with { Monotonic = start.Monotonic + TimeSpan.FromSeconds(300), WallClockUtc = start.WallClockUtc.AddSeconds(300) },
            start with { Monotonic = start.Monotonic + TimeSpan.FromSeconds(900), WallClockUtc = start.WallClockUtc.AddSeconds(900) }));
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var engine = new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store, [LimitTargetKind.App]);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };

        // Opening the store runs v7. The kept spans are ordered by boot recency (the latest end wall clock), then by start.
        await store.ReadCounterAsync(new LimitCounterKey("L1", Monday, LimitCounter.UsageTicks));
        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(4, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_coverage;"));
        var converted = await store.ExecuteAsync(step => step.ReadCoverage("L1"));
        Assert.Equal(LimitRowStatus.Valid, converted.Status);
        Assert.Equal(
            [("z-old", Mono(100)), ("z-old", Mono(5000)), ("boot-1", Mono(0))],
            converted.Segments.Select(c => (c.BootId, c.Start.Monotonic.Ticks)));
        Assert.Equal("b", Assert.Single((await store.ExecuteAsync(step => step.ReadCoverage("L2"))).Segments).BootId);

        // 300 s to 900 s overlaps the kept 0 s to 600 s: only 600 s to 900 s is new, on top of the stored 600 s.
        var status = (await engine.TickAsync(limits))[0];

        Assert.Equal(TimeSpan.FromSeconds(900), status.Consumed);
        Assert.Equal(TimeBudgetState.Running, status.State);
        var after = (await store.ExecuteAsync(step => step.ReadCoverage("L1"))).Segments;
        Assert.Equal(["z-old", "z-old", "boot-1"], after.Select(c => c.BootId));
        Assert.Equal(Mono(900), after[^1].End.Monotonic.Ticks);
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name LIKE 'trigger_limit_coverage_%';"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM pragma_table_info('trigger_limit_coverage') WHERE name = 'position';"));
    }

    [Fact]
    public async Task CoverageRows_KeepTheWrittenOrder_AcrossHandles()
    {
        using var database = new TempDatabase();
        await using var first = new SqliteTriggerLimitLedgerStore(Options(database));
        await using var second = new SqliteTriggerLimitLedgerStore(Options(database));
        var segments = new[]
        {
            Segment(500, 600) with { BootId = "z-boot" },
            Segment(0, 60) with { BootId = "a-boot" },
            Segment(100, 160) with { BootId = "a-boot" }
        };
        await first.ExecuteAsync(step =>
        {
            step.WriteCoverage("L1", segments);
            return true;
        });

        var read = await second.ExecuteAsync(step => step.ReadCoverage("L1"));

        Assert.Equal(segments, read.Segments);
    }

    [Fact]
    public async Task OverlapAcrossTicks_CountsOnce_AndSurvivesRestart()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.Utc);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };

        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            var port = new QueueUsagePort();
            port.Add(new UsageInterval("app-a", At(clock, 0), At(clock, 600)));
            await new TimeBudgetEngine(clock, zones, port, store, [LimitTargetKind.App]).TickAsync(limits);
        }

        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            var port = new QueueUsagePort();
            port.Add(new UsageInterval("app-a", At(clock, 300), At(clock, 900)));
            var status = (await new TimeBudgetEngine(clock, zones, port, store, [LimitTargetKind.App]).TickAsync(limits))[0];

            Assert.Equal(TimeSpan.FromSeconds(900), status.Consumed);
            Assert.Equal(TimeBudgetState.Running, status.State);
        }
    }

    [Fact]
    public async Task EngineRetry_AfterSqliteWriteFailure_AppliesTheIntervalExactlyOnce()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        await store.ReadCounterAsync(new LimitCounterKey("init", Monday, LimitCounter.Launches));
        var clock = Clock();
        var port = new QueueUsagePort();
        var engine = new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store, [LimitTargetKind.App]);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };
        port.Add(new UsageInterval("app-a", At(clock, 0), At(clock, 600)));

        database.Execute("CREATE TRIGGER fail_write BEFORE INSERT ON trigger_limit_counters BEGIN SELECT RAISE(ABORT, 'synthetic write outage'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => engine.TickAsync(limits));
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_coverage;"));

        database.Execute("DROP TRIGGER fail_write;");
        Assert.Equal(TimeSpan.FromSeconds(600), (await engine.TickAsync(limits))[0].Consumed);
        Assert.Equal(TimeSpan.FromSeconds(600), (await engine.TickAsync(limits))[0].Consumed);
    }

    [Fact]
    public async Task TwoHandles_TimeBudget_DoNotLoseEachOthersUsage()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.Utc);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };
        await using var first = new SqliteTriggerLimitLedgerStore(Options(database));
        await using var second = new SqliteTriggerLimitLedgerStore(Options(database));
        using var hold = new HoldAfterWork();

        var port1 = new QueueUsagePort();
        port1.Add(new UsageInterval("app-a", At(clock, 0), At(clock, 300)));
        var port2 = new QueueUsagePort();
        port2.Add(new UsageInterval("app-a", At(clock, 300), At(clock, 600)));
        var engine1 = new TimeBudgetEngine(clock, zones, port1, new HoldingLedgerStore(first, hold), [LimitTargetKind.App]);
        var engine2 = new TimeBudgetEngine(clock, zones, port2, second, [LimitTargetKind.App]);

        // The first handle has read and written but not stored when the second one starts; the second must wait for it.
        // The SQLite calls complete synchronously, so each tick runs on its own thread.
        var tick1 = Task.Run(() => engine1.TickAsync(limits));
        hold.WaitUntilHeld();
        var tick2 = Task.Run(() => engine2.TickAsync(limits));
        Assert.NotSame(tick2, await Task.WhenAny(tick2, Task.Delay(300)));

        hold.Release();
        await Task.WhenAll(tick1, tick2);
        var status2 = await tick2;

        var stored = await first.ReadCounterAsync(new LimitCounterKey("L1", Monday, LimitCounter.UsageTicks));
        Assert.Equal(TimeSpan.FromSeconds(600).Ticks, stored.Value);
        Assert.Equal(TimeSpan.FromSeconds(600), status2[0].Consumed);
    }

    [Fact]
    public async Task TwoHandles_OverlappingIntervals_CountOnceAcrossHandles()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.Utc);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };
        await using var first = new SqliteTriggerLimitLedgerStore(Options(database));
        await using var second = new SqliteTriggerLimitLedgerStore(Options(database));

        var port1 = new QueueUsagePort();
        port1.Add(new UsageInterval("app-a", At(clock, 0), At(clock, 600)));
        var port2 = new QueueUsagePort();
        port2.Add(new UsageInterval("app-a", At(clock, 300), At(clock, 900)));
        await new TimeBudgetEngine(clock, zones, port1, first, [LimitTargetKind.App]).TickAsync(limits);
        var status = (await new TimeBudgetEngine(clock, zones, port2, second, [LimitTargetKind.App]).TickAsync(limits))[0];

        Assert.Equal(TimeSpan.FromSeconds(900), status.Consumed);
        Assert.Equal(TimeBudgetState.Running, status.State);
    }

    [Fact]
    public async Task TwoHandles_LaunchLimitOfOne_PassesExactlyOneDeliberateOpen()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.Utc);
        var limits = new[] { new LaunchLimit("L1", "p1", "app-a", 1) };
        await using var first = new SqliteTriggerLimitLedgerStore(Options(database));
        await using var second = new SqliteTriggerLimitLedgerStore(Options(database));
        using var hold = new HoldAfterWork();

        var port1 = new QueueLaunchPort();
        port1.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, At(clock, 0)));
        var port2 = new QueueLaunchPort();
        port2.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, At(clock, 30)));
        var engine1 = new LaunchLimitEngine(clock, zones, port1, new HoldingLedgerStore(first, hold));
        var engine2 = new LaunchLimitEngine(clock, zones, port2, second);

        // The SQLite calls complete synchronously, so each tick runs on its own thread.
        var tick1 = Task.Run(() => engine1.TickAsync(limits));
        hold.WaitUntilHeld();
        var tick2 = Task.Run(() => engine2.TickAsync(limits));
        Assert.NotSame(tick2, await Task.WhenAny(tick2, Task.Delay(300)));

        hold.Release();
        await Task.WhenAll(tick1, tick2);

        Assert.Equal(LaunchOutcome.Counted, (await tick1).Results.Single().Outcome);
        Assert.Equal(LaunchOutcome.Denied, (await tick2).Results.Single().Outcome);
        Assert.Equal(1L, (await first.ReadCounterAsync(new LimitCounterKey("L1", Monday, LimitCounter.Launches))).Value);
        Assert.Equal(1L, (await first.ReadCounterAsync(new LimitCounterKey("L1", Monday, LimitCounter.DeniedAttempts))).Value);
    }

    [Fact]
    public async Task TwoHandles_RapidRepeatOnTheOtherHandle_IsCoalescedByTheStoredAnchor()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.Utc);
        var limits = new[] { new LaunchLimit("L1", "p1", "app-a", 3) };
        await using var first = new SqliteTriggerLimitLedgerStore(Options(database));
        await using var second = new SqliteTriggerLimitLedgerStore(Options(database));

        var port1 = new QueueLaunchPort();
        port1.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, At(clock, 0)));
        var port2 = new QueueLaunchPort();
        port2.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, At(clock, 4)));
        await new LaunchLimitEngine(clock, zones, port1, first).TickAsync(limits);
        var result = await new LaunchLimitEngine(clock, zones, port2, second).TickAsync(limits);

        Assert.Equal(LaunchOutcome.Coalesced, result.Results.Single().Outcome);
        Assert.Equal(1, result.Statuses.Single().Launches);
    }

    [Fact]
    public async Task DamagedCoverageRow_MakesTheBudgetUnavailable_AndIsLeftUnchanged()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        await store.ExecuteAsync(step =>
        {
            step.WriteCoverage("L1", [Segment(0, 60)]);
            return true;
        });
        database.Execute("UPDATE trigger_limit_coverage SET state_version = 2;");

        var clock = Clock();
        var port = new QueueUsagePort();
        port.Add(new UsageInterval("app-a", At(clock, 0), At(clock, 600)));
        var engine = new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store, [LimitTargetKind.App]);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };

        Assert.Equal(TimeBudgetState.Unavailable, (await engine.TickAsync(limits))[0].State);
        Assert.Equal(2L, database.QueryLong("SELECT state_version FROM trigger_limit_coverage;"));
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_counters;"));
    }

    [Fact]
    public async Task NewerDatabaseVersion_IsRefused_WithoutChanges()
    {
        using var database = new TempDatabase();
        database.Execute($"PRAGMA user_version = {LatestVersion + 1};");
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));

        await Assert.ThrowsAsync<ProfileStoreVersionException>(() =>
            store.ReadCounterAsync(new LimitCounterKey("L1", Monday, LimitCounter.Launches)));
        Assert.Equal(LatestVersion + 1, database.UserVersion());
    }

    [Fact]
    public async Task FreshDatabase_IsAtLatestVersion_WithLimitTables()
    {
        using var database = new TempDatabase();
        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            Assert.Equal(LimitRowStatus.Missing, (await store.ReadCounterAsync(new LimitCounterKey("L1", Monday, LimitCounter.Launches))).Status);
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'trigger_limit_counters';"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'trigger_limit_anchors';"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'trigger_limit_coverage';"));
    }

    [Fact]
    public void LimitLedgerState_IsNotReferencedByOtherSharedCode()
    {
        // Synchronized document types and the sync contract must not reference counter state (L2, PROT-010).
        var root = FindRepositoryRoot();
        var sharedRoot = Path.Combine(root, "src", "Shared");
        var offenders = Directory.EnumerateFiles(sharedRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}Triggers{Path.DirectorySeparatorChar}Limits{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => !path.EndsWith("SqliteProfileStoreMigrations.cs", StringComparison.Ordinal))
            .Where(path => File.ReadAllText(path).Contains("Triggers.Limits", StringComparison.Ordinal)
                || File.ReadAllText(path).Contains("trigger_limit_", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(root, path))
            .ToList();

        Assert.Empty(offenders);
        Assert.DoesNotContain("trigger_limit", File.ReadAllText(Path.Combine(root, "contracts", "profile-data-model.schema.json")), StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FocusManager.Shared.slnf")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    // A reading <paramref name="seconds"/> after the clock's start (08:00 UTC, one hour of uptime in boot-1).
    private static ProtectedTimeReading At(FakeProtectedClock clock, int seconds)
    {
        var start = clock.Read();
        return start with { Monotonic = start.Monotonic + TimeSpan.FromSeconds(seconds), WallClockUtc = start.WallClockUtc.AddSeconds(seconds) };
    }

    private static LimitCoverageSegment Segment(int startSeconds, int endSeconds) => new(
        "boot-1",
        new LimitCoveragePoint(TimeSpan.FromSeconds(startSeconds), new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero).AddSeconds(startSeconds)),
        new LimitCoveragePoint(TimeSpan.FromSeconds(endSeconds), new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero).AddSeconds(endSeconds)));

    private static FakeProtectedClock Clock() =>
        new("boot-1", TimeSpan.FromHours(1), new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero));

    private static SqliteProfileStoreOptions Options(TempDatabase database) => new() { DatabasePath = database.DatabasePath };
}

/// <summary>Holds a step of <see cref="HoldingLedgerStore"/> after its work, before it is stored, until a test releases it.</summary>
internal sealed class HoldAfterWork : IDisposable
{
    private readonly ManualResetEventSlim _held = new(false);
    private readonly ManualResetEventSlim _release = new(false);

    public void WaitUntilHeld()
    {
        if (!_held.Wait(TimeSpan.FromSeconds(30)))
        {
            throw new TimeoutException("The first handle never reached its step.");
        }
    }

    public void Release() => _release.Set();

    internal void Hold()
    {
        _held.Set();
        if (!_release.Wait(TimeSpan.FromSeconds(30)))
        {
            throw new TimeoutException("The held step was never released.");
        }
    }

    public void Dispose()
    {
        _release.Set();
        _held.Dispose();
        _release.Dispose();
    }
}

/// <summary>Wraps a store so that the first step stays open (read and written, not stored) until the test releases it.</summary>
internal sealed class HoldingLedgerStore(ILimitLedgerStore inner, HoldAfterWork hold) : ILimitLedgerStore
{
    public Task<LimitCounterRead> ReadCounterAsync(LimitCounterKey key, CancellationToken cancellationToken = default) =>
        inner.ReadCounterAsync(key, cancellationToken);

    public Task<LimitAnchorRead> ReadAnchorAsync(string limitId, string targetId, CancellationToken cancellationToken = default) =>
        inner.ReadAnchorAsync(limitId, targetId, cancellationToken);

    public Task<T> ExecuteAsync<T>(Func<ILimitLedgerTransaction, T> work, CancellationToken cancellationToken = default) =>
        inner.ExecuteAsync(
            transaction =>
            {
                var result = work(transaction);
                hold.Hold();
                return result;
            },
            cancellationToken);

    public Task DeleteLimitAsync(string limitId, CancellationToken cancellationToken = default) =>
        inner.DeleteLimitAsync(limitId, cancellationToken);
}
