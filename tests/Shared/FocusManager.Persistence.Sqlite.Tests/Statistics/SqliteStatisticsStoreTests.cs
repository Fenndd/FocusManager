using System.Text.Json;
using System.Text.Json.Nodes;
using FocusManager.Core.Statistics;
using FocusManager.Persistence.Sqlite.Statistics;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests.Statistics;

/// <summary>
/// Local statistics store (T104) on synthetic fixtures in temporary databases: reopen and retention, retried attempts,
/// session recovery, explicit deletion, migration from the schema-version-3 database, the local export shape and refusal
/// of newer schema versions.
/// </summary>
public sealed class SqliteStatisticsStoreTests
{
    private static readonly DateOnly Day = new(2026, 12, 11);

    [Fact]
    public async Task NinetyOneDayOldSession_SurvivesRestart_AndAggregation()
    {
        using var database = new TempDatabase();
        var started = DateTimeOffset.Parse("2026-09-14T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

        await using (var store = database.CreateStatisticsStore())
        {
            await store.RecordSessionAsync(new SessionRecord(
                "old-session", "study", started, started.AddHours(1), 3600, 3600, SessionOutcome.Completed));
        }

        await using var reopened = database.CreateStatisticsStore();
        var history = await reopened.GetSessionHistoryAsync();
        Assert.Single(history);
        Assert.Equal("old-session", history[0].SessionId);

        var progress = await reopened.GetProgressAsync(new DateOnly(2026, 12, 14), StatisticsStoreFixtures.Zone("Europe/Bratislava"), new HashSet<DateOnly>());
        Assert.Equal(3600, progress.TotalFocusedSeconds);
        Assert.Equal(1, progress.CompletedSessionCount);
        Assert.Equal(1, progress.BestStreakDays);
    }

    [Fact]
    public async Task RetriedAttemptDelivery_IsNotCountedAgain_AfterReopen()
    {
        using var database = new TempDatabase();
        var attempt = new BlockedAttemptRecord(
            "event-1", BlockedAttemptCategory.Website, "video.example.com", DateTimeOffset.Parse("2026-12-11T09:42:10Z", System.Globalization.CultureInfo.InvariantCulture));

        await using (var store = database.CreateStatisticsStore())
        {
            Assert.True(await store.RecordBlockedAttemptAsync(attempt));
        }

        await using var reopened = database.CreateStatisticsStore();
        Assert.False(await reopened.RecordBlockedAttemptAsync(attempt));
        // The attempt occurs on 11 December in the device zone; the retry added nothing to that day.
        var day = await reopened.GetDayAsync(Day, StatisticsStoreFixtures.Zone("Europe/Bratislava"));
        Assert.Equal(1, day.BlockedAttempts.Single().Count);
    }

    [Fact]
    public async Task RecoveredSession_ReplacesItsRecord_InsteadOfAddingOne()
    {
        using var database = new TempDatabase();
        var started = DateTimeOffset.Parse("2026-12-11T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

        await using var store = database.CreateStatisticsStore();
        await store.RecordSessionAsync(new SessionRecord("s-recover", "study", started, started.AddMinutes(10), 600, 1800, SessionOutcome.Completed));
        await store.RecordSessionAsync(new SessionRecord("s-recover", "study", started, started.AddMinutes(30), 1800, 1800, SessionOutcome.Completed));

        var history = await store.GetSessionHistoryAsync();
        var record = Assert.Single(history);
        Assert.Equal(1800, record.ActualDurationSeconds);
    }

    [Fact]
    public async Task ExplicitDeletion_RemovesStatisticsOnly_AndKeepsProfiles()
    {
        using var database = new TempDatabase();
        await using (var profiles = database.CreateProfileStore())
        {
            await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        await using (var store = database.CreateStatisticsStore())
        {
            var started = DateTimeOffset.Parse("2026-12-11T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
            await store.RecordSessionAsync(new SessionRecord("s-del", "study", started, started.AddHours(1), 3600, 3600, SessionOutcome.Completed));
            await store.AddUsageAsync(new UsageRecord(Day, UsageCategory.App, "Code.exe", 60));
            await store.DeleteAllStatisticsAsync();

            Assert.Empty(await store.GetSessionHistoryAsync());
            var day = await store.GetDayAsync(Day, StatisticsStoreFixtures.Zone("Europe/Bratislava"));
            Assert.Empty(day.Usage);
        }

        await using var reopenedProfiles = database.CreateProfileStore();
        Assert.NotNull(await reopenedProfiles.GetProfileAsync("study"));
    }

    [Fact]
    public async Task MigrationFromVersionThree_PreservesProfiles_AndReopenIsIdempotent()
    {
        using var database = new TempDatabase();
        await using (var profiles = database.CreateProfileStore(SqliteProfileStoreMigrations.All.Take(3).ToArray()))
        {
            await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        Assert.Equal(3, database.UserVersion());
        var before = database.Snapshot();

        await using (var store = database.CreateStatisticsStore())
        {
            Assert.Empty(await store.GetSessionHistoryAsync());
        }

        Assert.Equal(SqliteProfileStoreMigrations.All.Count, database.UserVersion());

        // Everything except the version and the tables added after version 3 (T098, T090 and T104) is unchanged.
        string[] addedAfterVersion3 =
            ["statistics_", "legacy_protection_limits", "emergency_exit_settings", "emergency_exit_uses", "started_with_protection", "resumable_exit_waits", "trigger_limit_"];
        var after = database.Snapshot()
            .Where(line => !line.StartsWith("user_version=", StringComparison.Ordinal))
            .Where(line => !addedAfterVersion3.Any(name => line.Contains(name, StringComparison.Ordinal)))
            .Where(line => !line.StartsWith("table trigger_target_usage:", StringComparison.Ordinal)
                && !line.StartsWith("table trigger_target_launch_counts:", StringComparison.Ordinal)
                && !line.StartsWith("table trigger_launch_receipts:", StringComparison.Ordinal)
                && !line.StartsWith("index ix_trigger_target_usage_overlap:", StringComparison.Ordinal)
                && !line.StartsWith("index sqlite_autoindex_trigger_target_usage_1:", StringComparison.Ordinal)
                && !line.StartsWith("index sqlite_autoindex_trigger_target_launch_counts_1:", StringComparison.Ordinal)
                && !line.StartsWith("index sqlite_autoindex_trigger_launch_receipts_1:", StringComparison.Ordinal)
                && !line.StartsWith("table profile_schedule_legacy_archive:", StringComparison.Ordinal)
                && !line.StartsWith("index sqlite_autoindex_profile_schedule_legacy_archive_1:", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(before.Where(line => !line.StartsWith("user_version=", StringComparison.Ordinal)), after);

        await using (var profiles = database.CreateProfileStore())
        {
            Assert.NotNull(await profiles.GetProfileAsync("study"));
        }

        await using (var store = database.CreateStatisticsStore())
        {
            Assert.Empty(await store.GetSessionHistoryAsync());
        }

        Assert.Equal(SqliteProfileStoreMigrations.All.Count, database.UserVersion());
    }

    [Fact]
    public async Task Export_OverlappingDeletion_PairsUsageWithItsOwnWriteRevision()
    {
        using var database = new TempDatabase();
        using var release = new ManualResetEventSlim();
        var clock = new PausedFirstWriteClock(release);
        await using var store = database.CreateStatisticsStore(clock);

        var write = Task.Run(() => store.AddUsageAsync(new UsageRecord(Day, UsageCategory.App, "Editor", 60)));
        try
        {
            await clock.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            // Queue both operations while the first write still holds the store gate.
            var export = store.ExportDayAsync(Day, TimeZoneInfo.Utc);
            var delete = store.DeleteAllStatisticsAsync();
            release.Set();
            await Task.WhenAll(write, export, delete);

            var document = await export;
            if (document.Sync.Revision == 1)
            {
                Assert.Equal(60L, Assert.Single(document.Usage).DurationSeconds);
            }
            else
            {
                Assert.Equal(2L, document.Sync.Revision);
                Assert.Empty(document.Usage);
            }

            var afterDelete = await store.ExportDayAsync(Day, TimeZoneInfo.Utc);
            Assert.Equal(2L, afterDelete.Sync.Revision);
            Assert.Empty(afterDelete.Usage);
        }
        finally
        {
            release.Set();
            await write;
        }
    }

    private sealed class PausedFirstWriteClock(ManualResetEventSlim release) : TimeProvider
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override DateTimeOffset GetUtcNow()
        {
            if (Entered.TrySetResult() && !release.Wait(TimeSpan.FromSeconds(15)))
            {
                throw new TimeoutException("Timed out waiting to release the synthetic statistics write.");
            }

            return StatisticsStoreFixtures.FixedNow;
        }
    }

    [Fact]
    public async Task Export_MatchesStatisticsDailyWindowsExample_ExceptSyncRevision()
    {
        using var database = new TempDatabase();
        var examplePath = Path.Combine(AppContext.BaseDirectory, "profile-model", "valid", "statistics-daily-windows.json");
        var example = JsonNode.Parse(File.ReadAllText(examplePath))!.AsObject();

        var zone = StatisticsStoreFixtures.Zone("Europe/Bratislava");
        await using (var store = database.CreateStatisticsStore())
        {
            await store.RecordSessionAsync(new SessionRecord(
                "sess-20261211-01",
                "study",
                DateTimeOffset.Parse("2026-12-11T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
                DateTimeOffset.Parse("2026-12-11T10:30:00Z", System.Globalization.CultureInfo.InvariantCulture),
                5400,
                5400,
                SessionOutcome.Completed));
            await store.AddUsageAsync(new UsageRecord(Day, UsageCategory.App, @"C:\Program Files\Microsoft VS Code\Code.exe", 5400));
            await store.AddUsageAsync(new UsageRecord(Day, UsageCategory.Website, "docs.example.com", 2100));

            foreach (var time in new[] { "2026-12-11T09:00:00Z", "2026-12-11T09:20:00Z", "2026-12-11T09:30:00Z", "2026-12-11T09:42:10Z" })
            {
                await store.RecordBlockedAttemptAsync(new BlockedAttemptRecord(
                    "attempt-" + time,
                    BlockedAttemptCategory.Website,
                    "video.example.com",
                    DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture)));
            }

            var export = await store.ExportDayAsync(Day, zone);
            var exported = JsonNode.Parse(JsonSerializer.Serialize(export))!.AsObject();

            // Field names, enum values, order and values match the contract example; sync revision is local.
            var exportedWithoutSync = JsonNode.Parse(exported.ToJsonString())!.AsObject();
            exportedWithoutSync.Remove("sync");
            var exampleWithoutSync = JsonNode.Parse(example.ToJsonString())!.AsObject();
            exampleWithoutSync.Remove("sync");
            Assert.Equal(exampleWithoutSync.ToJsonString(), exportedWithoutSync.ToJsonString());

            var exampleSyncKeys = example["sync"]!.AsObject().Select(pair => pair.Key).ToList();
            var exportedSyncKeys = exported["sync"]!.AsObject().Select(pair => pair.Key).ToList();
            Assert.Equal(exampleSyncKeys, exportedSyncKeys);
            Assert.False(exported["sync"]!["deleted"]!.GetValue<bool>());
            Assert.True(exported["sync"]!["revision"]!.GetValue<long>() >= 1);
            Assert.Equal("2026-12-16T12:00:00Z", exported["sync"]!["updatedAtUtc"]!.GetValue<string>());
        }
    }

    [Fact]
    public void InvalidDeviceIdOrPlatform_IsRefused()
    {
        using var database = new TempDatabase();

        Assert.Throws<ArgumentException>(() => new SqliteStatisticsStore(new SqliteStatisticsStoreOptions
        {
            DatabasePath = database.DatabasePath,
            DeviceId = "bad id with spaces",
            Platform = "windows"
        }));
        Assert.Throws<ArgumentException>(() => new SqliteStatisticsStore(new SqliteStatisticsStoreOptions
        {
            DatabasePath = database.DatabasePath,
            DeviceId = StatisticsStoreFixtures.DeviceId,
            Platform = "ios"
        }));
    }

    [Fact]
    public async Task NewerSchemaVersion_IsRefused_WithoutChanges()
    {
        using var database = new TempDatabase();
        await using (var store = database.CreateStatisticsStore())
        {
            await store.GetSessionHistoryAsync();
        }

        var latest = SqliteProfileStoreMigrations.All.Count;
        database.Execute($"PRAGMA user_version = {latest + 1};");

        await using var newer = database.CreateStatisticsStore();
        var error = await Assert.ThrowsAsync<ProfileStoreVersionException>(() => newer.GetSessionHistoryAsync());
        Assert.Equal(latest + 1, error.DatabaseVersion);
        Assert.Equal(latest, error.SupportedVersion);
        Assert.Equal(latest + 1, database.UserVersion());
    }
}
