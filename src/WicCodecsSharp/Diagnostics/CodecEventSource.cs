using System.Runtime.InteropServices;

namespace WicCodecsSharp.Diagnostics;

/// <summary>
/// The diagnostic log of the codecs: an Event Tracing for Windows (ETW) provider that writes one line of text per event.
/// Nothing is formatted or written while no trace session listens, so the log costs a branch per event in the host
/// process.
/// </summary>
/// <remarks>
/// <para>
/// The provider is registered with the ETW functions of Windows directly. <c>System.Diagnostics.Tracing.EventSource</c>
/// is not supported in a native AOT library, and the codecs are one.
/// </para>
/// <para>
/// Capture the log with any ETW tool, for example
/// <c>logman start wic -p "{5749FF00-7C1E-4B5A-9D3F-5743A9C0D5E1}" -o wic.etl -ets</c>, then
/// <c>logman stop wic -ets</c> and <c>tracerpt wic.etl</c>.
/// </para>
/// </remarks>
internal sealed unsafe partial class CodecEventSource
{
    private const byte LevelWarning = 3;
    private const byte LevelInformational = 4;
    private const byte LevelVerbose = 5;

    private readonly ulong _handle;

    private CodecEventSource()
    {
        try
        {
            var provider = ProviderId;
            ulong handle;
            _handle = EventRegister(&provider, null, null, &handle) == 0 ? handle : 0;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            // No tracing on this system: the codecs work without their log
            _handle = 0;
        }
    }

    /// <summary>Gets the identifier of the ETW provider.</summary>
    public static Guid ProviderId { get; } = new(0x5749FF00, 0x7C1E, 0x4B5A, 0x9D, 0x3F, 0x57, 0x43, 0xA9, 0xC0, 0xD5, 0xE1);

    /// <summary>Gets the provider.</summary>
    public static CodecEventSource Log { get; } = new();

    /// <summary>Gets a value indicating whether a trace session collects the informational events.</summary>
    /// <returns><see langword="true"/> when events are collected.</returns>
    public bool IsEnabled() => IsEnabled(LevelInformational);

    /// <summary>The settings of the codecs were read, when the first codec object of the process was created.</summary>
    /// <param name="threads">The number of threads an image is decoded or encoded on.</param>
    public void Configured(int threads)
    {
        if (IsEnabled(LevelInformational))
        {
            Write(LevelInformational, $"Codecs configured: {threads} thread(s) per image");
        }
    }

    /// <summary>A codec object was created by the class factory.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="kind">"Decoder" or "Encoder".</param>
    public void CodecCreated(string format, string kind)
    {
        if (IsEnabled(LevelVerbose))
        {
            Write(LevelVerbose, $"{format} {kind} created");
        }
    }

    /// <summary>WIC asked a decoder whether it can decode a stream, while choosing a decoder for it.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="capability">The capabilities answered; 0 when the stream is not an image of the format.</param>
    public void CapabilityQueried(string format, uint capability)
    {
        if (IsEnabled(LevelVerbose))
        {
            Write(LevelVerbose, $"{format} decoder asked for its capability: 0x{capability:X}");
        }
    }

    /// <summary>A decoder read the header of an image.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="width">The width of the first frame, in pixels.</param>
    /// <param name="height">The height of the first frame, in pixels.</param>
    public void DecoderInitialized(string format, int width, int height)
    {
        if (IsEnabled(LevelInformational))
        {
            Write(LevelInformational, $"{format} decoder initialized: {width}x{height}");
        }
    }

    /// <summary>A frame was decoded.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="frame">The index of the frame.</param>
    /// <param name="milliseconds">The time the decode took.</param>
    public void FrameDecoded(string format, int frame, int milliseconds)
    {
        if (IsEnabled(LevelInformational))
        {
            Write(LevelInformational, $"{format} frame {frame} decoded in {milliseconds} ms");
        }
    }

    /// <summary>An encoder wrote its image.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="frames">The number of frames written.</param>
    /// <param name="milliseconds">The time from the initialization of the encoder to the end of the file.</param>
    public void EncoderCommitted(string format, int frames, int milliseconds)
    {
        if (IsEnabled(LevelInformational))
        {
            Write(LevelInformational, $"{format} encoder committed {frames} frame(s) in {milliseconds} ms");
        }
    }

    /// <summary>A codec method failed; the HRESULT is the one returned to the caller.</summary>
    /// <param name="hresult">The HRESULT.</param>
    /// <param name="exceptionType">The type of the exception.</param>
    /// <param name="message">The message of the exception.</param>
    public void Failure(int hresult, string exceptionType, string message)
    {
        if (IsEnabled(LevelWarning))
        {
            Write(LevelWarning, $"0x{hresult:X8} {exceptionType}: {message}");
        }
    }

    /// <summary>Codecs were registered or unregistered by DllRegisterServer / DllUnregisterServer.</summary>
    /// <param name="action">"Register" or "Unregister".</param>
    /// <param name="scope">"Machine", "User" or "All".</param>
    /// <param name="formats">The number of formats.</param>
    public void Registration(string action, string scope, int formats)
    {
        if (IsEnabled(LevelInformational))
        {
            Write(LevelInformational, $"{action} ({scope}): {formats} format(s)");
        }
    }

    private bool IsEnabled(byte level) => _handle != 0 && EventProviderEnabled(_handle, level, 0) != 0;

    private void Write(byte level, string message)
    {
        fixed (char* text = message)
        {
            _ = EventWriteString(_handle, level, 0, text);
        }
    }

    [LibraryImport("advapi32.dll")]
    private static partial uint EventRegister(Guid* providerId, void* enableCallback, void* callbackContext, ulong* registrationHandle);

    [LibraryImport("advapi32.dll")]
    private static partial byte EventProviderEnabled(ulong registrationHandle, byte level, ulong keyword);

    [LibraryImport("advapi32.dll")]
    private static partial uint EventWriteString(ulong registrationHandle, byte level, ulong keyword, char* text);
}
