using System.Globalization;
using FocusManager.Core.Triggers.Limits;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Triggers.Limits;

public sealed partial class SqliteTriggerLimitLedgerStore
{
    private static TargetUsageRead ReadUsageRows(SqliteConnection connection, SqliteTransaction transaction,
        LimitTarget target, DateOnly? date, string? boot, long start, long end)
    {
        const string select = """
            SELECT device_date, boot_id, start_ticks, end_ticks, state_version FROM trigger_target_usage
            WHERE kind = $kind AND target_id = $id AND
            """;
        using var command = CreateCommand(connection, transaction, select + (date is null
            ? " boot_id = $boot AND start_ticks <= $end AND end_ticks >= $start ORDER BY start_ticks;"
            : " device_date = $date ORDER BY boot_id, start_ticks;"));
        BindTarget(command, target);
        if (date is { } day)
        {
            command.Parameters.AddWithValue("$date", DateText(day));
        }
        else
        {
            command.Parameters.AddWithValue("$boot", boot!);
            command.Parameters.AddWithValue("$start", start);
            command.Parameters.AddWithValue("$end", end);
        }

        using var reader = command.ExecuteReader();
        var rows = new List<TargetUsageSpan>();
        while (reader.Read())
        {
            var status = TargetVersion(reader, 4);
            if (status != LimitRowStatus.Valid)
            {
                return new TargetUsageRead(status, []);
            }

            if (!ReadDate(reader, 0, out var storedDay) || reader.GetFieldType(1) != typeof(string)
                || reader.GetFieldType(2) != typeof(long) || reader.GetFieldType(3) != typeof(long))
            {
                return new TargetUsageRead(LimitRowStatus.Corrupt, []);
            }

            var span = new TargetUsageSpan(storedDay, reader.GetString(1), reader.GetInt64(2), reader.GetInt64(3));
            if (!span.IsValid || (rows.LastOrDefault() is { } previous && previous.BootId == span.BootId
                && previous.EndTicks > span.StartTicks))
            {
                return new TargetUsageRead(LimitRowStatus.Corrupt, []);
            }

            rows.Add(span);
        }

        return rows.Count == 0 ? TargetUsageRead.Missing : new TargetUsageRead(LimitRowStatus.Valid, rows);
    }

    private static void WriteUsageRows(SqliteConnection connection, SqliteTransaction transaction,
        LimitTarget target, IReadOnlyList<TargetUsageSpan> before, IReadOnlyList<TargetUsageSpan> after)
    {
        foreach (var removed in before.Except(after))
        {
            using var command = CreateCommand(connection, transaction, """
                DELETE FROM trigger_target_usage WHERE kind = $kind AND target_id = $id AND device_date = $date
                AND boot_id = $boot AND start_ticks = $start AND end_ticks = $end AND state_version = $version;
                """);
            BindSpan(command, target, removed);
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("The usage history changed or is unreadable.");
            }
        }

        foreach (var added in after.Except(before))
        {
            if (!added.IsValid)
            {
                throw new ArgumentException("Invalid usage span.", nameof(after));
            }

            using var command = CreateCommand(connection, transaction, """
                INSERT INTO trigger_target_usage(kind,target_id,device_date,boot_id,start_ticks,end_ticks,state_version)
                VALUES ($kind,$id,$date,$boot,$start,$end,$version);
                """);
            BindSpan(command, target, added);
            command.ExecuteNonQuery();
        }
    }

    private static TargetLaunchRead ReadLaunchCounts(SqliteConnection connection, SqliteTransaction transaction,
        LimitTarget target, DateOnly date)
    {
        RequireApp(target);
        using var command = CreateCommand(connection, transaction, """
            SELECT state_version, launches, denied FROM trigger_target_launch_counts
            WHERE target_id = $id AND device_date = $date;
            """);
        command.Parameters.AddWithValue("$id", target.Id);
        command.Parameters.AddWithValue("$date", DateText(date));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return TargetLaunchRead.Missing;
        }

        var status = TargetVersion(reader, 0);
        if (status != LimitRowStatus.Valid)
        {
            return new TargetLaunchRead(status, TargetLaunchCounts.Empty);
        }

        if (reader.GetFieldType(1) != typeof(long) || reader.GetFieldType(2) != typeof(long)
            || reader.GetInt64(1) < 0 || reader.GetInt64(2) < 0)
        {
            return new TargetLaunchRead(LimitRowStatus.Corrupt, TargetLaunchCounts.Empty);
        }

        return new TargetLaunchRead(LimitRowStatus.Valid, new TargetLaunchCounts(reader.GetInt64(1), reader.GetInt64(2)));
    }

    private static void WriteLaunchCounts(SqliteConnection connection, SqliteTransaction transaction,
        LimitTarget target, DateOnly date, TargetLaunchCounts counts)
    {
        RequireApp(target);
        ArgumentOutOfRangeException.ThrowIfNegative(counts.Launches);
        ArgumentOutOfRangeException.ThrowIfNegative(counts.DeniedAttempts);
        using var command = CreateCommand(connection, transaction, """
            INSERT INTO trigger_target_launch_counts(target_id,device_date,state_version,launches,denied)
            VALUES ($id,$date,$version,$launches,$denied) ON CONFLICT(target_id,device_date) DO UPDATE SET
            launches=excluded.launches, denied=excluded.denied;
            """);
        command.Parameters.AddWithValue("$id", target.Id);
        command.Parameters.AddWithValue("$date", DateText(date));
        command.Parameters.AddWithValue("$version", RowVersion);
        command.Parameters.AddWithValue("$launches", counts.Launches);
        command.Parameters.AddWithValue("$denied", counts.DeniedAttempts);
        command.ExecuteNonQuery();
    }

    private static LaunchReceiptRead ReadReceipt(SqliteConnection connection, SqliteTransaction transaction, Guid eventId)
    {
        using var command = CreateCommand(connection, transaction, """
            SELECT target_id,device_date,state_version,outcome FROM trigger_launch_receipts WHERE event_id=$id;
            """);
        command.Parameters.AddWithValue("$id", eventId.ToString("N"));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return LaunchReceiptRead.Missing;
        }

        var status = TargetVersion(reader, 2);
        if (status != LimitRowStatus.Valid)
        {
            return new LaunchReceiptRead(status, null);
        }

        if (!ReadDate(reader, 1, out var day) || reader.GetFieldType(0) != typeof(string)
            || reader.GetFieldType(3) != typeof(string))
        {
            return new LaunchReceiptRead(LimitRowStatus.Corrupt, null);
        }

        var target = LimitTarget.App(reader.GetString(0));
        var outcome = reader.GetString(3) switch
        {
            "counted" => LaunchOutcome.Counted,
            "denied" => LaunchOutcome.Denied,
            _ => LaunchOutcome.Unavailable
        };
        return target.IsValid && outcome != LaunchOutcome.Unavailable
            ? new LaunchReceiptRead(LimitRowStatus.Valid, new LaunchReceipt(eventId, target, day, outcome))
            : new LaunchReceiptRead(LimitRowStatus.Corrupt, null);
    }

    private static void WriteReceipt(SqliteConnection connection, SqliteTransaction transaction, LaunchReceipt receipt)
    {
        RequireApp(receipt.Target);
        if (receipt.EventId == Guid.Empty || receipt.Outcome is not (LaunchOutcome.Counted or LaunchOutcome.Denied))
        {
            throw new ArgumentException("Invalid launch receipt.", nameof(receipt));
        }

        using var command = CreateCommand(connection, transaction, """
            INSERT INTO trigger_launch_receipts(event_id,target_id,device_date,state_version,outcome)
            VALUES ($event,$id,$date,$version,$outcome);
            """);
        command.Parameters.AddWithValue("$event", receipt.EventId.ToString("N"));
        command.Parameters.AddWithValue("$id", receipt.Target.Id);
        command.Parameters.AddWithValue("$date", DateText(receipt.DeviceDate));
        command.Parameters.AddWithValue("$version", RowVersion);
        command.Parameters.AddWithValue("$outcome", receipt.Outcome == LaunchOutcome.Denied ? "denied" : "counted");
        command.ExecuteNonQuery();
    }

    private static LegacyLaunchRead ReadAttributedLegacyLaunches(SqliteConnection connection, SqliteTransaction transaction,
        LimitTarget target, DateOnly date)
    {
        RequireApp(target);
        using var command = CreateCommand(connection, transaction, """
            SELECT a.limit_id,
                (SELECT count(*) FROM trigger_limit_anchors peers WHERE peers.limit_id = a.limit_id)
            FROM trigger_limit_anchors a WHERE a.target_id = $id AND EXISTS (
                SELECT 1 FROM trigger_limit_counters c WHERE c.limit_id=a.limit_id AND c.device_date=$date
                AND c.counter IN ('launches','denied_attempts'));
            """);
        command.Parameters.AddWithValue("$id", target.Id);
        command.Parameters.AddWithValue("$date", DateText(date));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                if (reader.GetFieldType(0) != typeof(string) || reader.GetInt64(1) != 1)
                {
                    return LegacyLaunchRead.Missing with { Status = LimitRowStatus.Corrupt };
                }

                ids.Add(reader.GetString(0));
            }
        }

        if (ids.Count == 0)
        {
            return LegacyLaunchRead.Missing;
        }

        // Two old policies can have counted the same open, or different opens. An opaque aggregate
        // does not establish either; do not sum it or pretend that max is exact.
        if (ids.Count != 1)
        {
            return LegacyLaunchRead.Missing with { Status = LimitRowStatus.Corrupt };
        }

        var limit = ids.Single();
        var anchor = ReadAnchorRow(connection, transaction, limit, target.Id);
        var launches = ReadCounterRow(connection, transaction, new LimitCounterKey(limit, date, LimitCounter.Launches));
        var denied = ReadCounterRow(connection, transaction, new LimitCounterKey(limit, date, LimitCounter.DeniedAttempts));
        var invalid = new[] { anchor.Status, launches.Status, denied.Status }
            .Where(s => s is not (LimitRowStatus.Valid or LimitRowStatus.Missing)).ToArray();
        return invalid.Length == 0
            ? new LegacyLaunchRead(LimitRowStatus.Valid, new TargetLaunchCounts(launches.Value, denied.Value), ids)
            : LegacyLaunchRead.Missing with { Status = invalid.Contains(LimitRowStatus.UnsupportedVersion)
                ? LimitRowStatus.UnsupportedVersion : LimitRowStatus.Corrupt };
    }

    private static LimitRowStatus TargetVersion(SqliteDataReader reader, int ordinal)
    {
        if (reader.GetFieldType(ordinal) != typeof(long))
        {
            return LimitRowStatus.Corrupt;
        }

        return reader.GetInt64(ordinal) switch
        {
            > RowVersion => LimitRowStatus.UnsupportedVersion,
            RowVersion => LimitRowStatus.Valid,
            _ => LimitRowStatus.Corrupt
        };
    }

    private static bool ReadDate(SqliteDataReader reader, int ordinal, out DateOnly date)
    {
        date = default;
        return reader.GetFieldType(ordinal) == typeof(string)
            && DateOnly.TryParseExact(reader.GetString(ordinal), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static void RequireApp(LimitTarget target)
    {
        if (!target.IsValid || target.Kind != LimitTargetKind.App)
        {
            throw new ArgumentException("An application target is required.", nameof(target));
        }
    }

    private static void BindTarget(SqliteCommand command, LimitTarget target)
    {
        if (!target.IsValid)
        {
            throw new ArgumentException("Invalid usage target.", nameof(target));
        }

        command.Parameters.AddWithValue("$kind", target.Kind == LimitTargetKind.App ? "app" : "website");
        command.Parameters.AddWithValue("$id", target.Id);
    }

    private static void BindSpan(SqliteCommand command, LimitTarget target, TargetUsageSpan span)
    {
        BindTarget(command, target);
        command.Parameters.AddWithValue("$date", DateText(span.DeviceDate));
        command.Parameters.AddWithValue("$boot", span.BootId);
        command.Parameters.AddWithValue("$start", span.StartTicks);
        command.Parameters.AddWithValue("$end", span.EndTicks);
        command.Parameters.AddWithValue("$version", RowVersion);
    }
}
