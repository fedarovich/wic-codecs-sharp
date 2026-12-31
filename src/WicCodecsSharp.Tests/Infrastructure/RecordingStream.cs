using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Tests.Infrastructure;

/// <summary>What the whole test run needs before the first codec object exists.</summary>
internal static class TestSetup
{
    /// <summary>The number of threads the codecs get in the tests, where the machine has that many processors.</summary>
    public const int Threads = 4;

    // Checked by the analyzers for libraries; the tests are a program
#pragma warning disable CA2255
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize()
    {
        // The codecs read their settings once per process. Several threads whatever the machine that runs the tests,
        // unless the run asks for its own number
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(CodecSettings.ThreadsVariable)))
        {
            Environment.SetEnvironmentVariable(CodecSettings.ThreadsVariable, Threads.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}

/// <summary>
/// A stream of an application, implemented in the test: memory behind the COM interface, which notes the threads that
/// call it. Most streams of applications may only be called on the thread that handed them to the codec.
/// </summary>
[GeneratedComClass]
internal sealed unsafe partial class RecordingStream : IStream
{
    private const int S_OK = 0;
    private const int S_FALSE = 1;
    private const int E_NOTIMPL = unchecked((int)0x80004001);
    private const int STG_E_INVALIDFUNCTION = unchecked((int)0x80030001);

    private static readonly StrategyBasedComWrappers s_wrappers = new();

    private readonly MemoryStream _data = new();
    private readonly HashSet<int> _threads = [];

    /// <summary>Initializes a new instance of the <see cref="RecordingStream"/> class.</summary>
    /// <param name="data">The bytes the stream holds at first.</param>
    public RecordingStream(ReadOnlySpan<byte> data = default)
    {
        _data.Write(data);
        _data.Position = 0;
    }

    /// <summary>Gets the managed identifiers of the threads that called the stream.</summary>
    public int[] Threads
    {
        get
        {
            lock (_threads)
            {
                return [.. _threads.Order()];
            }
        }
    }

    /// <summary>Returns the bytes of the stream.</summary>
    public byte[] ToArray()
    {
        lock (_threads)
        {
            return _data.ToArray();
        }
    }

    /// <summary>Returns the stream as a COM object.</summary>
    /// <returns>An owned <c>IStream</c> pointer.</returns>
    public nint GetPointer()
    {
        var unknown = s_wrappers.GetOrCreateComInterfaceForObject(this, CreateComInterfaceFlags.None);
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in WicGuids.IID_IStream, out var stream));
            return stream;
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }

    /// <inheritdoc />
    public int Read(void* pv, uint cb, uint* pcbRead)
    {
        lock (_threads)
        {
            Note();
            var read = _data.Read(new Span<byte>(pv, checked((int)cb)));
            if (pcbRead is not null)
            {
                *pcbRead = (uint)read;
            }

            return read == cb ? S_OK : S_FALSE;
        }
    }

    /// <inheritdoc />
    public int Write(void* pv, uint cb, uint* pcbWritten)
    {
        lock (_threads)
        {
            Note();
            _data.Write(new ReadOnlySpan<byte>(pv, checked((int)cb)));
            if (pcbWritten is not null)
            {
                *pcbWritten = cb;
            }

            return S_OK;
        }
    }

    /// <inheritdoc />
    public int Seek(long dlibMove, uint dwOrigin, ulong* plibNewPosition)
    {
        lock (_threads)
        {
            Note();
            var position = dwOrigin switch
            {
                0 => dlibMove,
                1 => _data.Position + dlibMove,
                2 => _data.Length + dlibMove,
                _ => -1,
            };
            if (position < 0)
            {
                return STG_E_INVALIDFUNCTION;
            }

            _data.Position = position;
            if (plibNewPosition is not null)
            {
                *plibNewPosition = (ulong)position;
            }

            return S_OK;
        }
    }

    /// <inheritdoc />
    public int SetSize(ulong libNewSize)
    {
        lock (_threads)
        {
            Note();
            _data.SetLength(checked((long)libNewSize));
            return S_OK;
        }
    }

    /// <inheritdoc />
    public int CopyTo(nint pstm, ulong cb, ulong* pcbRead, ulong* pcbWritten) => NotImplemented();

    /// <inheritdoc />
    public int Commit(uint grfCommitFlags)
    {
        lock (_threads)
        {
            Note();
            return S_OK;
        }
    }

    /// <inheritdoc />
    public int Revert() => NotImplemented();

    /// <inheritdoc />
    public int LockRegion(ulong libOffset, ulong cb, uint dwLockType) => NotImplemented();

    /// <inheritdoc />
    public int UnlockRegion(ulong libOffset, ulong cb, uint dwLockType) => NotImplemented();

    /// <inheritdoc />
    public int Stat(STATSTG* pstatstg, uint grfStatFlag)
    {
        lock (_threads)
        {
            Note();
            *pstatstg = new STATSTG { type = 2, cbSize = (ulong)_data.Length };
            return S_OK;
        }
    }

    /// <inheritdoc />
    public int Clone(nint* ppstm) => NotImplemented();

    private int NotImplemented()
    {
        lock (_threads)
        {
            Note();
            return E_NOTIMPL;
        }
    }

    private void Note() => _threads.Add(Environment.CurrentManagedThreadId);
}
