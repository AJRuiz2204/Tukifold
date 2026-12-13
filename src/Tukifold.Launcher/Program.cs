using Tukifold.Core.Ipc;

namespace Tukifold.Launcher;

/// <summary>
/// Target of every folder <c>.lnk</c>. Forwards the command to the resident App over the pipe and exits; it never
/// shows UI, so its start-up cost is the whole budget of a double click (RNF-01, ADR 0004).
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        LaunchArgumentsResult parsed = LaunchArguments.Parse(args);
        if (!parsed.IsSuccess)
        {
            return (int)ExitCode.BadArguments;
        }

        LaunchOutcome outcome = await IpcClient.SendAsync(parsed.Requests, new WindowsLaunchEnvironment(), IpcClientOptions.Default, CancellationToken.None);

        return (int)(outcome switch
        {
            LaunchOutcome.Delivered => ExitCode.Ok,
            LaunchOutcome.Rejected => ExitCode.Rejected,
            LaunchOutcome.ServerUnavailable => ExitCode.ServerUnavailable,
            _ => ExitCode.ProtocolError,
        });
    }
}

internal enum ExitCode
{
    Ok = 0,
    BadArguments = 2,
    Rejected = 3,
    ServerUnavailable = 4,
    ProtocolError = 5,
}
