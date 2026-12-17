using System.Globalization;
using System.Text.Json;
using FocusManager.Core.Statistics;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Statistics;

/// <summary>Local weekday snapshots. A profile starts affecting progress only with its first session.</summary>
internal static class SqliteRestHistory
{
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>Remember only the latest day actually observed on this device, not arbitrary as-of queries.</summary>
    public static async Task<DateOnly?> ObserveAsync(
        SqliteConnection connection, SqliteTransaction transaction, DateOnly today, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO statistics_rest_calendar(id, open_date)
            SELECT 1, $today WHERE EXISTS (SELECT 1 FROM statistics_sessions)
            ON CONFLICT(id) DO UPDATE SET open_date = excluded.open_date
            WHERE open_date < excluded.open_date;
            """;
        command.Parameters.AddWithValue("$today", today.ToString(DateFormat, CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(token);
        return await ReadFloorAsync(connection, transaction, token);
    }

    private static async Task<DateOnly?> ReadFloorAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken token)
    {
        await using var calendar = connection.CreateCommand();
        calendar.Transaction = transaction;
        calendar.CommandText = "SELECT open_date FROM statistics_rest_calendar WHERE id = 1;";
        return await calendar.ExecuteScalarAsync(token) is string saved
            ? DateOnly.ParseExact(saved, DateFormat, CultureInfo.InvariantCulture)
            : null;
    }

    public static async Task CaptureFirstSessionAsync(
        SqliteConnection connection, SqliteTransaction transaction, string profileId, TimeProvider clock, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT CASE WHEN deleted = 1 THEN 'deleted' WHEN json_valid(document_json) THEN
                CASE WHEN json_type(document_json, '$.restWeekdays') = 'array'
                     THEN json_extract(document_json, '$.restWeekdays') END END
            FROM profiles WHERE profile_id = $id
                AND NOT EXISTS (SELECT 1 FROM statistics_sessions WHERE profile_id = $id);
            """;
        command.Parameters.AddWithValue("$id", profileId);
        if (await command.ExecuteScalarAsync(token) is not string value)
        {
            return;
        }

        int? mask = null;
        if (value != "deleted")
        {
            using var weekdays = JsonDocument.Parse(value);
            try
            {
                mask = ProfileRestSchedule.ReadMask(weekdays.RootElement);
            }
            catch (FormatException)
            {
                // A damaged schedule must not lose a session or invent rest-day credit.
                return;
            }
        }

        await WriteAsync(connection, transaction, profileId, clock, mask, firstSession: true, token);
    }

    /// <summary>Share the profile save transaction. Do not retain schedule data for unused profiles.</summary>
    public static async Task WriteAsync(
        SqliteConnection connection, SqliteTransaction transaction, string profileId,
        TimeProvider clock, int? mask, bool firstSession, CancellationToken token)
    {
        // A delayed first delivery is evidence of the current rule only, not the rule at completion.
        var now = clock.GetUtcNow();
        var local = clock.LocalTimeZone;
        var zone = RecordingZone.At(local, now);
        var day = DeviceCalendar.LocalDate(now, local);
        if (await ReadFloorAsync(connection, transaction, token) is { } observed && day < observed)
        {
            day = observed;
        }

        await using (var prior = connection.CreateCommand())
        {
            prior.Transaction = transaction;
            prior.CommandText = """
                SELECT effective_date, recorded_at_utc_ticks, zone_id, offset_minutes
                FROM statistics_rest_history WHERE profile_id = $id ORDER BY effective_date DESC LIMIT 1;
                """;
            prior.Parameters.AddWithValue("$id", profileId);
            await using var reader = await prior.ExecuteReaderAsync(token);
            if (await reader.ReadAsync(token))
            {
                // A westward zone change may repeat a day that already ended in the previous calendar.
                var previous = DateOnly.ParseExact(reader.GetString(0), DateFormat, CultureInfo.InvariantCulture);
                var captured = new DateTimeOffset(reader.GetInt64(1), TimeSpan.Zero);
                var priorZone = new RecordingZone(reader.GetString(2), reader.GetInt32(3)).Resolve(captured);
                var priorToday = DeviceCalendar.LocalDate(now, priorZone);
                if (day < previous) day = previous;
                if (day < priorToday) day = priorToday;
            }
        }

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO statistics_rest_history(profile_id, effective_date, rest_mask, recorded_at_utc_ticks, zone_id, offset_minutes)
            SELECT $id, $day, $mask, $now, $zone, $offset
            WHERE $first OR EXISTS (SELECT 1 FROM statistics_sessions WHERE profile_id = $id)
            ON CONFLICT(profile_id, effective_date) DO UPDATE SET rest_mask = excluded.rest_mask,
                recorded_at_utc_ticks = excluded.recorded_at_utc_ticks, zone_id = excluded.zone_id,
                offset_minutes = excluded.offset_minutes;
            """;
        command.Parameters.AddWithValue("$id", profileId);
        command.Parameters.AddWithValue("$day", day.ToString(DateFormat, CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$mask", (object?)mask ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", now.UtcTicks);
        command.Parameters.AddWithValue("$zone", zone.Id);
        command.Parameters.AddWithValue("$offset", zone.OffsetMinutes);
        command.Parameters.AddWithValue("$first", firstSession);
        await command.ExecuteNonQueryAsync(token);
    }

    public static async Task<List<ProfileRestSchedule>> ReadAsync(
        SqliteConnection connection, SqliteTransaction transaction, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT profile_id, effective_date, rest_mask FROM statistics_rest_history;";
        var history = new List<ProfileRestSchedule>();
        await using var reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token))
        {
            history.Add(new ProfileRestSchedule(reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), DateFormat, CultureInfo.InvariantCulture),
                reader.IsDBNull(2) ? null : reader.GetInt32(2)));
        }

        return history;
    }
}
