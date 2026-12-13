using System.IO.Pipes;

namespace Tukifold.Core.Ipc;

/// <summary>What the launcher needs from the OS, kept out of Core so the client logic stays testable.</summary>
public interface ILaunchEnvironment
{
    /// <summary>Lets the resident process take the foreground the launcher received from the double click (R4).</summary>
    public void AllowSetForeground(int processId);

    /// <summary>Starts the resident process. Returns <c>false</c> when it cannot be found.</summary>
    public bool TryStartServer();
}

public enum LaunchOutcome
{
    Delivered,
    Rejected,
    ServerUnavailable,
    ProtocolError,
}

public sealed record IpcClientOptions
{
    public static IpcClientOptions Default { get; } = new();

    public string PipeName { get; init; } = IpcProtocol.PipeName;

    /// <summary>How long to wait when the resident process should already be running.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromMilliseconds(300);

    /// <summary>How long to wait for a cold start of the resident process (R13).</summary>
    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan ReplyTimeout { get; init; } = TimeSpan.FromSeconds(5);
}

/// <summary>Launcher side: connect (starting the resident process if needed), hand over foreground, send requests.</summary>
public static class IpcClient
{
    public static async Task<LaunchOutcome> SendAsync(
        IReadOnlyList<IpcRequest> requests,
        ILaunchEnvironment environment,
        IpcClientOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);

        NamedPipeClientStream? pipe = await TryConnectAsync(options.PipeName, options.ConnectTimeout, cancellationToken).ConfigureAwait(false);
        if (pipe is null)
        {
            if (!environment.TryStartServer())
            {
                return LaunchOutcome.ServerUnavailable;
            }

            pipe = await TryConnectAsync(options.PipeName, options.StartupTimeout, cancellationToken).ConfigureAwait(false);
            if (pipe is null)
            {
                return LaunchOutcome.ServerUnavailable;
            }
        }

        await using (pipe.ConfigureAwait(false))
        {
            try
            {
                return await ConverseAsync(pipe, requests, environment, options.ReplyTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return LaunchOutcome.ProtocolError;
            }
        }
    }

    /// <remarks>
    /// <para>Per reply, not per conversation: each add copies a shortcut, so a 30-file drop can outlast one budget.</para>
    /// <para>Keep going: one bad shortcut in a multi-file drop should not drop the rest.</para>
    /// </remarks>
    private static async Task<LaunchOutcome> ConverseAsync(
        Stream pipe,
        IReadOnlyList<IpcRequest> requests,
        ILaunchEnvironment environment,
        TimeSpan replyTimeout,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(replyTimeout);

        IpcLineReader reader = new(pipe);
        IpcParseResult<IpcHello> hello = IpcProtocol.ParseHello(await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false) ?? string.Empty);
        if (!hello.IsSuccess)
        {
            return LaunchOutcome.ProtocolError;
        }

        environment.AllowSetForeground(hello.Value!.ServerProcessId);

        LaunchOutcome outcome = LaunchOutcome.Delivered;
        foreach (IpcRequest request in requests)
        {
            timeout.CancelAfter(replyTimeout);
            await IpcLineWriter.WriteLineAsync(pipe, IpcProtocol.Serialize(request), timeout.Token).ConfigureAwait(false);

            IpcParseResult<IpcReply> reply = IpcProtocol.ParseReply(await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false) ?? string.Empty);
            if (!reply.IsSuccess)
            {
                return LaunchOutcome.ProtocolError;
            }

            if (!reply.Value!.Ok)
            {
                outcome = LaunchOutcome.Rejected;
            }
        }

        return outcome;
    }

    /// <remarks>CurrentUserOnly on the client checks the pipe owner, so another user cannot impersonate the server.</remarks>
    private static async Task<NamedPipeClientStream?> TryConnectAsync(string pipeName, TimeSpan timeout, CancellationToken cancellationToken)
    {
        NamedPipeClientStream client = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await client.ConnectAsync(timeout, cancellationToken).ConfigureAwait(false);
            return client;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException)
        {
            await client.DisposeAsync().ConfigureAwait(false);
            return null;
        }
    }
}
