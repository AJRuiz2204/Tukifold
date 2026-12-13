using System.Text.Json.Serialization;

namespace Tukifold.Core.Ipc;

/// <remarks>Strict on purpose: everything on the pipe is untrusted input (R14).</remarks>
[JsonSourceGenerationOptions(
    UseStringEnumConverter = true,
    UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(IpcRequest))]
[JsonSerializable(typeof(IpcHello))]
[JsonSerializable(typeof(IpcReply))]
internal sealed partial class IpcJsonContext : JsonSerializerContext;
