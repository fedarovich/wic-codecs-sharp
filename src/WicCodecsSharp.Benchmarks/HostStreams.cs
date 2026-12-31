using System.Runtime.InteropServices;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Benchmarks;

/// <summary>The stream an application hands an encoder.</summary>
public enum HostStream
{
    /// <summary>A memory stream of the shell (<c>SHCreateMemStream</c>).</summary>
    Memory,

    /// <summary>
    /// A stream on global memory (<c>CreateStreamOnHGlobal</c>), the classic way to encode to memory. It moves all it
    /// holds whenever a write makes it grow.
    /// </summary>
    GlobalMemory,

    /// <summary>A file in the temporary folder (<c>SHCreateStreamOnFileEx</c>).</summary>
    File,
}

/// <summary>Creates the streams of <see cref="HostStream"/>.</summary>
internal static unsafe partial class HostStreams
{
    // STGM_CREATE | STGM_READWRITE
    private const uint CreateReadWrite = 0x1002;
    private const uint FileAttributeNormal = 0x80;

    /// <summary>Gets the file the <see cref="HostStream.File"/> streams write.</summary>
    public static string FilePath { get; } = Path.Combine(Path.GetTempPath(), $"WicCodecsSharp.Benchmarks.{Environment.ProcessId}.bin");

    /// <summary>Creates an empty stream.</summary>
    /// <param name="kind">The kind of stream.</param>
    /// <returns>An owned IStream pointer.</returns>
    public static nint Create(HostStream kind)
    {
        nint stream;
        switch (kind)
        {
            case HostStream.GlobalMemory:
                Marshal.ThrowExceptionForHR(CreateStreamOnHGlobal(0, 1, &stream));
                return stream;

            case HostStream.File:
                Marshal.ThrowExceptionForHR(SHCreateStreamOnFileEx(FilePath, CreateReadWrite, FileAttributeNormal, 1, 0, &stream));
                return stream;

            default:
                return ComRuntime.CreateMemoryStream([]);
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CreateStreamOnHGlobal(nint global, int deleteOnRelease, nint* stream);

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateStreamOnFileEx(string file, uint mode, uint attributes, int create, nint template, nint* stream);
}