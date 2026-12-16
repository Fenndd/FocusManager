using FocusManager.Core.Tests.Time;
using FocusManager.Core.Tests.Triggers.Limits;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Limits;
using FocusManager.Persistence.Sqlite.Triggers.Limits;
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
    public async Task CommitAsync_IsAllOrNothing_WhenAnyRowIsDamaged()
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

        var committed = await store.CommitAsync(new LimitLedgerCommit(
            [new LimitCounterValue(healthy, 60_000_000_000), new LimitCounterValue(newer, 1)],
            []));

        Assert.False(committed);
        Assert.Equal(LimitRowStatus.Missing, (await store.ReadCounterAsync(healthy)).Status);
        Assert.Equal(2L, database.QueryLong("SELECT state_version FROM trigger_limit_counters WHERE counter = 'usage_ticks';"));
        Assert.Equal(5L, database.QueryLong("SELECT counter_value FROM trigger_limit_counters WHERE counter = 'usage_ticks';"));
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
        Assert.False(await store.CommitAsync(new LimitLedgerCommit([], [overwrite])));
        Assert.Equal(2L, database.QueryLong("SELECT state_version FROM trigger_limit_anchors WHERE target_id = 'app-a';"));
    }

    [Fact]
    public async Task DeleteLimitAsync_RemovesCountersAndAnchors_OfThatLimitOnly()
    {
        using var database = new TempDatabase();
        await using var store = new SqliteTriggerLimitLedgerStore(Options(database));
        var key = new LimitCounterKey("L1", Monday, LimitCounter.Launches);
        var other = new LimitCounterKey("L2", Monday, LimitCounter.Launches);
        Assert.True(await store.CommitAsync(new LimitLedgerCommit(
            [new LimitCounterValue(key, 2), new LimitCounterValue(other, 1)],
            [new LimitAnchor("L1", "app-a", "boot-1", TimeSpan.FromSeconds(9))])));

        await store.DeleteLimitAsync("L1");

        Assert.Equal(LimitRowStatus.Missing, (await store.ReadCounterAsync(key)).Status);
        Assert.Equal(LimitRowStatus.Missing, (await store.ReadAnchorAsync("L1", "app-a")).Status);
        Assert.Equal(1L, (await store.ReadCounterAsync(other)).Value);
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
    public void FreshDatabase_IsAtLatestVersion_WithLimitTables()
    {
        using var database = new TempDatabase();
        using (var store = new SqliteTriggerLimitLedgerStore(Options(database)))
        {
            Assert.Equal(LimitRowStatus.Missing, store.ReadCounterAsync(new LimitCounterKey("L1", Monday, LimitCounter.Launches)).GetAwaiter().GetResult().Status);
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'trigger_limit_counters';"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'trigger_limit_anchors';"));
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

    private static FakeProtectedClock Clock() =>
        new("boot-1", TimeSpan.FromHours(1), new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero));

    private static SqliteProfileStoreOptions Options(TempDatabase database) => new() { DatabasePath = database.DatabasePath };
}
