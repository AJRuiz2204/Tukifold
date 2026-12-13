namespace Tukifold.Core.Ipc;

/// <summary>Handles one request that already passed syntactic validation. Must still check folder and file existence.</summary>
public delegate ValueTask<IpcReply> IpcRequestHandler(IpcRequest request, CancellationToken cancellationToken);

/// <summary>Server side of one connection: hello, then request/reply pairs until the client closes.</summary>
public static class IpcSession
{
    /// <remarks>A drop of many files is one connection; anything beyond this is not a real launcher.</remarks>
    public const int MaxRequestsPerConnection = 256;

    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromSeconds(5);

    /// <remarks>One bad message ends the connection: a well-behaved launcher never sends one.</remarks>
    public static async Task RunAsync(
        Stream stream,
        int serverProcessId,
        IpcRequestHandler handler,
        TimeSpan idleTimeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(handler);

        await IpcLineWriter.WriteLineAsync(stream, IpcProtocol.Serialize(IpcProtocol.CreateHello(serverProcessId)), cancellationToken).ConfigureAwait(false);

        IpcLineReader reader = new(stream);
        for (int handled = 0; handled < MaxRequestsPerConnection; handled++)
        {
            string? line;
            using (CancellationTokenSource idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                idle.CancelAfter(idleTimeout);
                try
                {
                    line = await reader.ReadLineAsync(idle.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (IpcMessageTooLargeException)
                {
                    await IpcLineWriter.WriteLineAsync(stream, IpcProtocol.Serialize(IpcProtocol.Failure(IpcError.TooLarge)), cancellationToken).ConfigureAwait(false);
                    return;
                }
            }

            if (line is null)
            {
                return;
            }

            IpcParseResult<IpcRequest> parsed = IpcProtocol.ParseRequest(line);
            if (!parsed.IsSuccess)
            {
                await IpcLineWriter.WriteLineAsync(stream, IpcProtocol.Serialize(IpcProtocol.Failure(parsed.Error)), cancellationToken).ConfigureAwait(false);
                return;
            }

            IpcReply reply = await handler(parsed.Value!, cancellationToken).ConfigureAwait(false);
            await IpcLineWriter.WriteLineAsync(stream, IpcProtocol.Serialize(reply), cancellationToken).ConfigureAwait(false);
        }
    }
}
