namespace FocusManager.Core.Triggers.Schedule;

/// <summary>
/// One weekly schedule window of a profile (TRG-002). Times are wall-clock times in the device time zone
/// (C3). A window belongs to the day it starts on; when <see cref="End"/> is earlier than
/// <see cref="Start"/> it runs into the next day (C3.1).
/// </summary>
/// <param name="Id">The schedule trigger identifier.</param>
/// <param name="Enabled">A disabled window contributes nothing.</param>
/// <param name="Days">The days on which the window starts.</param>
/// <param name="Start">Local start time.</param>
/// <param name="End">Local end time.</param>
/// <param name="AllDay">
/// The explicit all-day option (C3.1): the whole local day, ignoring <paramref name="Start"/> and
/// <paramref name="End"/>. Equal start and end without this option describe no window.
/// </param>
public sealed record ScheduleWindow(
    string Id,
    bool Enabled,
    IReadOnlyCollection<DayOfWeek> Days,
    TimeOnly Start,
    TimeOnly End,
    bool AllDay = false)
{
    /// <summary>Whether the window can ever be open.</summary>
    public bool IsUsable => Enabled && Days.Count > 0 && (AllDay || Start != End);
}

/// <summary>
/// A continuous period in which a profile's schedules ask for the profile to be active: all enabled windows
/// that overlap or touch are united (C3.1).
/// </summary>
/// <param name="Key">
/// Identifies the occurrence: its start instant in UTC, or <c>continuous</c> for a schedule that never closes.
/// The key does not change while the occurrence lasts.
/// </param>
/// <param name="StartUtc">The instant the occurrence opens (the earliest instant its start time is reached).</param>
/// <param name="EndUtc">The instant it closes, or <see langword="null"/> when it never closes.</param>
/// <param name="WindowIds">The windows that contribute, ordered.</param>
public sealed record ScheduleOccurrence(string Key, DateTimeOffset StartUtc, DateTimeOffset? EndUtc, IReadOnlyList<string> WindowIds)
{
    public const string ContinuousKey = "continuous";

    public bool IsContinuous => EndUtc is null;
}

/// <summary>The schedule state at one instant.</summary>
/// <param name="Current">The occurrence that is open at the instant, if any.</param>
/// <param name="NextStartUtc">The start of the next occurrence after the instant, if one is known.</param>
/// <param name="NextTransitionUtc">The next instant at which the open or closed state changes, if any.</param>
public sealed record ScheduleSnapshot(ScheduleOccurrence? Current, DateTimeOffset? NextStartUtc, DateTimeOffset? NextTransitionUtc);
