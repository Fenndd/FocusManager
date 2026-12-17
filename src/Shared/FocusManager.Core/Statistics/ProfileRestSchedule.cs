using System.Text.Json;

namespace FocusManager.Core.Statistics;

/// <summary>Device-local history of a profile's weekdays off. Null mask denotes a deleted profile.</summary>
public sealed record ProfileRestSchedule(string ProfileId, DateOnly EffectiveDate, int? WeekdayMask)
{
    public static int ReadMask(JsonElement weekdays)
    {
        if (weekdays.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("restWeekdays must be an array.");
        }

        var mask = 0;
        foreach (var value in weekdays.EnumerateArray())
        {
            var day = (value.ValueKind == JsonValueKind.String ? value.GetString() : null) switch
            {
                "mon" => DayOfWeek.Monday,
                "tue" => DayOfWeek.Tuesday,
                "wed" => DayOfWeek.Wednesday,
                "thu" => DayOfWeek.Thursday,
                "fri" => DayOfWeek.Friday,
                "sat" => DayOfWeek.Saturday,
                "sun" => DayOfWeek.Sunday,
                _ => throw new FormatException("Unknown rest weekday.")
            };
            var bit = 1 << (int)day;
            if ((mask & bit) != 0)
            {
                throw new FormatException("Duplicate rest weekday.");
            }

            mask |= bit;
        }

        return mask;
    }
}
