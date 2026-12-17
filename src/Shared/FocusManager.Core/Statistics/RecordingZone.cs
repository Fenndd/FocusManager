namespace FocusManager.Core.Statistics;

/// <summary>Device zone at recording time. The offset is a portable fallback when the identifier is unavailable.</summary>
public sealed record RecordingZone
{
    public RecordingZone(string id, int offsetMinutes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfLessThan(offsetMinutes, -14 * 60);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offsetMinutes, 14 * 60);
        Id = id;
        OffsetMinutes = offsetMinutes;
    }

    public string Id { get; }

    public int OffsetMinutes { get; }

    public static RecordingZone At(TimeZoneInfo zone, DateTimeOffset instant) =>
        new(zone.Id, (int)zone.GetUtcOffset(instant).TotalMinutes);

    // Usage records already have a local date but no timestamp. Noon avoids ordinary DST gaps at midnight.
    public static RecordingZone OnDate(TimeZoneInfo zone, DateOnly day) =>
        new(zone.Id, (int)zone.GetUtcOffset(day.ToDateTime(new TimeOnly(12, 0))).TotalMinutes);

    public TimeZoneInfo Resolve(DateTimeOffset recordedAt)
    {
        var offset = TimeSpan.FromMinutes(OffsetMinutes);
        if (TimeZoneInfo.TryFindSystemTimeZoneById(Id, out var zone) && zone.GetUtcOffset(recordedAt) == offset)
        {
            return zone;
        }

        return TimeZoneInfo.CreateCustomTimeZone("recorded-offset", offset, "Recorded offset", "Recorded offset");
    }
}
