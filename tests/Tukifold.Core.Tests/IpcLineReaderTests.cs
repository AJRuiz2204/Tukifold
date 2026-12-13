using System.Text;
using Tukifold.Core.Ipc;

namespace Tukifold.Core.Tests;

public sealed class IpcLineReaderTests
{
    private static IpcLineReader ReaderOver(string text, int chunkSize = int.MaxValue) =>
        new(new ChunkedStream(Encoding.UTF8.GetBytes(text), chunkSize));

    [Fact]
    public async Task ReadsLinesSplitAcrossReads_AndStripsCarriageReturn()
    {
        IpcLineReader reader = ReaderOver("{\"a\":\"ñ\"}\r\nsecond\n", chunkSize: 3);

        Assert.Equal("{\"a\":\"ñ\"}", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.Equal("second", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.Null(await reader.ReadLineAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReturnsTrailingLineWithoutNewline()
    {
        IpcLineReader reader = ReaderOver("last");

        Assert.Equal("last", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.Null(await reader.ReadLineAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OversizedLine_Throws_WithoutBufferingItAll()
    {
        IpcLineReader reader = ReaderOver(new string('x', IpcProtocol.MaxMessageBytes + 10) + "\n", chunkSize: 1000);

        await Assert.ThrowsAsync<IpcMessageTooLargeException>(() => reader.ReadLineAsync(TestContext.Current.CancellationToken).AsTask());
    }

    [Fact]
    public async Task LineOfExactlyMaxSize_IsAccepted()
    {
        IpcLineReader reader = ReaderOver(new string('x', IpcProtocol.MaxMessageBytes) + "\n", chunkSize: 4096);

        string? line = await reader.ReadLineAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IpcProtocol.MaxMessageBytes, line!.Length);
    }

    /// <summary>Returns at most <c>chunkSize</c> bytes per read, like a pipe delivering partial messages.</summary>
    private sealed class ChunkedStream(byte[] data, int chunkSize) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, chunkSize)], cancellationToken);
    }
}
