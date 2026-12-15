using System.Text.Json;
using Xunit;

namespace FocusManager.Core.Tests.Profiles.Sessions;

/// <summary>
/// T130: active sessions, Default Exceptions overrides and the session set are device-local (L2, APP-007).
/// No synchronized document type of the T021 schema may carry or reference them.
/// </summary>
public sealed class LocalStateSyncBoundaryTests
{
    private static readonly string[] SynchronizedDocuments =
        ["ProfileDocument", "UserPreferencesDocument", "StatisticsDocument", "UserAccountEnvelope", "SyncMetadata"];

    private static readonly string[] LocalStateNames =
        ["DeviceLocalSessionState", "ActiveLocalSession", "activeSessions", "sessionId", "triggerKind", "overrides", "defaultException"];

    private static JsonElement Definitions()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "profile-model", "profile-data-model.schema.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("$defs").Clone();
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void SynchronizedDocument_DoesNotReferenceDeviceLocalState(string documentName)
    {
        var text = Definitions().GetProperty(documentName).GetRawText();

        foreach (var name in LocalStateNames)
        {
            Assert.DoesNotContain(name, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void OnlyTheDeviceLocalDocument_ReferencesActiveSessions()
    {
        var referencing = Definitions().EnumerateObject()
            .Where(x => x.Value.GetRawText().Contains("#/$defs/ActiveLocalSession", StringComparison.Ordinal)
                || x.Value.GetRawText().Contains("#/$defs/DeviceLocalSessionState", StringComparison.Ordinal))
            .Select(x => x.Name)
            .ToList();

        Assert.Equal(["DeviceLocalSessionState"], referencing);
    }

    public static TheoryData<string> Documents()
    {
        var data = new TheoryData<string>();
        foreach (var name in SynchronizedDocuments)
        {
            data.Add(name);
        }

        return data;
    }
}
