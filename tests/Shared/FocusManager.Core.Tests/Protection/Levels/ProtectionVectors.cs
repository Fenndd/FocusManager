using System.Text.Json;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Tests.Profiles;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Levels;

/// <summary>Loads <c>test-vectors/protection-policy.json</c> (T096) and reads its shared value shapes.</summary>
internal static class ProtectionVectors
{
    public const string Suite = "protection-policy";

    private static readonly Lazy<JsonElement> RootElement =
        new(() => VectorFile.Load(VectorFile.DefaultPath("protection-policy.json"), Suite));

    public static JsonElement Root => RootElement.Value;

    public static IEnumerable<JsonElement> Group(string name) => Root.GetProperty(name).EnumerateArray();

    public static JsonElement Case(string group, string id) =>
        Group(group).Single(x => x.GetProperty("id").GetString() == id);

    public static List<string> IdList(string group) => Group(group).Select(x => x.GetProperty("id").GetString()!).ToList();

    public static TheoryData<string> Ids(string group)
    {
        var data = new TheoryData<string>();
        foreach (var vector in Group(group))
        {
            data.Add(vector.GetProperty("id").GetString()!);
        }

        return data;
    }

    /// <summary>Parses an enum name written in camel case; an unknown name fails instead of being skipped.</summary>
    public static T Enum<T>(string name) where T : struct, System.Enum
    {
        if (!System.Enum.TryParse<T>(name, ignoreCase: true, out var value) || !System.Enum.IsDefined(value))
        {
            throw new InvalidDataException($"Unknown {typeof(T).Name} value '{name}' in the vector file.");
        }

        return value;
    }

    public static T Enum<T>(JsonElement parent, string property) where T : struct, System.Enum =>
        Enum<T>(parent.GetProperty(property).GetString()!);

    public static ProtectionDecision ReadDecision(JsonElement expected) => new(
        Enum<ProtectionDecisionKind>(expected, "kind"),
        Enum<RequiredCheck>(expected, "check"),
        Enum<DenialReason>(expected, "reason"));

    public static ProtectionConfig ReadConfig(JsonElement json)
    {
        FrictionConfig? friction = null;
        PasswordProtectionConfig? password = null;
        StrictProtectionConfig? strict = null;

        if (json.TryGetProperty("friction", out var f))
        {
            friction = new FrictionConfig(
                f.GetProperty("waitSeconds").GetInt32(),
                f.TryGetProperty("requiredPhrase", out var phrase) && phrase.ValueKind == JsonValueKind.String ? phrase.GetString() : null);
        }

        if (json.TryGetProperty("password", out var p))
        {
            password = ReadStored(p);
        }

        if (json.TryGetProperty("strict", out var s))
        {
            var e = s.GetProperty("emergencyExit");
            strict = new StrictProtectionConfig(
                new EmergencyExitConfig(
                    e.GetProperty("enabled").GetBoolean(),
                    e.GetProperty("maxUsesPerPeriod").GetInt32(),
                    Enum<EmergencyExitPeriod>(e, "period"),
                    e.GetProperty("delayMinutes").GetInt32()),
                s.GetProperty("uninstallProtectionConsent").GetBoolean(),
                s.GetProperty("blockSystemSettings").GetBoolean());
        }

        return new ProtectionConfig(
            Enum<ProtectionLevel>(json, "level"),
            friction,
            password,
            strict,
            json.TryGetProperty("windowsAccountSwitchRestriction", out var a) && a.GetBoolean());
    }

    public static PasswordProtectionConfig ReadStored(JsonElement json) => new(
        json.GetProperty("codeHash").GetString()!,
        json.GetProperty("hashAlgorithm").GetString()!,
        json.GetProperty("salt").GetString()!);
}
