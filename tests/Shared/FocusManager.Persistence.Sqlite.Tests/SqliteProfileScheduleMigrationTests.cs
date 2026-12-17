using System.Text.Json.Nodes;
using FocusManager.Core.Triggers.Schedule;
using Microsoft.Data.Sqlite;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests;

public sealed class SqliteProfileScheduleMigrationTests
{
    [Fact]
    public async Task VersionTen_ArchivesInertAndOldZoneValues_AndPreservesDeviceWallTime()
    {
        using var database = new TempDatabase();
        await PrepareV10(database);
        Insert(database, "profile", 3, V3("profile", """
            [
              {"id":"enabled","enabled":true,"daysOfWeek":["mon"],"startTime":"09:00","endTime":"10:00","timeZone":"America/New_York"},
              {"id":"inert","enabled":true,"daysOfWeek":["mon"],"startTime":"11:00","endTime":"11:00"},
              {"id":"disabled","enabled":false,"daysOfWeek":["sun"],"startTime":"20:00","endTime":"06:00","timeZone":null}
            ]
            """));
        database.Execute("""
            INSERT INTO active_sessions VALUES('ongoing',1,'profile','manual',638000000000000000,NULL);
            INSERT INTO session_timers VALUES('paused',1,'friction','paused',600000000,100,NULL,0,0,638000000000000000,1,0,0);
            INSERT INTO trigger_target_launch_counts VALUES('fixture','2026-12-14',1,5,2);
            """);
        const string future = """{"schemaVersion":8,"triggers":{}}""";
        const string corrupt = """{"schemaVersion":3,"triggers":{"schedules":"unreadable"}}""";
        Insert(database, "future", 8, future);
        Insert(database, "corrupt", 3, corrupt);

        for (var pass = 0; pass < 2; pass++)
        {
            await using var reopened = database.CreateProfileStore();
            var migrated = Assert.IsType<FocusManager.Core.Models.StoredProfile>(await reopened.GetProfileAsync("profile"));
            Assert.Equal(4, migrated.SchemaVersion);
            Assert.Equal(1, migrated.Revision);
            Assert.DoesNotContain("timeZone", migrated.DocumentJson, StringComparison.Ordinal);

            var windows = ScheduleProfileReader.Read(migrated);
            Assert.Collection(windows, first =>
            {
                Assert.Equal("enabled", first.Id);
                Assert.True(first.Enabled);
                Assert.Equal(new TimeOnly(9, 0), first.Start);
                Assert.Equal(new TimeOnly(10, 0), first.End);
                Assert.False(first.AllDay);
            },
            second =>
            {
                Assert.Equal("disabled", second.Id);
                Assert.False(second.Enabled);
                Assert.Equal(new TimeOnly(20, 0), second.Start);
                Assert.Equal(new TimeOnly(6, 0), second.End);
                Assert.False(second.AllDay);
            });

            var timestamp = new DateTimeOffset(2026, 12, 14, 9, 15, 0, TimeSpan.Zero);
            Assert.NotNull(ScheduleEvaluator.Evaluate(windows, timestamp, TimeZoneInfo.Utc).Current);
            Assert.Equal(3, database.QueryLong("SELECT count(*) FROM profile_schedule_legacy_archive;"));
            Assert.Equal(1, database.QueryLong("SELECT count(*) FROM profile_schedule_legacy_archive WHERE reason='equal-endpoints' AND json_extract(schedule_json,'$.id')='inert' AND json_extract(schedule_json,'$.enabled')=1;"));
            Assert.Equal(1, database.QueryLong("SELECT count(*) FROM profile_schedule_legacy_archive WHERE reason='obsolete-time-zone' AND json_extract(schedule_json,'$.timeZone')='America/New_York';"));
            Assert.Equal(5, database.QueryLong("SELECT launches FROM trigger_target_launch_counts;"));
            Assert.Equal(1, database.QueryLong("SELECT count(*) FROM active_sessions WHERE session_id='ongoing';"));
            Assert.Equal(1, database.QueryLong("SELECT count(*) FROM session_timers WHERE timer_id='paused' AND protection='friction' AND phase='paused' AND consumed_ticks=100;"));
            Assert.Equal(future, ReadRaw(database, "future"));
            Assert.Equal(corrupt, ReadRaw(database, "corrupt"));
            Assert.Equal(11, database.UserVersion());
        }
    }

    [Fact]
    public async Task VersionEleven_ArchiveAndProfileUpdateRollBackAsOne()
    {
        using var database = new TempDatabase();
        await PrepareV10(database);
        var original = V3("profile", """
            [{"id":"inert","enabled":true,"daysOfWeek":["mon"],"startTime":"11:00","endTime":"11:00","timeZone":"UTC"}]
            """);
        Insert(database, "profile", 3, original);
        database.Execute("""
            CREATE TRIGGER fail_schedule_upgrade BEFORE UPDATE ON profiles
            BEGIN
                SELECT RAISE(ABORT, 'fixture failure');
            END;
            """);

        await using (var probe = database.CreateProfileStore())
        {
            await Assert.ThrowsAsync<SqliteException>(() => probe.InitializeAsync());
        }

        Assert.Equal(10, database.UserVersion());
        Assert.Equal(original, ReadRaw(database, "profile"));
        Assert.Equal(0, database.QueryLong("SELECT count(*) FROM sqlite_master WHERE name='profile_schedule_legacy_archive';"));

        database.Execute("DROP TRIGGER fail_schedule_upgrade;");
        await using var retry = database.CreateProfileStore();
        var upgraded = Assert.IsType<FocusManager.Core.Models.StoredProfile>(await retry.GetProfileAsync("profile"));
        Assert.Empty(ScheduleProfileReader.Read(upgraded));
        Assert.Equal(1, database.QueryLong("SELECT count(*) FROM profile_schedule_legacy_archive;"));
        Assert.Equal(11, database.UserVersion());
    }

    private static async Task PrepareV10(TempDatabase database)
    {
        await using var store = database.CreateProfileStore(SqliteProfileStoreMigrations.All.Take(10).ToArray());
        await store.InitializeAsync();
    }

    private static string V3(string id, string schedules)
    {
        var document = JsonNode.Parse(ProfileFixtures.Create(id, "Fixture").DocumentJson)!.AsObject();
        document["schemaVersion"] = 3;
        document["triggers"]!.AsObject()["schedules"] = JsonNode.Parse(schedules);
        return document.ToJsonString();
    }

    private static void Insert(TempDatabase database, string id, int version, string json)
    {
        using var connection = database.OpenRawConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO profiles VALUES($id,$version,'Fixture','allowlist',0,1,0,$json);";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$json", json);
        command.ExecuteNonQuery();
    }

    private static string ReadRaw(TempDatabase database, string id)
    {
        using var connection = database.OpenRawConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT document_json FROM profiles WHERE profile_id=$id;";
        command.Parameters.AddWithValue("$id", id);
        return Assert.IsType<string>(command.ExecuteScalar());
    }
}
