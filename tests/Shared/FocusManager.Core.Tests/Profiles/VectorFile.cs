using System.Text.Json;

namespace FocusManager.Core.Tests.Profiles;

/// <summary>Loads a profile vector file and rejects an unsupported one instead of skipping it.</summary>
internal static class VectorFile
{
    public const int SupportedVersion = 1;

    public static string DefaultPath(string fileName) => Path.Combine(AppContext.BaseDirectory, "test-vectors", fileName);

    /// <exception cref="FileNotFoundException">The file is missing.</exception>
    /// <exception cref="InvalidDataException">The version, suite or shape is not the supported one.</exception>
    public static JsonElement Load(string path, string suite)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Vector file '{path}' is missing.", path);
        }

        return Parse(File.ReadAllText(path), suite);
    }

    public static JsonElement Parse(string json, string suite)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement.Clone();
        if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || version.GetInt32() != SupportedVersion)
        {
            throw new InvalidDataException($"Vector suite '{suite}' has an unsupported version; expected {SupportedVersion}.");
        }

        if (root.GetProperty("suite").GetString() != suite)
        {
            throw new InvalidDataException($"Vector file is not the '{suite}' suite.");
        }

        if (!root.TryGetProperty("cases", out var cases) || cases.ValueKind != JsonValueKind.Array || cases.GetArrayLength() == 0)
        {
            throw new InvalidDataException($"Vector suite '{suite}' has no cases.");
        }

        return root;
    }
}
