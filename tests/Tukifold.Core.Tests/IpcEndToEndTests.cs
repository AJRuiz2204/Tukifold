using System.Collections.Concurrent;
using System.IO.Pipes;
using Tukifold.Core.Ipc;

namespace Tukifold.Core.Tests;

/// <summary>Real named pipes (Unix domain sockets on Linux, named pipes on Windows) between IpcClient and IpcListener.</summary>
public sealed class IpcEndToEndTests : IAsyncDisposable
{
    private const int ServerPid = 4242;
    private static readonly Guid FolderId = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");

    private readonly string _pipeName = "tukifold-test-" + Guid.NewGuid().ToString("N")[..12];
    private readonly CancellationTokenSource _serverStop = new();
    private readonly ConcurrentQueue<string> _events = new();
    private Task? _server;

    private IpcClientOptions Options => new()
    {
        PipeName = _pipeName,
        ConnectTimeout = TimeSpan.FromMilliseconds(200),
        StartupTimeout = TimeSpan.FromSeconds(5),
        ReplyTimeout = TimeSpan.FromSeconds(5),
    };

    public async ValueTask DisposeAsync()
    {
        await _serverStop.CancelAsync();
        if (_server is not null)
        {
            await _server;
        }

        _serverStop.Dispose();
    }

    private void StartServer(Func<IpcRequest, IpcReply>? handle = null)
    {
        handle ??= _ => IpcProtocol.Success();
        _server = IpcListener.RunAsync(_pipeName, ServerPid, (request, _) =>
        {
            _events.Enqueue($"handled {request.Command}");
            return ValueTask.FromResult(handle(request));
        }, _serverStop.Token);
    }

    [Fact]
    public async Task RunningServer_GetsForegroundBeforeTheRequest()
    {
        StartServer();
        FakeEnvironment environment = new(_events, startServer: null);

        LaunchOutcome outcome = await IpcClient.SendAsync([IpcRequest.Open(FolderId)], environment, Options, TestContext.Current.CancellationToken);

        Assert.Equal(LaunchOutcome.Delivered, outcome);
        Assert.Equal(["allow 4242", "handled Open"], _events.ToArray());
        Assert.Equal(0, environment.StartAttempts);
    }

    [Fact]
    public async Task ColdStart_LauncherStartsTheServer_ThenDelivers()
    {
        FakeEnvironment environment = new(_events, startServer: () => StartServer());

        LaunchOutcome outcome = await IpcClient.SendAsync([IpcRequest.Open(FolderId)], environment, Options, TestContext.Current.CancellationToken);

        Assert.Equal(LaunchOutcome.Delivered, outcome);
        Assert.Equal(1, environment.StartAttempts);
    }

    [Fact]
    public async Task ReplyTimeout_IsPerRequest_NotForTheWholeDrop()
    {
        StartServer(_ =>
        {
            Thread.Sleep(200);
            return IpcProtocol.Success();
        });
        FakeEnvironment environment = new(_events, startServer: null);
        IpcRequest[] requests = Enumerable.Range(0, 4).Select(i => IpcRequest.Add(FolderId, $@"C:\d\{i}.lnk")).ToArray();

        LaunchOutcome outcome = await IpcClient.SendAsync(requests, environment, Options with { ReplyTimeout = TimeSpan.FromMilliseconds(500) }, TestContext.Current.CancellationToken);

        Assert.Equal(LaunchOutcome.Delivered, outcome);
    }

    [Fact]
    public async Task NoServerAndCannotStartOne_IsUnavailable()
    {
        FakeEnvironment environment = new(_events, startServer: null, canStart: false);

        LaunchOutcome outcome = await IpcClient.SendAsync([IpcRequest.Open(FolderId)], environment, Options, TestContext.Current.CancellationToken);

        Assert.Equal(LaunchOutcome.ServerUnavailable, outcome);
    }

    [Fact]
    public async Task MultiFileDrop_OneRejected_OthersStillHandled()
    {
        StartServer(request => request.Path!.Contains("bad", StringComparison.Ordinal) ? IpcProtocol.Failure(IpcError.InvalidPath) : IpcProtocol.Success());
        IpcRequest[] requests =
        [
            IpcRequest.Add(FolderId, @"C:\d\bad.lnk"),
            IpcRequest.Add(FolderId, @"C:\d\good.lnk"),
        ];

        LaunchOutcome outcome = await IpcClient.SendAsync(requests, new FakeEnvironment(_events, null), Options, TestContext.Current.CancellationToken);

        Assert.Equal(LaunchOutcome.Rejected, outcome);
        Assert.Equal(2, _events.Count(e => e.StartsWith("handled", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task MalformedRequestFromRawClient_GetsFailureAndConnectionCloses()
    {
        StartServer();
        await using NamedPipeClientStream client = new(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await client.ConnectAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        IpcLineReader reader = new(client);

        Assert.True(IpcProtocol.ParseHello((await reader.ReadLineAsync(TestContext.Current.CancellationToken))!).IsSuccess);
        await IpcLineWriter.WriteLineAsync(client, """{"v":1,"cmd":"open","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f","x":1}""", TestContext.Current.CancellationToken);

        IpcParseResult<IpcReply> reply = IpcProtocol.ParseReply((await reader.ReadLineAsync(TestContext.Current.CancellationToken))!);
        Assert.False(reply.Value!.Ok);
        Assert.Equal(nameof(IpcError.Malformed), reply.Value.Error);
        Assert.Null(await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.DoesNotContain(_events, e => e.StartsWith("handled", StringComparison.Ordinal));
    }

    private sealed class FakeEnvironment(ConcurrentQueue<string> events, Action? startServer, bool canStart = true) : ILaunchEnvironment
    {
        public int StartAttempts { get; private set; }

        public void AllowSetForeground(int processId) => events.Enqueue($"allow {processId}");

        public bool TryStartServer()
        {
            StartAttempts++;
            if (!canStart)
            {
                return false;
            }

            startServer?.Invoke();
            return true;
        }
    }
}
