using System.IO.Pipes;

namespace Tukifold.Core.Ipc;

/// <summary>
/// Accept loop on the named pipe. Blocks in <c>WaitForConnectionAsync</c>, so it costs no CPU while idle (RNF-03).
/// </summary>
public static class IpcListener
{
    /// <remarks>
    /// CurrentUserOnly: other users cannot connect, and on Windows the pipe is created with an owner-only ACL (R14).
    /// </remarks>
    public static async Task RunAsync(string pipeName, int serverProcessId, IpcRequestHandler handler, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pipeName);
        ArgumentNullException.ThrowIfNull(handler);

        while (!cancellationToken.IsCancellationRequested)
        {
            NamedPipeServerStream server = new(
                pipeName,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

            try
            {
                await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await server.DisposeAsync().ConfigureAwait(false);
                return;
            }

            _ = ServeAsync(server, serverProcessId, handler, cancellationToken);
        }
    }

    /// <remarks>The launcher went away mid-conversation; nothing to recover.</remarks>
    private static async Task ServeAsync(NamedPipeServerStream server, int serverProcessId, IpcRequestHandler handler, CancellationToken cancellationToken)
    {
        await using (server.ConfigureAwait(false))
        {
            try
            {
                await IpcSession.RunAsync(server, serverProcessId, handler, IpcSession.DefaultIdleTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException)
            {
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
