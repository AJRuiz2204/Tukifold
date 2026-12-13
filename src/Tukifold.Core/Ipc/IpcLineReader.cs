using System.Text;

namespace Tukifold.Core.Ipc;

public sealed class IpcMessageTooLargeException() : IOException($"IPC message exceeds {IpcProtocol.MaxMessageBytes} bytes.");

/// <summary>
/// Reads newline-delimited UTF-8 messages with a hard size cap. <see cref="StreamReader.ReadLine()"/> would buffer
/// an unbounded line from an untrusted peer (R14).
/// </summary>
public sealed class IpcLineReader
{
    private readonly Stream _stream;
    private readonly byte[] _buffer = new byte[4096];
    private readonly MemoryStream _line = new();
    private int _start;
    private int _end;

    public IpcLineReader(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
    }

    /// <summary>Next line without its terminator, or <c>null</c> at end of stream.</summary>
    /// <exception cref="IpcMessageTooLargeException">The line is longer than <see cref="IpcProtocol.MaxMessageBytes"/>.</exception>
    public async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        _line.SetLength(0);

        while (true)
        {
            int newline = Array.IndexOf(_buffer, (byte)'\n', _start, _end - _start);
            int take = (newline >= 0 ? newline : _end) - _start;

            if (_line.Length + take > IpcProtocol.MaxMessageBytes)
            {
                throw new IpcMessageTooLargeException();
            }

            _line.Write(_buffer, _start, take);

            if (newline >= 0)
            {
                _start = newline + 1;
                return Decode();
            }

            _start = 0;
            _end = await _stream.ReadAsync(_buffer, cancellationToken).ConfigureAwait(false);
            if (_end == 0)
            {
                return _line.Length == 0 ? null : Decode();
            }
        }
    }

    private string Decode()
    {
        Span<byte> bytes = _line.GetBuffer().AsSpan(0, (int)_line.Length);
        if (bytes.Length > 0 && bytes[^1] == (byte)'\r')
        {
            bytes = bytes[..^1];
        }

        return Encoding.UTF8.GetString(bytes);
    }
}

public static class IpcLineWriter
{
    public static async ValueTask WriteLineAsync(Stream stream, string line, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(line);

        byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
