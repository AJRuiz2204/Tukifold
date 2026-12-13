namespace Tukifold.Core.Ipc;

public enum LaunchArgumentsError
{
    None,
    Empty,
    UnknownSwitch,
    MissingFolderId,
    InvalidFolderId,
    MissingPath,
    InvalidPath,
}

public sealed record LaunchArgumentsResult(IReadOnlyList<IpcRequest> Requests, LaunchArgumentsError Error)
{
    public bool IsSuccess => Error == LaunchArgumentsError.None;
}

/// <summary>
/// Turns the launcher command line into IPC requests. A folder <c>.lnk</c> carries <c>--open {guid}</c>; when the
/// user drops files on it, Explorer appends their paths after those arguments, so extra paths become adds (R3).
/// </summary>
public static class LaunchArguments
{
    public const string OpenSwitch = "--open";
    public const string AddSwitch = "--add";

    /// <summary>
    /// Passed by the launcher when it cold-starts App (R13), so App stays in the tray instead of opening Settings. Not
    /// part of <see cref="Parse"/>: it goes to App.exe, never to the launcher.
    /// </summary>
    public const string BackgroundSwitch = "--background";

    /// <summary>Arguments stored in a folder's <c>.lnk</c>.</summary>
    public static string ForShortcut(Guid folderId) => $"{OpenSwitch} {folderId:B}";

    /// <remarks>
    /// One .exe or .txt in a mixed drop must not cost the shortcuts dropped with it; only an all-invalid drop fails.
    /// </remarks>
    public static LaunchArgumentsResult Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Count == 0)
        {
            return Fail(LaunchArgumentsError.Empty);
        }

        bool isAdd = string.Equals(args[0], AddSwitch, StringComparison.OrdinalIgnoreCase);
        if (!isAdd && !string.Equals(args[0], OpenSwitch, StringComparison.OrdinalIgnoreCase))
        {
            return Fail(LaunchArgumentsError.UnknownSwitch);
        }

        if (args.Count < 2)
        {
            return Fail(LaunchArgumentsError.MissingFolderId);
        }

        if (!Guid.TryParse(args[1], out Guid folderId) || folderId == Guid.Empty)
        {
            return Fail(LaunchArgumentsError.InvalidFolderId);
        }

        string[] paths = args.Skip(2).ToArray();
        if (paths.Length == 0)
        {
            return isAdd ? Fail(LaunchArgumentsError.MissingPath) : new([IpcRequest.Open(folderId)], LaunchArgumentsError.None);
        }

        IpcRequest[] requests = paths.Where(IpcProtocol.IsAcceptablePath).Select(path => IpcRequest.Add(folderId, path)).ToArray();
        return requests.Length == 0 ? Fail(LaunchArgumentsError.InvalidPath) : new(requests, LaunchArgumentsError.None);
    }

    private static LaunchArgumentsResult Fail(LaunchArgumentsError error) => new([], error);
}
