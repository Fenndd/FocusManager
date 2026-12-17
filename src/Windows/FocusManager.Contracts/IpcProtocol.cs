using System.Text.Json;
using System.Text.Json.Serialization;

namespace FocusManager.Contracts;

public static class IpcProtocol
{
    // Local machine named pipe used for App <-> Agent communication.
    public const string PipeName = "FocusManager.Agent.Pipe";

    public const int CurrentVersion = 1;

    // The optional version is absent in WinUI v1. A wire null is not valid;
    // schema validation distinguishes it from an omitted property.
    public static bool IsSupportedVersion(int? protocolVersion) =>
        (protocolVersion ?? 1) == CurrentVersion;

    public static bool IsCompatible(GetAgentInfoResponse info) =>
        info.MinProtocolVersion >= 1 &&
        info.MinProtocolVersion <= CurrentVersion && CurrentVersion <= info.MaxProtocolVersion;

    // Shared JSON serializer options preserving camelCase, integer enum values, and explicit nulls.
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };
}

// String-valued wire codes must not silently accept the enum's integer ordinals.
// AgentCommandType remains a numeric enum and has no such converter.
internal sealed class WireStringEnumConverter<T> : JsonStringEnumConverter<T> where T : struct, Enum
{
    public WireStringEnumConverter() : base(namingPolicy: null, allowIntegerValues: false) { }
}
