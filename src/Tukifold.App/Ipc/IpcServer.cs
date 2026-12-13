using System.Diagnostics;
using System.Windows.Threading;
using Tukifold.App.Services;
using Tukifold.Core.Ipc;
using Serilog;

namespace Tukifold.App.Ipc;

/// <summary>
/// Handles requests from the launcher. Runs on pipe threads; <see cref="IpcSession"/> already checked the syntax, but
/// the content is still untrusted (R14): the folder id must exist before anything reaches the UI, and a dropped path is
/// checked on disk by <see cref="FolderService.AddShortcut"/>. A drop of several files arrives as several <c>add</c>
/// requests on one connection, each answered on its own.
/// </summary>
internal sealed class IpcServer
{
    public const string UnknownFolderError = "UnknownFolder";
    public const string UnsupportedError = "Unsupported";
    public const string OpenFailedError = "OpenFailed";
    public const string AddFailedError = "AddFailed";

    private static readonly ILogger Logger = Log.ForContext<IpcServer>();

    private readonly FolderService _folders;
    private readonly Dispatcher _dispatcher;

    public IpcServer(FolderService folders, Dispatcher dispatcher)
    {
        _folders = folders;
        _dispatcher = dispatcher;
    }

    /// <summary><see cref="IpcRequestHandler"/>. Never throws except on shutdown, so one bad request cannot kill the listener.</summary>
    /// <remarks>Start of the RNF-01 measurement; the panel logs the time to its first rendered frame.</remarks>
    public async ValueTask<IpcReply> HandleAsync(IpcRequest request, CancellationToken cancellationToken)
    {
        long receivedAt = Stopwatch.GetTimestamp();

        try
        {
            return request.Command switch
            {
                IpcCommand.Open => await OpenAsync(request.FolderId, receivedAt, cancellationToken).ConfigureAwait(false),
                IpcCommand.Add => await AddAsync(request.FolderId, request.Path!, cancellationToken).ConfigureAwait(false),
                _ => Reject(UnsupportedError, "Unknown command for folder {FolderId}", request.FolderId),
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Handling {Command} for folder {FolderId} failed", request.Command, request.FolderId);
            return Failure(request.Command == IpcCommand.Add ? AddFailedError : OpenFailedError);
        }
    }

    /// <remarks>
    /// Replying only after the panel is shown keeps the launcher alive while we take the foreground it granted (R4).
    /// </remarks>
    private async Task<IpcReply> OpenAsync(Guid folderId, long receivedAt, CancellationToken cancellationToken)
    {
        if (!_folders.Contains(folderId))
        {
            await _dispatcher.InvokeAsync(_folders.NotifyUnknownFolder, DispatcherPriority.Normal, cancellationToken);
            return Reject(UnknownFolderError, "Open for unknown folder {FolderId}", folderId);
        }

        bool opened = await _dispatcher.InvokeAsync(
            () => _folders.Open(folderId, receivedAt),
            DispatcherPriority.Normal,
            cancellationToken);

        return opened ? IpcProtocol.Success() : Failure(UnknownFolderError);
    }

    /// <remarks>
    /// On the UI thread like every other change to the folders; it also reads the dropped .lnk through COM (STA).
    /// </remarks>
    private async Task<IpcReply> AddAsync(Guid folderId, string path, CancellationToken cancellationToken)
    {
        if (!_folders.Contains(folderId))
        {
            return Reject(UnknownFolderError, "Add to unknown folder {FolderId}", folderId);
        }

        AddShortcutStatus status = await _dispatcher.InvokeAsync(
            () => _folders.AddShortcutFromLauncher(folderId, path),
            DispatcherPriority.Normal,
            cancellationToken);

        return status == AddShortcutStatus.Added ? IpcProtocol.Success() : Failure(status.ToString());
    }

    private static IpcReply Reject(string error, string messageTemplate, Guid folderId)
    {
        Logger.Warning(messageTemplate, folderId);
        return Failure(error);
    }

    /// <remarks>IpcProtocol.Failure only takes wire-level IpcError values; these are application-level outcomes.</remarks>
    private static IpcReply Failure(string error) => new() { Version = IpcProtocol.Version, Ok = false, Error = error };
}
