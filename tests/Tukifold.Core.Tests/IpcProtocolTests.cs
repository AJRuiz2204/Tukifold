using Tukifold.Core.Ipc;

namespace Tukifold.Core.Tests;

public sealed class IpcProtocolTests
{
    private static readonly Guid FolderId = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");

    [Fact]
    public void OpenRequest_RoundTrips_OnASingleLine()
    {
        string line = IpcProtocol.Serialize(IpcRequest.Open(FolderId));

        Assert.DoesNotContain('\n', line);
        Assert.Equal("""{"v":1,"cmd":"open","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f"}""", line);

        IpcParseResult<IpcRequest> parsed = IpcProtocol.ParseRequest(line);
        Assert.True(parsed.IsSuccess);
        Assert.Equal(IpcRequest.Open(FolderId), parsed.Value);
    }

    [Fact]
    public void AddRequest_RoundTrips()
    {
        IpcRequest request = IpcRequest.Add(FolderId, @"C:\Users\Ana\Desktop\Steam.lnk");

        IpcParseResult<IpcRequest> parsed = IpcProtocol.ParseRequest(IpcProtocol.Serialize(request));

        Assert.True(parsed.IsSuccess);
        Assert.Equal(request, parsed.Value);
    }

    [Theory]
    [InlineData("", IpcError.Empty)]
    [InlineData("   ", IpcError.Empty)]
    [InlineData("not json", IpcError.Malformed)]
    [InlineData("""{"v":1,"cmd":"delete","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f"}""", IpcError.Malformed)]
    [InlineData("""{"v":1,"cmd":"open","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f","extra":1}""", IpcError.Malformed)]
    [InlineData("""{"cmd":"open","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f"}""", IpcError.Malformed)]
    [InlineData("""{"v":2,"cmd":"open","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f"}""", IpcError.UnsupportedVersion)]
    [InlineData("""{"v":1,"cmd":"open","id":"00000000-0000-0000-0000-000000000000"}""", IpcError.MissingFolderId)]
    [InlineData("""{"v":1,"cmd":"open","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f","path":"C:\\a.lnk"}""", IpcError.UnexpectedPath)]
    [InlineData("""{"v":1,"cmd":"add","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f"}""", IpcError.MissingPath)]
    [InlineData("""{"v":1,"cmd":"add","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f","path":"C:\\evil.exe"}""", IpcError.InvalidPath)]
    [InlineData("""{"v":1,"cmd":"add","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f","path":"relative.lnk"}""", IpcError.InvalidPath)]
    [InlineData("""{"v":1,"cmd":"add","id":"8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f","path":"C:\\*.lnk"}""", IpcError.InvalidPath)]
    public void UntrustedInput_IsRejected(string line, IpcError expected)
    {
        IpcParseResult<IpcRequest> parsed = IpcProtocol.ParseRequest(line);

        Assert.False(parsed.IsSuccess);
        Assert.Null(parsed.Value);
        Assert.Equal(expected, parsed.Error);
    }

    [Fact]
    public void OversizedMessage_IsRejectedBeforeParsing()
    {
        string line = new('a', IpcProtocol.MaxMessageBytes + 1);

        Assert.Equal(IpcError.TooLarge, IpcProtocol.ParseRequest(line).Error);
    }

    [Fact]
    public void Hello_CarriesServerPid()
    {
        IpcParseResult<IpcHello> parsed = IpcProtocol.ParseHello(IpcProtocol.Serialize(IpcProtocol.CreateHello(4242)));

        Assert.True(parsed.IsSuccess);
        Assert.Equal(4242, parsed.Value!.ServerProcessId);
    }

    [Fact]
    public void Hello_WithInvalidPid_IsRejected()
    {
        Assert.False(IpcProtocol.ParseHello("""{"v":1,"pid":0}""").IsSuccess);
    }

    [Fact]
    public void Reply_RoundTrips()
    {
        IpcParseResult<IpcReply> failure = IpcProtocol.ParseReply(IpcProtocol.Serialize(IpcProtocol.Failure(IpcError.InvalidPath)));

        Assert.True(failure.IsSuccess);
        Assert.False(failure.Value!.Ok);
        Assert.Equal("InvalidPath", failure.Value.Error);
        Assert.True(IpcProtocol.ParseReply(IpcProtocol.Serialize(IpcProtocol.Success())).Value!.Ok);
    }
}
