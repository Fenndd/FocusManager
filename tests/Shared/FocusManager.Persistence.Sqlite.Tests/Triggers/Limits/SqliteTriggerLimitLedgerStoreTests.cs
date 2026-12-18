using FocusManager.Core.Tests.Time;
using FocusManager.Core.Tests.Triggers.Limits;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;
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
            Assert.Equal(before.Consumed, after.Consumed);
            Assert.Equal(before.Targets, after.Targets);
            Assert.Equal(TimeBudgetState.Exhausted, after.State);
            Assert.Equal(TimeSpan.FromSeconds(1800), after.Consumed);
        }

        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM trigger_target_usage WHERE target_id = 'app-a' AND device_date = '2026-03-10';"));
    }

    [Fact]
    public async Task PendingReplayOnAnotherDate_CannotUndoExhaustionProvenByCurrentHistory()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var target = LimitTarget.App("app-a");
        var allowance = TimeSpan.FromSeconds(60);
        var recorded = new TargetUsageSpan(Monday, "known-boot", 0, allowance.Ticks);
        var older = new TargetUsageSpan(Monday.AddDays(-1), "boot-1", At(clock, 0).Monotonic.Ticks, At(clock, 30).Monotonic.Ticks);

        await using (var seed = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            await seed.ExecuteAsync(step =>
            {
                step.UpdateTargetUsage(target, [], [recorded, older]);
                return true;
            });
        }

        // A replay of this boot now carries another wall date. Its overlap cannot be assigned
        // while the older row is unreadable. Neither the old row nor the pending time is proof today.
        database.Execute("UPDATE trigger_target_usage SET state_version = 2 WHERE boot_id = 'boot-1';");
        await using var reopened = new SqliteTriggerLimitLedgerStore(Options(database));
        var port = new QueueUsagePort();
        port.Add(new UsageInterval("app-a", At(clock, 0), At(clock, 40)));
        var engine = new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, reopened, [LimitTargetKind.App]);
        var atThreshold = new TimeBudgetLimit("exact", "p1", LimitTargetKind.App, ["app-a"], allowance);
        var above = atThreshold with { LimitId = "uncertain", Allowance = allowance + TimeSpan.FromTicks(1) };

        var statuses = await engine.TickAsync([atThreshold, above]);
        Assert.Equal(TimeBudgetState.Exhausted, statuses[0].State);
        Assert.Equal(allowance, statuses[0].Consumed);
        Assert.Equal([target], new TimeBudgetActivationSource(engine, "exact", "p1").Evaluate().BlockedTargets);
        Assert.Equal(TimeBudgetState.Unavailable, statuses[1].State);
        Assert.Null(new TimeBudgetActivationSource(engine, "uncertain", "p1").Evaluate().BlockedTargets);
        Assert.Equal(2, database.QueryLong("SELECT state_version FROM trigger_target_usage WHERE boot_id = 'boot-1';"));
        Assert.Equal(2, database.QueryLong("SELECT COUNT(*) FROM trigger_target_usage;"));

        // Once readable again, only the ten previously uncounted seconds are charged to today.
        database.Execute("UPDATE trigger_target_usage SET state_version = 1 WHERE boot_id = 'boot-1';");
        foreach (var status in await engine.TickAsync([atThreshold, above]))
        {
            Assert.Equal(TimeBudgetState.Exhausted, status.State);
            Assert.Equal(allowance + TimeSpan.FromSeconds(10), status.Consumed);
        }
        Assert.Equal([older], (await reopened.ExecuteAsync(step => step.ReadTargetUsage(target, Monday.AddDays(-1)))).Spans);
    }

    [Fact]
    public async Task CurrentGroupMemberUnreadable_DoesNotBlockTheGroupOnPartialGeometry()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var allowance = TimeSpan.FromSeconds(60);
        var span = new TargetUsageSpan(Monday, "boot-1", 0, allowance.Ticks);
        await store.ExecuteAsync(step =>
        {
            step.UpdateTargetUsage(LimitTarget.App("a"), [], [span]);
            step.UpdateTargetUsage(LimitTarget.App("b"), [], [span]);
            return true;
        });
        database.Execute("UPDATE trigger_target_usage SET state_version = 2 WHERE target_id = 'b';");
        var engine = new TimeBudgetEngine(Clock(), new ZoneHolder(TimeZoneInfo.Utc), new QueueUsagePort(), store,
            [LimitTargetKind.App, LimitTargetKind.Group]);
        var rule = new TimeBudgetLimit("group", "p1", LimitTargetKind.Group, ["a", "b"], allowance);

        Assert.Equal(TimeBudgetState.Unavailable, (await engine.TickAsync([rule])).Single().State);
        Assert.Null(new TimeBudgetActivationSource(engine, "group", "p1").Evaluate().BlockedTargets);
        Assert.Equal(2, database.QueryLong("SELECT state_version FROM trigger_target_usage WHERE target_id = 'b';"));
    }

    [Fact]
    public async Task LaunchCountersAndReceipts_SurviveRestart()
    {
        using var database = new TempDatabase();
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava"));
        var port = new QueueLaunchPort();
        var limits = new[] { new LaunchLimit("L1", "p1", "app-a", 5) };

        var original = new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, clock.Read());
        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            port.Add(original);
            await new LaunchLimitEngine(clock, zones, port, store).TickAsync(limits);
        }

        clock.Advance(TimeSpan.FromSeconds(2));
        await using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            port.Add(original);
            port.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, clock.Read()));
            var result = await new LaunchLimitEngine(clock, zones, port, store).TickAsync(limits);
            Assert.Equal(2, result.Results.Count);
            Assert.True(result.Results[0].IsRedelivery);
            Assert.False(result.Results[1].IsRedelivery);
            Assert.All(result.Results, row => Assert.Equal(LaunchOutcome.Counted, row.Outcome));
            Assert.Equal(2, result.Statuses.Single().Launches);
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
    public async Task DeleteLimitAsync_DoesNotRemoveArchivedCountersAnchorsOrCoverage()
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

        Assert.Equal(2L, (await store.ReadCounterAsync(key)).Value);
        Assert.Equal(LimitRowStatus.Valid, (await store.ReadAnchorAsync("L1", "app-a")).Status);
        Assert.Equal(LimitRowStatus.Valid, (await store.ExecuteAsync(step => step.ReadCoverage("L1"))).Status);
        Assert.Equal(LimitRowStatus.Valid, (await store.ExecuteAsync(step => step.ReadCoverage("L2"))).Status);
        Assert.Equal(1L, (await store.ReadCounterAsync(other)).Value);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public async Task DatabaseAtVersion5Or6_UpgradesToLatest_KeepsCounters_AndProcessesAnInterval(int version)
    {
        // Exact version 5/6 layout, without later tables or newer schema versions.
        using var database = new TempDatabase();
        using (var profiles = database.CreateProfileStore(SqliteProfileStoreMigrations.All.Take(version).ToArray()))
        {
            await profiles.InitializeAsync();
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

        Assert.Equal(TimeBudgetState.Unavailable, status.State); // Legacy aggregate provenance is unknown.
        Assert.Equal(TimeSpan.FromSeconds(300), status.Consumed);
        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_coverage;"));
        Assert.Equal(6000000000L, database.QueryLong("SELECT counter_value FROM trigger_limit_counters;"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM trigger_target_usage;"));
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
    public async Task DatabaseOfBuild628ddf6_ConvertsTheCoverageInPlace_AndDoesNotInventTargetAttribution(int version)
    {
        using var database = new TempDatabase();
        using (var profiles = database.CreateProfileStore(SqliteProfileStoreMigrations.All.Take(version).ToArray()))
        {
            await profiles.InitializeAsync();
        }

        // Rebuild the shape of build 628ddf6: the first coverage layout at version 5 or 6.
        database.Execute(Build628ddf6CoverageTableSql);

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

        // Neither the old overlaps nor its totals identify an app. Record the new measurable span,
        // keep the old pool as evidence, and don't treat the limit as a fresh allowance.
        var status = (await engine.TickAsync(limits))[0];

        Assert.Equal(TimeSpan.FromSeconds(600), status.Consumed);
        Assert.Equal(TimeBudgetState.Unavailable, status.State);
        var after = (await store.ExecuteAsync(step => step.ReadCoverage("L1"))).Segments;
        Assert.Equal(converted.Segments, after);
        Assert.Equal(Mono(600), after[^1].End.Monotonic.Ticks);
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

        database.Execute("CREATE TRIGGER fail_write BEFORE INSERT ON trigger_target_usage BEGIN SELECT RAISE(ABORT, 'synthetic write outage'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => engine.TickAsync(limits));
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM trigger_target_usage;"));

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

        var stored = await first.ExecuteAsync(step => step.ReadTargetUsage(LimitTarget.App("app-a"), Monday));
        Assert.Equal(TimeSpan.FromSeconds(600).Ticks, stored.Spans.Sum(span => span.EndTicks - span.StartTicks));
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
        Assert.Equal(new TargetLaunchCounts(1, 1),
            (await first.ExecuteAsync(step => step.ReadTargetLaunches(LimitTarget.App("app-a"), Monday))).Counts);
    }

    [Fact]
    public async Task TwoHandles_SameTimestampDistinctEvents_AreNotCoalesced()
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
        port2.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, At(clock, 0)));
        await new LaunchLimitEngine(clock, zones, port1, first).TickAsync(limits);
        var result = await new LaunchLimitEngine(clock, zones, port2, second).TickAsync(limits);

        Assert.Equal(LaunchOutcome.Counted, result.Results.Single().Outcome);
        Assert.Equal(2, result.Statuses.Single().Launches);
    }

    [Fact]
    public async Task DamagedCoverageRow_MakesTheBudgetUnavailable_AndIsLeftUnchanged()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        await store.ExecuteAsync(step =>
        {
            var from = At(Clock(), 0);
            var to = At(Clock(), 60);
            step.UpdateTargetUsage(LimitTarget.App("app-a"), [],
                [new TargetUsageSpan(Monday, from.BootId!, from.Monotonic.Ticks, to.Monotonic.Ticks)]);
            return true;
        });
        database.Execute("UPDATE trigger_target_usage SET state_version = 2;");

        var clock = Clock();
        var port = new QueueUsagePort();
        port.Add(new UsageInterval("app-a", At(clock, 0), At(clock, 600)));
        var engine = new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store, [LimitTargetKind.App]);
        var limits = new[] { new TimeBudgetLimit("L1", "p1", LimitTargetKind.App, ["app-a"], TimeSpan.FromSeconds(1000)) };

        Assert.Equal(TimeBudgetState.Unavailable, (await engine.TickAsync(limits))[0].State);
        Assert.Equal(2L, database.QueryLong("SELECT state_version FROM trigger_target_usage;"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM trigger_target_usage;"));
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM trigger_limit_counters;"));
    }

    [Fact]
    public async Task VersionSevenWithUsage_UpgradesWithoutResettingOrCloningLegacyEvidence()
    {
        using var database = new TempDatabase();
        using (var profiles = database.CreateProfileStore(SqliteProfileStoreMigrations.All.Take(7).ToArray()))
        {
            await profiles.InitializeAsync();
        }

        database.Execute("""
            INSERT INTO trigger_limit_counters VALUES ('group', '2026-03-10', 'usage_ticks', 1, 7000000000);
            INSERT INTO trigger_limit_counters VALUES ('old-app-rule', '2026-03-10', 'launches', 1, 2);
            INSERT INTO trigger_limit_counters VALUES ('old-app-rule', '2026-03-10', 'denied_attempts', 1, 1);
            INSERT INTO trigger_limit_anchors VALUES ('old-app-rule', 'app-a', 1, 'boot-1', 100);
            """);
        var rawBefore = database.Snapshot().Where(line => line.StartsWith("trigger_limit_", StringComparison.Ordinal)).ToArray();
        using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.Utc);
        var budget = new TimeBudgetEngine(clock, zones, new QueueUsagePort(), store, [LimitTargetKind.App, LimitTargetKind.Group]);
        var archivedGroup = new TimeBudgetLimit("group", "p1", LimitTargetKind.Group, ["app-a", "app-b"], TimeSpan.FromMinutes(10));
        Assert.Equal(TimeBudgetState.Unavailable, (await budget.TickAsync([archivedGroup])).Single().State);
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM trigger_target_usage;"));

        var port = new QueueLaunchPort();
        port.Add(new LaunchEvent("app-a", LaunchEventKind.DeliberateOpen, clock.Read()));
        var launch = await new LaunchLimitEngine(clock, zones, port, store).TickAsync([new LaunchLimit("new-id", "p1", "app-a", 2)]);
        Assert.Equal(LaunchOutcome.Denied, launch.Results.Single().Outcome);
        Assert.Equal(2, launch.Statuses.Single().Launches);
        Assert.Equal(2, launch.Statuses.Single().DeniedAttempts);
        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(rawBefore, database.Snapshot().Where(line => line.StartsWith("trigger_limit_", StringComparison.Ordinal)).ToArray());
        Assert.Equal(1, database.QueryLong("SELECT count(*) FROM trigger_launch_receipts;"));
    }

    [Fact]
    public async Task TwoUnattributableLegacyLaunchSeries_NeverBecomeADoubledOrFreshAllowance()
    {
        using var database = new TempDatabase();
        using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var target = LimitTarget.App("app-a");
        await store.ReadCounterAsync(new LimitCounterKey("warm", Monday, LimitCounter.Launches));
        SeedAmbiguousLaunches(database);
        var clock = Clock();
        var port = new QueueLaunchPort();
        var engine = new LaunchLimitEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store);

        for (var i = 0; i < 3; i++)
        {
            port.Add(new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read()));
        }

        Assert.All((await engine.TickAsync([])).Results, result => Assert.Equal(LaunchOutcome.Counted, result.Outcome));
        var before = database.Snapshot();
        var unresolved = new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read());
        port.Add(unresolved);
        var result = await engine.TickAsync([new LaunchLimit("new-id", "profile", target.Id, 4)]);

        Assert.Equal(LaunchLimitState.Unavailable, Assert.Single(result.Statuses).State);
        Assert.Equal(LaunchOutcome.Unavailable, Assert.Single(result.Results).Outcome);
        Assert.Equal(new TargetLaunchCounts(3, 0), (await store.ExecuteAsync(step => step.ReadTargetLaunches(target, Monday))).Counts);
        Assert.Equal(LimitRowStatus.Missing, (await store.ExecuteAsync(step => step.ReadLaunchReceipt(unresolved.EventId))).Status);
        Assert.Equal(before, database.Snapshot());
    }

    [Fact]
    public async Task ExactLaunchesAtLimit_ProveTargetExhaustionDespiteAmbiguousLegacy_AndDenialReplaysOnce()
    {
        using var database = new TempDatabase();
        var app = LimitTarget.App("app-a");
        var clock = Clock();
        var zones = new ZoneHolder(TimeZoneInfo.Utc);
        var rules = new[]
        {
            new LaunchLimit("new-id", "profile", app.Id, 4),
            new LaunchLimit("wider", "profile", app.Id, 5)
        };
        var attempt = new LaunchEvent(app.Id, LaunchEventKind.DeliberateOpen, clock.Read());
        IReadOnlyList<string> oldRows;

        using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            await store.ReadCounterAsync(new LimitCounterKey("warm", Monday, LimitCounter.Launches));
            SeedAmbiguousLaunches(database);
            oldRows = database.Snapshot().Where(line => line.StartsWith("trigger_limit_", StringComparison.Ordinal)).ToArray();
            var port = new QueueLaunchPort();
            var engine = new LaunchLimitEngine(clock, zones, port, store);
            for (var i = 0; i < 4; i++)
            {
                port.Add(new LaunchEvent(app.Id, LaunchEventKind.DeliberateOpen, clock.Read()));
            }

            Assert.Collection((await engine.TickAsync([])).Results,
                x => Assert.Equal(LaunchOutcome.Counted, x.Outcome), x => Assert.Equal(LaunchOutcome.Counted, x.Outcome),
                x => Assert.Equal(LaunchOutcome.Counted, x.Outcome), x => Assert.Equal(LaunchOutcome.Counted, x.Outcome));

            var states = (await engine.TickAsync(rules)).Statuses;
            Assert.Equal(LaunchLimitState.Reached, states[0].State);
            Assert.Equal(4, states[0].Launches);
            Assert.Equal(LaunchLimitState.Unavailable, states[1].State);
            var report = new LaunchLimitActivationSource(engine, "new-id", "profile").Evaluate();
            Assert.Equal(ActivationEffect.TargetBlock, report.Effect);
            Assert.Equal(ActivationReasonCode.LaunchLimitReached, report.Reason);
            Assert.Equal([app], report.BlockedTargets);

            port.Add(attempt);
            database.Execute("CREATE TRIGGER synthetic_receipt_fault BEFORE INSERT ON trigger_launch_receipts BEGIN SELECT RAISE(ABORT, 'synthetic receipt error'); END;");
            var beforeFault = database.Snapshot();
            await Assert.ThrowsAsync<SqliteException>(() => engine.TickAsync(rules));
            Assert.Equal(beforeFault, database.Snapshot());
            Assert.Equal(LimitRowStatus.Missing, (await store.ExecuteAsync(step => step.ReadLaunchReceipt(attempt.EventId))).Status);
            database.Execute("DROP TRIGGER synthetic_receipt_fault;");

            var denied = await engine.TickAsync(rules);
            var decision = Assert.Single(denied.Results);
            Assert.Equal(LaunchOutcome.Denied, decision.Outcome);
            Assert.False(decision.IsRedelivery);
            Assert.Equal(LaunchLimitState.Reached, denied.Statuses[0].State);
            Assert.Equal(1, denied.Statuses[0].DeniedAttempts);
            Assert.Equal(new LaunchReceipt(attempt.EventId, app, Monday, LaunchOutcome.Denied),
                (await store.ExecuteAsync(step => step.ReadLaunchReceipt(attempt.EventId))).Receipt);
        }

        using var reopened = new SqliteTriggerLimitLedgerStore(Options(database));
        var replay = new QueueLaunchPort();
        replay.Add(attempt);
        replay.Add(new LaunchEvent("app-b", LaunchEventKind.DeliberateOpen, clock.Read()));
        var read = await new LaunchLimitEngine(clock, zones, replay, reopened).TickAsync(rules);
        Assert.Collection(read.Results,
            item => { Assert.True(item.IsRedelivery); Assert.Equal(LaunchOutcome.Denied, item.Outcome); },
            item => Assert.Equal(LaunchOutcome.Counted, item.Outcome));
        Assert.Equal(LaunchLimitState.Reached, read.Statuses[0].State);
        Assert.Equal(LaunchLimitState.Unavailable, read.Statuses[1].State);
        Assert.Equal(new TargetLaunchCounts(4, 1),
            (await reopened.ExecuteAsync(step => step.ReadTargetLaunches(app, Monday))).Counts);
        Assert.Equal(new TargetLaunchCounts(1, 0),
            (await reopened.ExecuteAsync(step => step.ReadTargetLaunches(LimitTarget.App("app-b"), Monday))).Counts);
        Assert.Equal(oldRows, database.Snapshot().Where(line => line.StartsWith("trigger_limit_", StringComparison.Ordinal)).ToArray());
    }

    [Fact]
    public async Task EarlierAmbiguousAdmission_DoesNotDelayADistinctKnownTargetDenial()
    {
        using var database = new TempDatabase();
        using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var target = LimitTarget.App("app-a");
        await store.ReadCounterAsync(new LimitCounterKey("warm", Monday, LimitCounter.Launches));
        SeedAmbiguousLaunches(database);
        var clock = Clock();
        var port = new QueueLaunchPort();
        var engine = new LaunchLimitEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store);
        for (var i = 0; i < 3; i++)
        {
            port.Add(new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read()));
        }

        Assert.All((await engine.TickAsync([])).Results, result => Assert.Equal(LaunchOutcome.Counted, result.Outcome));
        var prior = new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read());
        var knownDenial = new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read()) with { TargetAlreadyBlocked = true };
        var later = new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read());
        var limits = new[] { new LaunchLimit("new-id", "profile", target.Id, 4) };
        port.Add(prior);
        port.Add(knownDenial);
        port.Add(later);
        var first = await engine.TickAsync(limits);

        Assert.Equal([LaunchOutcome.Unavailable, LaunchOutcome.Denied, LaunchOutcome.Unavailable],
            first.Results.Select(r => r.Outcome));
        Assert.Equal(LaunchLimitState.Unavailable, Assert.Single(first.Statuses).State);
        Assert.Equal(new TargetLaunchCounts(3, 1),
            (await store.ExecuteAsync(step => step.ReadTargetLaunches(target, Monday))).Counts);
        Assert.Equal(LimitRowStatus.Missing, (await store.ExecuteAsync(step => step.ReadLaunchReceipt(prior.EventId))).Status);
        Assert.Equal(LimitRowStatus.Missing, (await store.ExecuteAsync(step => step.ReadLaunchReceipt(later.EventId))).Status);
        Assert.Equal(LaunchOutcome.Denied, (await store.ExecuteAsync(step => step.ReadLaunchReceipt(knownDenial.EventId))).Receipt!.Outcome);

        port.Add(knownDenial);
        var retry = await engine.TickAsync(limits);
        Assert.Equal([prior, later, knownDenial], retry.Results.Select(r => r.Event));
        Assert.Equal([LaunchOutcome.Unavailable, LaunchOutcome.Unavailable, LaunchOutcome.Denied],
            retry.Results.Select(r => r.Outcome));
        Assert.True(retry.Results[2].IsRedelivery);
        Assert.Equal(new TargetLaunchCounts(3, 1),
            (await store.ExecuteAsync(step => step.ReadTargetLaunches(target, Monday))).Counts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EarlierUnreadableReceipt_DoesNotDelayADistinctReachedThresholdDenial(bool attributableLegacy)
    {
        using var database = new TempDatabase();
        using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var target = LimitTarget.App("app-a");
        var clock = Clock();
        var port = new QueueLaunchPort();
        var engine = new LaunchLimitEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, store);
        var old = new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read());
        port.Add(old);
        Assert.Equal(LaunchOutcome.Counted, Assert.Single((await engine.TickAsync([])).Results).Outcome);
        database.Execute("UPDATE trigger_launch_receipts SET state_version = 2;");
        if (attributableLegacy)
        {
            database.Execute("""
                INSERT INTO trigger_limit_counters VALUES ('scope-a', '2026-03-10', 'launches', 1, 1);
                INSERT INTO trigger_limit_anchors VALUES ('scope-a', 'app-a', 1, 'boot', 100);
                """);
        }

        var denied = new LaunchEvent(target.Id, LaunchEventKind.DeliberateOpen, clock.Read());
        port.Add(old);
        port.Add(denied);

        var threshold = attributableLegacy ? 2 : 1;
        var result = await engine.TickAsync([new LaunchLimit("rule", "profile", target.Id, threshold)]);

        Assert.Equal([LaunchOutcome.Unavailable, LaunchOutcome.Denied], result.Results.Select(r => r.Outcome));
        Assert.Equal(LaunchLimitState.Reached, Assert.Single(result.Statuses).State);
        Assert.Equal(new TargetLaunchCounts(1, 1),
            (await store.ExecuteAsync(step => step.ReadTargetLaunches(target, Monday))).Counts);
        Assert.Equal(LimitRowStatus.UnsupportedVersion, (await store.ExecuteAsync(step => step.ReadLaunchReceipt(old.EventId))).Status);
        Assert.Equal(LaunchOutcome.Denied, (await store.ExecuteAsync(step => step.ReadLaunchReceipt(denied.EventId))).Receipt!.Outcome);
    }

    private static void SeedAmbiguousLaunches(TempDatabase database) => database.Execute("""
        INSERT INTO trigger_limit_counters VALUES ('scope-a', '2026-03-10', 'launches', 1, 2);
        INSERT INTO trigger_limit_counters VALUES ('scope-b', '2026-03-10', 'launches', 1, 3);
        INSERT INTO trigger_limit_anchors VALUES ('scope-a', 'app-a', 1, 'boot', 100);
        INSERT INTO trigger_limit_anchors VALUES ('scope-b', 'app-a', 1, 'boot', 101);
        """);

    [Fact]
    public async Task VersionTenMigrationFailure_RollsBackNewTables_AndLeavesLegacyUsage()
    {
        using var database = new TempDatabase();
        using (var profiles = database.CreateProfileStore(SqliteProfileStoreMigrations.All.Take(9).ToArray()))
        {
            await profiles.InitializeAsync();
        }

        database.Execute("""
            INSERT INTO trigger_limit_counters VALUES ('group', '2026-03-10', 'usage_ticks', 1, 7000000000);
            CREATE INDEX ix_trigger_limit_anchors_target ON trigger_limit_anchors(limit_id);
            """);
        var before = database.Snapshot();
        using (var failing = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            await Assert.ThrowsAsync<SqliteException>(() => failing.ReadCounterAsync(new LimitCounterKey("group", Monday, LimitCounter.UsageTicks)));
        }

        Assert.Equal(9, database.UserVersion());
        Assert.Equal(before, database.Snapshot());
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM sqlite_master WHERE name='trigger_target_usage';"));

        database.Execute("DROP INDEX ix_trigger_limit_anchors_target;");
        using var retry = new SqliteTriggerLimitLedgerStore(Options(database));
        Assert.Equal(7000000000L, (await retry.ReadCounterAsync(new LimitCounterKey("group", Monday, LimitCounter.UsageTicks))).Value);
        Assert.Equal(LatestVersion, database.UserVersion());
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
            .Where(path => !path.EndsWith("ActivationModels.cs", StringComparison.Ordinal))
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
