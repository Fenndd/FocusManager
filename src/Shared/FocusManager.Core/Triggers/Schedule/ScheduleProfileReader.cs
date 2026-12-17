using System.Globalization;
using System.Text.Json;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles;

namespace FocusManager.Core.Triggers.Schedule;

/// <summary>Maps current profile schedule windows to device-local evaluator input.</summary>
public static class ScheduleProfileReader
{
    private static readonly Dictionary<string, DayOfWeek> Days = new(StringComparer.Ordinal)
    {
        ["mon"] = DayOfWeek.Monday, ["tue"] = DayOfWeek.Tuesday, ["wed"] = DayOfWeek.Wednesday,
        ["thu"] = DayOfWeek.Thursday, ["fri"] = DayOfWeek.Friday, ["sat"] = DayOfWeek.Saturday,
        ["sun"] = DayOfWeek.Sunday
    };

    public static IReadOnlyList<ScheduleWindow> Read(StoredProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var validated = ProfileDocumentMapper.FromJson(profile.DocumentJson);
        if (validated.ProfileId != profile.ProfileId || validated.SchemaVersion != profile.SchemaVersion)
        {
            throw Invalid("stored profile identity/version does not match the document");
        }
        if (validated.Deleted) return [];

        using var document = JsonDocument.Parse(validated.DocumentJson);
        return ReadTriggers(document.RootElement.GetProperty("triggers"));
    }

    internal static IReadOnlyList<ScheduleWindow> ReadTriggers(JsonElement triggers)
    {
        if (!triggers.TryGetProperty("schedules", out var schedules)) return [];
        if (schedules.ValueKind != JsonValueKind.Array) throw Invalid("schedules must be an array");

        var windows = new List<ScheduleWindow>();
        foreach (var schedule in schedules.EnumerateArray())
        {
            if (schedule.ValueKind != JsonValueKind.Object || schedule.EnumerateObject().Any(property =>
                property.Name is not ("id" or "enabled" or "daysOfWeek" or "startTime" or "endTime" or "allDay")))
                throw Invalid("unexpected schedule field or shape (timeZone is not allowed)");

            var id = StringField(schedule, "id");
            if (id.Length is < 1 or > 128) throw Invalid("schedule id length");
            var allDay = BooleanField(schedule, "allDay");
            var enabled = BooleanField(schedule, "enabled");
            var start = TimeField(schedule, "startTime");
            var end = TimeField(schedule, "endTime");
            if (!allDay && start == end) throw Invalid("equal endpoints require allDay: true");

            if (!schedule.TryGetProperty("daysOfWeek", out var days) || days.ValueKind != JsonValueKind.Array
                || days.GetArrayLength() == 0)
                throw Invalid("schedule needs at least one weekday");

            var weekdays = new List<DayOfWeek>();
            foreach (var day in days.EnumerateArray())
            {
                if (day.ValueKind != JsonValueKind.String || !Days.TryGetValue(day.GetString()!, out var weekday)
                    || weekdays.Contains(weekday))
                    throw Invalid("invalid or repeated schedule weekday");
                weekdays.Add(weekday);
            }

            windows.Add(new ScheduleWindow(id, enabled, weekdays, start, end, allDay));
        }

        return windows;
    }

    private static TimeOnly TimeField(JsonElement parent, string field)
    {
        var text = StringField(parent, field);
        if (text.Length == 5 && text[2] == ':' && char.IsAsciiDigit(text[0]) && char.IsAsciiDigit(text[1])
            && char.IsAsciiDigit(text[3]) && char.IsAsciiDigit(text[4])
            && TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return time;
        throw Invalid("schedule endpoints must be ASCII HH:mm values");
    }

    private static bool BooleanField(JsonElement parent, string property) =>
        parent.TryGetProperty(property, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean() : throw Invalid($"{property} must be a boolean");

    private static string StringField(JsonElement parent, string property) =>
        parent.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()! : throw Invalid($"{property} must be a string");

    private static ProfileDocumentException Invalid(string explanation) => new($"Invalid schedule: {explanation}.");
}
