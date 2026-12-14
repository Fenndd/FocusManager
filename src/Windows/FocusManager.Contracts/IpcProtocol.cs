using System.Text.Json;

namespace FocusManager.Contracts;

public static class IpcProtocol
{
    // Local machine named pipe used for App <-> Agent communication.
    public const string PipeName = "FocusManager.Agent.Pipe";

    // Shared JSON serializer options preserving camelCase, integer enum values, and explicit nulls.
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };
}
