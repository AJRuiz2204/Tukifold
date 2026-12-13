using System.Text.Json.Serialization;

namespace Tukifold.Core.Ipc;

public enum IpcCommand
{
    [JsonStringEnumMemberName("open")] Open,
    [JsonStringEnumMemberName("add")] Add,
}

/// <summary>Launcher → App. One per line on the pipe.</summary>
public sealed record IpcRequest
{
    [JsonPropertyName("v")]
    public required int Version { get; init; }

    [JsonPropertyName("cmd")]
    public required IpcCommand Command { get; init; }

    [JsonPropertyName("id")]
    public required Guid FolderId { get; init; }

    /// <summary>Shortcut dropped on the folder. Only for <see cref="IpcCommand.Add"/>.</summary>
    [JsonPropertyName("path")]
    public string? Path { get; init; }

    public static IpcRequest Open(Guid folderId) =>
        new() { Version = IpcProtocol.Version, Command = IpcCommand.Open, FolderId = folderId };

    public static IpcRequest Add(Guid folderId, string path) =>
        new() { Version = IpcProtocol.Version, Command = IpcCommand.Add, FolderId = folderId, Path = path };
}

/// <summary>
/// App → Launcher, sent as soon as the connection is accepted. The launcher needs the server PID to call
/// <c>AllowSetForegroundWindow</c> before sending the request, otherwise the panel cannot take focus (R4).
/// </summary>
public sealed record IpcHello
{
    [JsonPropertyName("v")]
    public required int Version { get; init; }

    [JsonPropertyName("pid")]
    public required int ServerProcessId { get; init; }
}

/// <summary>App → Launcher, after handling a request.</summary>
public sealed record IpcReply
{
    [JsonPropertyName("v")]
    public required int Version { get; init; }

    [JsonPropertyName("ok")]
    public required bool Ok { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }
}
