using System.Text.Json.Nodes;
using FocusManager.Core.Profiles;
using FocusManager.Core.Statistics;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests.Statistics;

public sealed class StatisticsCalendarPersistenceTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 3, 0, 0, TimeSpan.Zero);

    private sealed class DeviceClock(DateTimeOffset now, TimeZoneInfo zone) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => zone;
    }

    private static SessionRecord Session(string id) =>
        new(id, id, Start, Start.AddMinutes(30), 1800, null, SessionOutcome.Completed);

    [Fact]
    public async Task Travel_ReplayedSessionAndAttemptRetainZone_UsagePreservesBothOffsets()
    {
        using var database = new TempDatabase();
        var west = StatisticsStoreFixtures.Zone("America/New_York");
        var east = StatisticsStoreFixtures.Zone("Europe/Bratislava");
        var usage = new UsageRecord(Monday, UsageCategory.App, "app", 50);
        var attempt = new BlockedAttemptRecord("retry", BlockedAttemptCategory.App, "app", Start);
        await using (var first = database.CreateStatisticsStore(new DeviceClock(Start, west)))
        {
            await first.RecordSessionAsync(Session("study"));
            Assert.True(await first.RecordBlockedAttemptAsync(attempt));
            await first.AddUsageAsync(usage);
        }

        await using var reopened = database.CreateStatisticsStore(new DeviceClock(Start, east));
        await reopened.RecordSessionAsync(Session("study"));
        Assert.False(await reopened.RecordBlockedAttemptAsync(attempt));
        await reopened.AddUsageAsync(usage);
        var sunday = await reopened.GetDayAsync(Monday.AddDays(-1), east);
        Assert.Equal(1800, sunday.FocusedSeconds);
        Assert.Equal(RecordingZone.At(west, Start), Assert.Single(sunday.Sessions).Zone);
        Assert.Equal(1, Assert.Single(sunday.BlockedAttempts).Count);
        var monday = await reopened.GetDayAsync(Monday, east);
        Assert.Empty(monday.Sessions);
        Assert.Empty(monday.BlockedAttempts);
        Assert.Equal(100, Assert.Single(monday.Usage).DurationSeconds);
        Assert.Equal(2, database.QueryLong("SELECT count(DISTINCT zone_id) FROM statistics_usage;"));
        Assert.Equal(2, database.QueryLong("SELECT count(DISTINCT offset_minutes) FROM statistics_usage;"));
    }

    [Fact]
    public async Task MidnightRollback_CountsBothPartsOfTheRecordedDay()
    {
        using var database = new TempDatabase();
        var recordedZone = StatisticsStoreFixtures.Zone("America/St_Johns");
        var day = new DateOnly(2009, 11, 1);
        // Historically 00:01 daylight time went back to 23:01 on the prior date.
        var start = new DateTimeOffset(2009, 11, 1, 2, 29, 30, TimeSpan.Zero);
        var end = start.AddSeconds(3660);
        await using var store = database.CreateStatisticsStore(new DeviceClock(end, recordedZone));
        await store.RecordSessionAsync(new SessionRecord("rollback", "study", start, end, 3660, null,
            SessionOutcome.Completed));
        var overlap = start.AddSeconds(60);
        await store.RecordSessionAsync(new SessionRecord("overlap", "work", overlap, overlap.AddMinutes(1), 60, null,
            SessionOutcome.Interrupted)); // Crosses the rollback but cannot add combined focused time.

        var today = await store.GetDayAsync(day, TimeZoneInfo.Utc);
        Assert.Equal(90L, today.FocusedSeconds); // First 60 seconds, then 30 seconds after the second midnight.
        Assert.Equal(1, today.CompletedSessionCount);
        var comparison = await store.GetDayComparisonAsync(day, TimeZoneInfo.Utc);
        Assert.Equal(90L, comparison.Current.FocusedSeconds);
        Assert.Equal(3570L, comparison.Previous.FocusedSeconds);
        var week = await store.GetWeekComparisonAsync(day, TimeZoneInfo.Utc);
        Assert.Equal(3660L, week.Current.FocusedSeconds);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task ProfileRestWeekdays_ChangesAndDeletionDoNotRewriteClosedDays(bool workIsOff, int expected)
    {
        using var database = new TempDatabase();
        async Task SaveAsync(string id, int day, bool off, bool deleted = false)
        {
            await using var profiles = new SqliteProfileStore(new SqliteProfileStoreOptions
            {
                DatabasePath = database.DatabasePath,
                Clock = new DeviceClock(Start.AddDays(day), TimeZoneInfo.Utc)
            });
            var json = JsonNode.Parse(ProfileFixtures.Create(id, id, revision: day + 1, deleted: deleted).DocumentJson)!;
            json["restWeekdays"] = off ? new JsonArray("tue") : new JsonArray();
            await profiles.SaveProfileAsync(ProfileDocumentMapper.FromJson(json.ToJsonString()));
        }

        await SaveAsync("study", 0, true);
        await SaveAsync("work", 0, workIsOff);
        await SaveAsync("unused", 0, false);
        await using (var store = database.CreateStatisticsStore(new DeviceClock(Start, TimeZoneInfo.Utc)))
        {
            await store.RecordSessionAsync(Session("study"));
            await store.RecordSessionAsync(Session("work"));
        }

        await SaveAsync("study", 2, false);
        await SaveAsync("work", 2, false, deleted: true);
        await using var reopened = database.CreateStatisticsStore();
        var progress = await reopened.GetProgressAsync(Monday.AddDays(2), TimeZoneInfo.Utc, new HashSet<DateOnly>());
        Assert.Equal(expected, progress.CurrentStreakDays);
        Assert.Equal(1, progress.BestStreakDays);
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM statistics_rest_history WHERE profile_id='unused';"));
        Assert.Equal(4, database.QueryLong("SELECT count(*) FROM statistics_rest_history;"));
        await reopened.DeleteAllStatisticsAsync();
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM statistics_rest_history;"));
        Assert.Equal(3, database.QueryLong("SELECT count(*) FROM profiles;"));
    }

    private static async Task SaveStudyAsync(TempDatabase database, DeviceClock clock, bool off, bool deleted = false)
    {
        await using var profiles = new SqliteProfileStore(new SqliteProfileStoreOptions
        {
            DatabasePath = database.DatabasePath, Clock = clock
        });
        var json = JsonNode.Parse(ProfileFixtures.Create("study", "Study", deleted: deleted).DocumentJson)!;
        json["restWeekdays"] = off ? new JsonArray("tue") : new JsonArray();
        await profiles.SaveProfileAsync(ProfileDocumentMapper.FromJson(json.ToJsonString()));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RepeatedLocalTuesday_CannotChangeTuesdayAlreadyClosedInTheEast(bool readOnlyTravel, bool retire)
    {
        using var database = new TempDatabase();
        var east = StatisticsStoreFixtures.Zone("Europe/Bratislava");
        var west = StatisticsStoreFixtures.Zone("America/New_York");
        var monday = new DeviceClock(Start.AddHours(12), readOnlyTravel ? west : east);
        var boundary = new DateTimeOffset(2026, 12, 15, 23, 30, 0, TimeSpan.Zero);
        var wednesday = Monday.AddDays(2);
        await SaveStudyAsync(database, monday, off: retire);
        await using (var recorder = database.CreateStatisticsStore(monday))
        {
            await recorder.RecordSessionAsync(Session("study") with
            {
                StartedAtUtc = Start.AddHours(12), EndedAtUtc = Start.AddHours(12.5)
            });
        }

        if (readOnlyTravel)
        {
            await using var reader = database.CreateStatisticsStore(new DeviceClock(boundary, east));
            var before = await reader.GetProgressAsync(wednesday, east, new HashSet<DateOnly>());
            Assert.Equal(retire ? 1 : 0, before.CurrentStreakDays);
            Assert.Equal(1, database.QueryLong("SELECT count(*) FROM statistics_rest_calendar WHERE open_date='2026-12-16';"));
        }

        var repeated = new DeviceClock(boundary.AddMinutes(1), west);
        if (readOnlyTravel)
        {
            await using var live = database.CreateStatisticsStore(repeated);
            var prior = await live.GetProgressAsync(Monday.AddDays(1), west, new HashSet<DateOnly>());
            Assert.Equal(retire ? 1 : 0, prior.CurrentStreakDays);
        }

        await SaveStudyAsync(database, repeated, off: !retire, deleted: retire);
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM statistics_rest_history WHERE effective_date='2026-12-15';"));
        await using var reopened = database.CreateStatisticsStore(repeated);
        if (readOnlyTravel)
        {
            var live = await reopened.GetProgressAsync(Monday.AddDays(1), west, new HashSet<DateOnly>());
            Assert.Equal(retire ? 1 : 0, live.CurrentStreakDays);
        }

        var after = await reopened.GetProgressAsync(wednesday, west, new HashSet<DateOnly>());
        Assert.Equal(retire ? 1 : 0, after.CurrentStreakDays);
        Assert.Equal(1, (await reopened.GetProgressAsync(wednesday, west, new HashSet<DateOnly> { Monday.AddDays(1) })).CurrentStreakDays);
        await reopened.DeleteAllStatisticsAsync();
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM statistics_rest_calendar;"));
    }

    [Fact]
    public async Task DelayedFirstDelivery_DoesNotInventWeekdaysOffBeforeReceipt()
    {
        using var database = new TempDatabase();
        await SaveStudyAsync(database, new DeviceClock(Start.AddDays(2), TimeZoneInfo.Utc), off: true);
        var clock = new DeviceClock(Start.AddDays(3), TimeZoneInfo.Utc);
        await using var recorder = database.CreateStatisticsStore(clock);
        await recorder.RecordSessionAsync(Session("study"));
        Assert.Equal(1, database.QueryLong("SELECT count(*) FROM statistics_rest_history WHERE effective_date='2026-12-17';"));
        var result = await recorder.GetProgressAsync(Monday.AddDays(2), TimeZoneInfo.Utc, new HashSet<DateOnly>());
        Assert.Equal(0, result.CurrentStreakDays);
    }

    [Fact]
    public async Task EmptyOrArbitraryProgressReadsCannotAdvanceTheFloor_AndAnOpenDayRemainsEditable()
    {
        using var database = new TempDatabase();
        var monday = new DeviceClock(Start, TimeZoneInfo.Utc);
        await SaveStudyAsync(database, monday, off: false);
        await using var recorder = database.CreateStatisticsStore(monday);
        await recorder.GetProgressAsync(Monday, TimeZoneInfo.Utc, new HashSet<DateOnly>());
        await recorder.RecordSessionAsync(Session("study"));
        await recorder.GetProgressAsync(Monday.AddYears(10), TimeZoneInfo.Utc, new HashSet<DateOnly>());
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM statistics_rest_calendar;"));
        var tuesday = new DeviceClock(Start.AddDays(1), TimeZoneInfo.Utc);
        await SaveStudyAsync(database, tuesday, off: false);
        await SaveStudyAsync(database, tuesday, off: true);
        var result = await recorder.GetProgressAsync(Monday.AddDays(2), TimeZoneInfo.Utc, new HashSet<DateOnly>());
        Assert.Equal(1, result.CurrentStreakDays);
    }

    [Fact]
    public async Task ClockCorrectionAfterLiveProgress_DoesNotReopenClosedDays()
    {
        using var database = new TempDatabase();
        var monday = new DeviceClock(Start, TimeZoneInfo.Utc);
        await SaveStudyAsync(database, monday, off: false);
        await using (var recorder = database.CreateStatisticsStore(monday))
        {
            await recorder.RecordSessionAsync(Session("study"));
        }

        var future = new DeviceClock(Start.AddDays(10), TimeZoneInfo.Utc);
        await using (var reader = database.CreateStatisticsStore(future))
        {
            await reader.GetProgressAsync(Monday.AddDays(10), TimeZoneInfo.Utc, new HashSet<DateOnly>());
        }

        var corrected = new DeviceClock(Start.AddDays(1), TimeZoneInfo.Utc);
        await using var reopened = database.CreateStatisticsStore(corrected);
        var closed = await reopened.GetProgressAsync(Monday.AddDays(1), TimeZoneInfo.Utc, new HashSet<DateOnly>());
        Assert.Equal(0, closed.CurrentStreakDays);
        var explicitRest = await reopened.GetProgressAsync(Monday.AddDays(1), TimeZoneInfo.Utc, new HashSet<DateOnly> { Monday.AddDays(1) });
        Assert.Equal(1, explicitRest.CurrentStreakDays);
        await SaveStudyAsync(database, corrected, off: true);
        Assert.Equal(1, database.QueryLong("SELECT count(*) FROM statistics_rest_calendar WHERE open_date='2026-12-24';"));
        Assert.Equal(1, database.QueryLong("SELECT count(*) FROM statistics_rest_history WHERE effective_date='2026-12-24' AND rest_mask=4;"));
        var result = await reopened.GetProgressAsync(Monday.AddDays(2), TimeZoneInfo.Utc, new HashSet<DateOnly>());
        Assert.Equal(0, result.CurrentStreakDays);
    }

    [Fact]
    public async Task IncompleteVersionEightUpgrade_RollsBackWithoutCertifyingDamagedLayout()
    {
        using var database = new TempDatabase();
        using (var connection = database.OpenRawConnection())
        using (var transaction = connection.BeginTransaction())
        {
            foreach (var migration in SqliteProfileStoreMigrations.All.Take(8))
            {
                await migration.ApplyAsync(connection, transaction, CancellationToken.None);
            }

            transaction.Commit();
        }

        database.Execute("PRAGMA user_version=8; ALTER TABLE statistics_usage ADD COLUMN zone_id TEXT;");
        await using var store = database.CreateStatisticsStore();
        await Assert.ThrowsAsync<InvalidDataException>(() => store.GetSessionHistoryAsync());
        Assert.Equal(8, database.UserVersion());
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM pragma_table_info('statistics_sessions') WHERE name='zone_id';"));
    }

    [Fact]
    public async Task VersionEight_PreservesAllRecordedValuesAndPinsTheDeviceZoneAcrossReopen()
    {
        using var database = new TempDatabase();
        using (var connection = database.OpenRawConnection())
        using (var transaction = connection.BeginTransaction())
        {
            foreach (var migration in SqliteProfileStoreMigrations.All.Take(8))
            {
                await migration.ApplyAsync(connection, transaction, CancellationToken.None);
            }

            transaction.Commit();
        }

        database.Execute($$"""
            PRAGMA user_version=8;
            INSERT INTO profiles VALUES ('p',2,'p','allowlist',0,1,0,'{"schemaVersion":2,"documentKind":"profile"}');
            INSERT INTO profiles VALUES ('bad',2,'bad','allowlist',0,1,0,'malformed');
            INSERT INTO profiles VALUES ('wrong',2,'wrong','allowlist',0,1,0,'{"schemaVersion":"2","documentKind":"profile"}');
            INSERT INTO statistics_sessions VALUES ('study','p',{{Start.UtcTicks}},{{Start.AddHours(2).UtcTicks}},1800,NULL,'completed');
            INSERT INTO statistics_usage VALUES ('2026-12-14','app','app',400);
            INSERT INTO statistics_blocked_attempts VALUES ('event','app','app',{{Start.UtcTicks}});
            INSERT INTO statistics_state VALUES (1,70,{{Start.UtcTicks}});
            """);
        var local = TimeZoneInfo.Local;
        var zone = RecordingZone.At(local, Start);
        var travelled = StatisticsStoreFixtures.Zone("Pacific/Honolulu");
        for (var pass = 0; pass < 2; pass++)
        {
            await using var reopened = database.CreateStatisticsStore(new DeviceClock(Start, travelled));
            var record = Assert.Single(await reopened.GetSessionHistoryAsync());
            Assert.Equal(zone, record.Zone);
            Assert.Equal(Start.AddHours(2), record.EndedAtUtc);
            Assert.Equal(1800, record.ActualDurationSeconds);
            var events = await reopened.GetDayAsync(DeviceCalendar.LocalDate(Start, local), travelled);
            Assert.Single(events.BlockedAttempts);
            var completion = await reopened.GetDayAsync(DeviceCalendar.LocalDate(Start.AddMinutes(30), local), travelled);
            Assert.Equal(1, completion.CompletedSessionCount);
            Assert.Equal(400, Assert.Single((await reopened.GetDayAsync(Monday, travelled)).Usage).DurationSeconds);
            Assert.Equal(70, database.QueryLong("SELECT write_revision FROM statistics_state;"));
            Assert.Equal(1, database.QueryLong("SELECT count(*) FROM profiles WHERE profile_id='p' AND document_schema_version=3 AND json_extract(document_json,'$.restWeekdays')='[]';"));
            Assert.Equal(2, database.QueryLong("SELECT count(*) FROM profiles WHERE document_schema_version=2;"));
            Assert.Equal(SqliteProfileStoreMigrations.All.Count, database.UserVersion());
        }
    }
}
