using System.Text;
using System.Text.Json;
using Tukifold.Core.Models;

namespace Tukifold.Core.Ipc;

public enum IpcError
{
    None,
    Empty,
    TooLarge,
    Malformed,
    UnsupportedVersion,
    MissingFolderId,
    MissingPath,
    UnexpectedPath,
    InvalidPath,
}

public readonly record struct IpcParseResult<T>(T? Value, IpcError Error)
    where T : class
{
    public bool IsSuccess => Error == IpcError.None;
}

/// <summary>
/// Wire contract shared by App and Launcher: UTF-8 JSON, one message per line, versioned. Changing a message
/// shape is a breaking change and needs a new <see cref="Version"/>.
/// </summary>
public static class IpcProtocol
{
    public const int Version = 1;

    /// <summary>Pipe name; the server must create it with <c>PipeOptions.CurrentUserOnly</c> (R14).</summary>
    public const string PipeName = "Tukifold.Ipc";

    /// <summary>Longest Windows path, UTF-8 worst case, plus envelope. Anything bigger is not a real request.</summary>
    public const int MaxMessageBytes = 128 * 1024;

    public static string Serialize(IpcRequest request) => JsonSerializer.Serialize(request, IpcJsonContext.Default.IpcRequest);

    public static string Serialize(IpcHello hello) => JsonSerializer.Serialize(hello, IpcJsonContext.Default.IpcHello);

    public static string Serialize(IpcReply reply) => JsonSerializer.Serialize(reply, IpcJsonContext.Default.IpcReply);

    public static IpcHello CreateHello(int serverProcessId) => new() { Version = Version, ServerProcessId = serverProcessId };

    public static IpcReply Success() => new() { Version = Version, Ok = true };

    public static IpcReply Failure(IpcError error) => new() { Version = Version, Ok = false, Error = error.ToString() };

    /// <summary>
    /// Syntactic validation only. The server must still check that the folder exists and that the path is a
    /// real <c>.lnk</c>/<c>.url</c> file on disk before acting.
    /// </summary>
    public static IpcParseResult<IpcRequest> ParseRequest(string line)
    {
        (IpcRequest? request, IpcError error) = Deserialize(line, static json => JsonSerializer.Deserialize(json, IpcJsonContext.Default.IpcRequest));
        if (request is null)
        {
            return new(null, error);
        }

        IpcError semanticError = Validate(request);
        return semanticError == IpcError.None ? new(request, IpcError.None) : new(null, semanticError);
    }

    public static IpcParseResult<IpcHello> ParseHello(string line)
    {
        (IpcHello? hello, IpcError error) = Deserialize(line, static json => JsonSerializer.Deserialize(json, IpcJsonContext.Default.IpcHello));
        if (hello is null)
        {
            return new(null, error);
        }

        if (hello.Version != Version)
        {
            return new(null, IpcError.UnsupportedVersion);
        }

        return hello.ServerProcessId > 0 ? new(hello, IpcError.None) : new(null, IpcError.Malformed);
    }

    public static IpcParseResult<IpcReply> ParseReply(string line)
    {
        (IpcReply? reply, IpcError error) = Deserialize(line, static json => JsonSerializer.Deserialize(json, IpcJsonContext.Default.IpcReply));
        if (reply is null)
        {
            return new(null, error);
        }

        return reply.Version == Version ? new(reply, IpcError.None) : new(null, IpcError.UnsupportedVersion);
    }

    private static (T? Value, IpcError Error) Deserialize<T>(string line, Func<string, T?> deserialize)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return (null, IpcError.Empty);
        }

        if (Encoding.UTF8.GetByteCount(line) > MaxMessageBytes)
        {
            return (null, IpcError.TooLarge);
        }

        try
        {
            T? value = deserialize(line);
            return value is null ? (null, IpcError.Malformed) : (value, IpcError.None);
        }
        catch (JsonException)
        {
            return (null, IpcError.Malformed);
        }
    }

    private static IpcError Validate(IpcRequest request)
    {
        if (request.Version != Version)
        {
            return IpcError.UnsupportedVersion;
        }

        if (request.FolderId == Guid.Empty)
        {
            return IpcError.MissingFolderId;
        }

        return request.Command switch
        {
            IpcCommand.Open when request.Path is not null => IpcError.UnexpectedPath,
            IpcCommand.Open => IpcError.None,
            IpcCommand.Add when string.IsNullOrEmpty(request.Path) => IpcError.MissingPath,
            IpcCommand.Add when !IsAcceptablePath(request.Path) => IpcError.InvalidPath,
            IpcCommand.Add => IpcError.None,
            _ => IpcError.Malformed,
        };
    }

    internal static bool IsAcceptablePath(string path) =>
        path.Length <= ShortcutFiles.MaxWindowsPathLength &&
        ShortcutFiles.IsWindowsAbsolutePath(path) &&
        !ShortcutFiles.ContainsForbiddenCharacters(path) &&
        ShortcutFiles.HasShortcutExtension(path);
}
