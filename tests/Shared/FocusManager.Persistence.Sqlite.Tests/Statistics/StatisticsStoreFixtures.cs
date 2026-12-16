using FocusManager.Persistence.Sqlite.Statistics;

namespace FocusManager.Persistence.Sqlite.Tests.Statistics;

/// <summary>A clock that always reads the same instant, so export revision metadata is deterministic.</summary>
internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>Synthetic statistics store settings for the tests (no real device identifiers).</summary>
internal static class StatisticsStoreFixtures
{
    public const string DeviceId = "win-laptop-01";

    public const string Platform = "windows";

    public static readonly DateTimeOffset FixedNow = DateTimeOffset.Parse("2026-12-16T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

    public static SqliteStatisticsStore CreateStatisticsStore(this TempDatabase database, TimeProvider? clock = null)
    {
        return new SqliteStatisticsStore(new SqliteStatisticsStoreOptions
        {
            DatabasePath = database.DatabasePath,
            DeviceId = DeviceId,
            Platform = Platform,
            Clock = clock ?? new FixedClock(FixedNow)
        });
    }

    public static TimeZoneInfo Zone(string id) => TimeZoneInfo.FindSystemTimeZoneById(id);
}
