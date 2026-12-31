using System.Runtime.InteropServices;

namespace WicCodecsSharp.Interop;

/// <summary>
/// The <see cref="Stream"/> a codec works on: a COM <c>IStream</c> behind a buffer in native memory. A decoder reads
/// through it and an encoder writes through it, so the many small reads and writes of the imaging library become a few
/// calls into the stream of the host, and nothing is allocated on the managed heap.
/// </summary>
/// <remarks>
/// The stream keeps its own position and seeks the <c>IStream</c> before every access: the host is free to move the
/// position of its stream between two calls into the codec. Written bytes stay in the buffer until it is full, until the
/// position moves elsewhere, or until <see cref="Flush"/>; disposing the stream does not write them.
/// <para>
/// A memory stream of the host grows as it is written, and moves what it holds each time it grows: the stream of
/// <c>CreateStreamOnHGlobal</c> by exactly what a write needs, so that 64 MB written in pieces take seconds. An encoder
/// therefore sets <see cref="ReserveAhead"/>: the stream then gives the <c>IStream</c> twice the size of its data
/// whenever the data reaches its end, or the size the encoder expects when it says so with
/// <see cref="ExpectBytes"/>, and <see cref="TrimReservation"/> gives the <c>IStream</c> the size of its data back.
/// </para>
/// </remarks>
internal sealed unsafe class BufferedComStream : Stream
{
    private const uint StreamSeekSet = 0;
    private const uint StreamSeekCurrent = 1;
    private const uint StreamSeekEnd = 2;
    private const uint StatFlagNoName = 1;


    // A stream that outgrows what was reserved gets at most this much more than it holds
    private const long MaxReserveStep = 256 << 20;

    private readonly int _capacity;
    private readonly bool _canSeek;
    private IStream? _stream;
    private byte* _buffer;

    // The position of the next read or write
    private long _position;

    // Read buffer: _readLength bytes of the stream starting at _bufferStart. Write buffer: _writeLength pending bytes
    // that belong at _bufferStart. At most one of the two lengths is not zero.
    private long _bufferStart;
    private int _readLength;
    private int _writeLength;

    // The length of the data, once known. _reserved is the size this class gave the IStream beyond its data, or -1:
    // what lies between the two is not part of the stream. _expectedEnd is where an encoder expects its file to end.
    private long _length = -1;
    private long _reserved = -1;
    private long _expectedEnd;

    /// <summary>Initializes a new instance of the <see cref="BufferedComStream"/> class.</summary>
    /// <param name="pointer">The <c>IStream</c> pointer. A reference is added; the pointer of the caller is not consumed.</param>
    /// <param name="bufferSize">The size of the buffer, in bytes.</param>
    /// <param name="fromStart">
    /// <see langword="true"/> to start at the beginning of the stream, <see langword="false"/> to start at its current position.
    /// </param>
    public BufferedComStream(nint pointer, int bufferSize, bool fromStart)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bufferSize, 16);
        _capacity = bufferSize;
        _stream = ComRuntime.Wrap<IStream>(pointer);
        try
        {
            ulong position;
            _canSeek = _stream.Seek(0, StreamSeekCurrent, &position) >= 0;
            _position = _canSeek && !fromStart ? checked((long)position) : 0;
            _buffer = (byte*)NativeMemory.Alloc((nuint)bufferSize);
        }
        catch
        {
            ComRuntime.Release(_stream);
            _stream = null;
            throw;
        }
    }

    /// <summary>Finalizes an instance of the <see cref="BufferedComStream"/> class.</summary>
    ~BufferedComStream()
    {
        Dispose(false);
    }

    /// <inheritdoc />
    public override bool CanRead => _stream is not null;

    /// <inheritdoc />
    public override bool CanSeek => _stream is not null && _canSeek;

    /// <inheritdoc />
    public override bool CanWrite => _stream is not null;

    /// <summary>
    /// Gets or sets a value indicating whether the stream sizes the <c>IStream</c> ahead of the data written to it.
    /// A host stream that cannot be sized grows by itself, as without the setting.
    /// </summary>
    public bool ReserveAhead { get; set; }

    /// <summary>
    /// Gets the size up to which the stream is not sized ahead, 1 MB unless set: a small file is not worth two more
    /// calls into the host.
    /// </summary>
    public long ReserveThreshold { get; init; } = 1 << 20;

    /// <inheritdoc />
    public override long Length
    {
        get
        {
            // Bytes still in the write buffer may lie beyond the end the IStream knows
            var length = GetLength(GetStream());
            return Math.Max(length, _writeLength > 0 ? _bufferStart + _writeLength : 0);
        }
    }

    /// <inheritdoc />
    public override long Position
    {
        get
        {
            GetStream();
            return _position;
        }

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

        FlushWrites(stream);
        var total = 0;
        while (!buffer.IsEmpty)
        {
            var available = _position >= _bufferStart ? _bufferStart + _readLength - _position : 0;
            if (available > 0)
            {
                var count = (int)Math.Min(available, buffer.Length);
                new ReadOnlySpan<byte>(_buffer + (_position - _bufferStart), count).CopyTo(buffer);
                _position += count;
                total += count;
                buffer = buffer[count..];
                continue;
            }

            if (total > 0)
            {
                // What the buffer held is delivered: like any stream, return it instead of blocking for more
                break;
            }

            if (buffer.Length >= _capacity)
            {
                // A large read goes straight to the memory of the caller
                int read;
                fixed (byte* destination = buffer)
                {
                    read = ReadAt(stream, _position, destination, buffer.Length);
                }

                _position += read;
                return read;
            }

            _readLength = 0;
            _bufferStart = _position;
            _readLength = ReadAt(stream, _position, _buffer, _capacity);
            if (_readLength == 0)
            {
                break;
            }
        }

        return total;
    }

    /// <inheritdoc />
    public override int ReadByte()
    {
        if (_writeLength == 0 && _position >= _bufferStart && _position < _bufferStart + _readLength)
        {
            return _buffer[_position++ - _bufferStart];
        }

        byte value;
        return Read(new Span<byte>(&value, 1)) == 1 ? value : -1;
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    /// <inheritdoc />
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var stream = GetStream();
        if (buffer.IsEmpty)
        {
            return;
        }

        _readLength = 0;
        if (_writeLength > 0 && (_position != _bufferStart + _writeLength || buffer.Length > _capacity - _writeLength))
        {
            FlushWrites(stream);
        }

        if (buffer.Length >= _capacity)
        {
            fixed (byte* source = buffer)
            {
                WriteAt(stream, _position, source, buffer.Length);
            }
        }
        else
        {
            if (_writeLength == 0)
            {
                _bufferStart = _position;
            }

            buffer.CopyTo(new Span<byte>(_buffer + _writeLength, _capacity - _writeLength));
            _writeLength += buffer.Length;
        }

        _position += buffer.Length;
    }

    /// <inheritdoc />
    public override void WriteByte(byte value) => Write(new ReadOnlySpan<byte>(&value, 1));

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        GetStream();
        if (!_canSeek)
        {
            throw new NotSupportedException("The stream of the host cannot seek.");
        }

        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(_position + offset),
            SeekOrigin.End => checked(Length + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin)),
        };

        if (target < 0)
        {
            throw new IOException("An attempt was made to move the position before the beginning of the stream.", HResults.WINCODEC_ERR_STREAMNOTAVAILABLE);
        }

        // The buffers stay: reads near the old position are served from memory, pending writes go out when needed
        _position = target;
        return target;
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        var stream = GetStream();
        FlushWrites(stream, reserve: false);
        _readLength = 0;
        Check(stream.SetSize(checked((ulong)value)), HResults.WINCODEC_ERR_STREAMWRITE, "SetSize");
        _length = value;
        _reserved = -1;
    }

    /// <summary>Writes what is pending. Nothing is reserved for it: who flushes has reached an end.</summary>
    public override void Flush() => FlushWrites(GetStream(), reserve: false);

    /// <summary>
    /// Tells the stream that about this many bytes are written next, from the current position: with
    /// <see cref="ReserveAhead"/> the <c>IStream</c> gets room for them at once instead of growing step by step.
    /// </summary>
    /// <param name="count">The number of bytes; an estimate that should not be too low.</param>
    public void ExpectBytes(long count)
    {
        GetStream();
        _expectedEnd = count > long.MaxValue - _position ? long.MaxValue : Math.Max(_expectedEnd, _position + count);
    }

    /// <summary>
    /// Writes what is pending and gives the <c>IStream</c> the size of its data back, where it was sized ahead. The
    /// stream reserves nothing from here on.
    /// </summary>
    public void TrimReservation()
    {
        var stream = GetStream();
        ReserveAhead = false;
        FlushWrites(stream, reserve: false);
        var reserved = _reserved;
        _reserved = -1;
        if (reserved > _length)
        {
            Check(stream.SetSize((ulong)_length), HResults.WINCODEC_ERR_STREAMWRITE, "SetSize");
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        var stream = Interlocked.Exchange(ref _stream, null);
        if (disposing)
        {
            if (stream is not null && _reserved > _length)
            {
                // An abandoned file: what was reserved for it goes back, and nobody is left to tell if that fails
                _ = stream.SetSize((ulong)_length);
            }

            ComRuntime.Release(stream);
        }

        var buffer = _buffer;
        _buffer = null;
        NativeMemory.Free(buffer);
        base.Dispose(disposing);
    }

    private static void Check(int hresult, int error, string operation)
    {
        if (hresult < 0)
        {
            throw new IOException($"IStream::{operation} failed with 0x{hresult:X8}.", error);
        }
    }

    private IStream GetStream() => _stream ?? throw new ObjectDisposedException(nameof(BufferedComStream));

    // The length of the data in the IStream, without what is still in the write buffer
    private long GetLength(IStream stream)
    {
        if (_length < 0)
        {
            STATSTG stat;
            if (stream.Stat(&stat, StatFlagNoName) >= 0)
            {
                _length = checked((long)stat.cbSize);
            }
            else
            {
                ulong end;
                Check(stream.Seek(0, StreamSeekEnd, &end), HResults.WINCODEC_ERR_STREAMNOTAVAILABLE, "Seek");
                _length = checked((long)end);
            }
        }

        return _length;
    }

    // Gives the IStream room for a write that ends beyond its size, and for what is likely to follow
    private void Reserve(IStream stream, long end)
    {
        if (end <= ReserveThreshold || !_canSeek)
        {
            return;
        }

        var size = Math.Max(GetLength(stream), _reserved);
        if (end <= size && _expectedEnd <= size)
        {
            return;
        }

        // What the encoder announced is taken at its word; a file that outgrows it, or that was not announced, gets
        // twice what it holds
        var wanted = end <= _expectedEnd ? _expectedEnd : end + Math.Min(end, MaxReserveStep);
        if (stream.SetSize((ulong)wanted) < 0)
        {
            // The host cannot size its stream, or not this much: the stream grows by itself from here on
            ReserveAhead = false;
            return;
        }

        _reserved = wanted;
    }

    private int ReadAt(IStream stream, long position, byte* destination, int count)
    {
        if (_reserved >= 0)
        {
            // What was reserved beyond the data is not there to be read
            count = (int)Math.Clamp(_length - position, 0, count);
            if (count == 0)
            {
                return 0;
            }
        }

        if (_canSeek)
        {
            ulong moved;
            Check(stream.Seek(position, StreamSeekSet, &moved), HResults.WINCODEC_ERR_STREAMNOTAVAILABLE, "Seek");
        }

        // IStream::Read may return fewer bytes than asked only at the end of the stream, but be lenient about it
        var total = 0;
        while (total < count)
        {
            uint read = 0;
            Check(stream.Read(destination + total, (uint)(count - total), &read), HResults.WINCODEC_ERR_STREAMREAD, "Read");
            if (read == 0)
            {
                break;
            }

            total += (int)read;
        }

        return total;
    }

    private void WriteAt(IStream stream, long position, byte* source, int count, bool reserve = true)
    {
        if (reserve && ReserveAhead)
        {
            Reserve(stream, position + count);
        }

        if (_canSeek)
        {
            ulong moved;
            Check(stream.Seek(position, StreamSeekSet, &moved), HResults.WINCODEC_ERR_STREAMNOTAVAILABLE, "Seek");
        }

        var remaining = (uint)count;
        while (remaining > 0)
        {
            uint written = 0;
            var hresult = stream.Write(source, remaining, &written);
            if (hresult < 0 || written == 0)
            {
                throw new IOException($"IStream::Write failed with 0x{hresult:X8}.", HResults.WINCODEC_ERR_STREAMWRITE);
            }

            source += written;
            remaining -= written;
        }

        if (_length >= 0)
        {
            _length = Math.Max(_length, position + count);
        }
    }

    private void FlushWrites(IStream stream, bool reserve = true)
    {
        if (_writeLength > 0)
        {
            var count = _writeLength;
            _writeLength = 0;
            WriteAt(stream, _bufferStart, _buffer, count, reserve);
        }
    }
}
