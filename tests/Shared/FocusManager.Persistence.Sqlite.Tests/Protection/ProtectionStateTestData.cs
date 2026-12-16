using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Core.Protection.Levels;
using FocusManager.Persistence.Sqlite.Protection;
using Microsoft.Data.Sqlite;

namespace FocusManager.Persistence.Sqlite.Tests.Protection;

/// <summary>Synthetic fixtures for the protection state store (T098). Every database is a disposable temp file.</summary>
internal static class ProtectionStateTestData
{
    /// <summary>A Monday, so the weekly period starts on it (OB B6).</summary>
    public static readonly DateOnly Monday = new(2026, 12, 14);

    public static SqliteProfileStoreOptions Options(TempDatabase database) => new() { DatabasePath = database.DatabasePath };

    public static SqliteProtectionStateStore Open(TempDatabase database) => new(Options(database));

    public static EmergencyExitConfig DayConfig(int maxUses) =>
        new(Enabled: true, MaxUsesPerPeriod: maxUses, Period: EmergencyExitPeriod.Day, DelayMinutes: 5);

    public static EmergencyExitConfig WeekConfig(int maxUses) =>
        new(Enabled: true, MaxUsesPerPeriod: maxUses, Period: EmergencyExitPeriod.Week, DelayMinutes: 5);

    /// <summary>Four valid configurations, one per protection level; index 3 is strict with a weekly allowance.</summary>
    public static ProtectionConfig Config(int kind) => kind switch
    {
        0 => new ProtectionConfig(ProtectionLevel.Normal),
        1 => new ProtectionConfig(ProtectionLevel.Friction, Friction: new FrictionConfig(30, "I will focus")),
        2 => new ProtectionConfig(
            ProtectionLevel.Password,
            Password: PasswordCodeHasher.Create("123456", iterations: 1_000)),
        3 => new ProtectionConfig(
            ProtectionLevel.Strict,
            Strict: new StrictProtectionConfig(
                new EmergencyExitConfig(Enabled: true, MaxUsesPerPeriod: 2, Period: EmergencyExitPeriod.Week, DelayMinutes: 10),
                UninstallProtectionConsent: true),
            WindowsAccountSwitchRestriction: true),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>Every row of a table in rowid order, with each value and its storage type; a stable text form for comparisons.</summary>
    public static string Dump(TempDatabase database, string table)
    {
        using var connection = database.OpenRawConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT * FROM {table} ORDER BY rowid;";
        using var reader = command.ExecuteReader();

        var lines = new List<string>();
        while (reader.Read())
        {
            var values = new List<string>();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                values.Add(reader.IsDBNull(i) ? $"{reader.GetName(i)}=NULL" : $"{reader.GetName(i)}={reader.GetValue(i)}:{reader.GetValue(i).GetType().Name}");
            }

            lines.Add(string.Join("|", values));
        }

        return string.Join("\n", lines);
    }

    public static string QueryText(TempDatabase database, string sql)
    {
        using var connection = database.OpenRawConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)!;
    }
}
