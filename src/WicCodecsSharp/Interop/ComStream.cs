namespace WicCodecsSharp.Interop;

/// <summary>
/// A <see cref="Stream"/> over a COM <c>IStream</c>. Reads and writes go straight from and to the memory of the caller,
/// without an intermediate copy. Disposing the stream releases the COM reference.
/// </summary>
internal sealed unsafe class ComStream : Stream
{
    private const uint StreamSeekSet = 0;
    private const uint StreamSeekCurrent = 1;
    private const uint StreamSeekEnd = 2;
    private const uint StatFlagNoName = 1;

    private readonly bool _canSeek;
    private IStream? _stream;

    /// <summary>Initializes a new instance of the <see cref="ComStream"/> class.</summary>
    /// <param name="pointer">The <c>IStream</c> pointer. A reference is added; the pointer of the caller is not consumed.</param>
    public ComStream(nint pointer)
    {
        _stream = ComRuntime.Wrap<IStream>(pointer);
        ulong position;
        _canSeek = _stream.Seek(0, StreamSeekCurrent, &position) >= 0;
    }

    /// <inheritdoc />
    public override bool CanRead => _stream is not null;

    /// <inheritdoc />
    public override bool CanSeek => _stream is not null && _canSeek;

    /// <inheritdoc />
    public override bool CanWrite => _stream is not null;

    /// <inheritdoc />
    public override long Length
    {
        get
        {
            var stream = GetStream();
            STATSTG stat;
            if (stream.Stat(&stat, StatFlagNoName) >= 0)
            {
                return checked((long)stat.cbSize);
            }

            var current = Position;
            var end = Seek(0, SeekOrigin.End);
            Position = current;
            return end;
        }
    }

    /// <inheritdoc />
    public override long Position
    {
        get => Seek(0, SeekOrigin.Current);
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        var stream = GetStream();
        if (buffer.IsEmpty)
        {
            return 0;
        }

        uint read = 0;
        fixed (byte* pointer = buffer)
        {
            var hresult = stream.Read(pointer, (uint)buffer.Length, &read);
            if (hresult < 0)
            {
                throw new IOException($"IStream::Read failed with 0x{hresult:X8}.", HResults.WINCODEC_ERR_STREAMREAD);
            }
        }

        return (int)read;
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    /// <inheritdoc />
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var stream = GetStream();
        fixed (byte* pointer = buffer)
        {
            var remaining = (uint)buffer.Length;
            var current = pointer;
            while (remaining > 0)
            {
                uint written = 0;
                var hresult = stream.Write(current, remaining, &written);
                if (hresult < 0 || written == 0)
                {
                    throw new IOException($"IStream::Write failed with 0x{hresult:X8}.", HResults.WINCODEC_ERR_STREAMWRITE);
                }

                current += written;
                remaining -= written;
            }
        }
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        var stream = GetStream();
        var comOrigin = origin switch
        {
            SeekOrigin.Begin => StreamSeekSet,
            SeekOrigin.Current => StreamSeekCurrent,
            SeekOrigin.End => StreamSeekEnd,
            _ => throw new ArgumentOutOfRangeException(nameof(origin)),
        };

        ulong position;
        var hresult = stream.Seek(offset, comOrigin, &position);
        if (hresult < 0)
        {
            throw new IOException($"IStream::Seek failed with 0x{hresult:X8}.", HResults.WINCODEC_ERR_STREAMNOTAVAILABLE);
        }

        return checked((long)position);
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        var hresult = GetStream().SetSize(checked((ulong)value));
        if (hresult < 0)
        {
            throw new IOException($"IStream::SetSize failed with 0x{hresult:X8}.", HResults.WINCODEC_ERR_STREAMWRITE);
        }
    }

    /// <inheritdoc />
    public override void Flush()
    {
        // Nothing is buffered here; committing the storage is the decision of the owner of the IStream
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        var stream = Interlocked.Exchange(ref _stream, null);
        if (disposing)
        {
            ComRuntime.Release(stream);
        }

        base.Dispose(disposing);
    }

    private IStream GetStream() => _stream ?? throw new ObjectDisposedException(nameof(ComStream));
}
