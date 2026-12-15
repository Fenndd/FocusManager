namespace FocusManager.Core.Protection.Emergency;

/// <summary>
/// Resolves the device local calendar date from a UTC wall-clock reading (C9).
/// Platform adapters supply the host's local time zone without shared code calling OS APIs.
/// </summary>
public interface IDeviceCalendar
{
    DateOnly GetLocalDate(DateTimeOffset wallClockUtc);
}

/// <summary>Device calendar using a fixed UTC offset.</summary>
public sealed class FixedOffsetDeviceCalendar : IDeviceCalendar
{
    private readonly TimeSpan _offset;

    public FixedOffsetDeviceCalendar(TimeSpan offset)
    {
        if (offset < TimeSpan.FromHours(-14) || offset > TimeSpan.FromHours(14))
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "UTC offset must be within -14:00 to +14:00.");
        }

        _offset = offset;
    }

    public static FixedOffsetDeviceCalendar Utc { get; } = new(TimeSpan.Zero);

    public DateOnly GetLocalDate(DateTimeOffset wallClockUtc) =>
        DateOnly.FromDateTime(wallClockUtc.ToOffset(_offset).DateTime);
}

/// <summary>Device calendar backed by a supplied <see cref="TimeZoneInfo"/>.</summary>
public sealed class TimeZoneDeviceCalendar : IDeviceCalendar
{
    private readonly TimeZoneInfo _timeZone;

    public TimeZoneDeviceCalendar(TimeZoneInfo timeZone)
    {
        _timeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
    }

    public DateOnly GetLocalDate(DateTimeOffset wallClockUtc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(wallClockUtc, _timeZone).DateTime);
}
