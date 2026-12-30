using System.Diagnostics.Tracing;

namespace WicCodecsSharp.Diagnostics;

/// <summary>
/// The diagnostic log of the codecs: an ETW provider named <c>WicCodecsSharp</c>. Nothing is formatted or written while
/// no session listens, so the log costs a branch per event in the host process.
/// </summary>
/// <remarks>
/// Capture it with any ETW tool, for example
/// <c>logman start wic -p "*WicCodecsSharp" -o wic.etl -ets</c> … <c>logman stop wic -ets</c>, or with
/// <c>dotnet-trace</c> / PerfView and the provider name <c>*WicCodecsSharp</c>.
/// </remarks>
[EventSource(Name = "WicCodecsSharp")]
internal sealed class CodecEventSource : EventSource
{
    /// <summary>Gets the provider.</summary>
    public static CodecEventSource Log { get; } = new();

    /// <summary>A codec object was created by the class factory.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="kind">"Decoder" or "Encoder".</param>
    [Event(1, Level = EventLevel.Verbose, Message = "{0} {1} created")]
    public void CodecCreated(string format, string kind)
    {
        if (IsEnabled(EventLevel.Verbose, EventKeywords.All))
        {
            WriteEvent(1, format, kind);
        }
    }

    /// <summary>A decoder read the header of an image.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="width">The width of the first frame, in pixels.</param>
    /// <param name="height">The height of the first frame, in pixels.</param>
    [Event(2, Level = EventLevel.Informational, Message = "{0} decoder initialized: {1}x{2}")]
    public void DecoderInitialized(string format, int width, int height)
    {
        if (IsEnabled(EventLevel.Informational, EventKeywords.All))
        {
            WriteEvent(2, format, width, height);
        }
    }

    /// <summary>A frame was decoded.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="frame">The index of the frame.</param>
    /// <param name="milliseconds">The time the decode took.</param>
    [Event(3, Level = EventLevel.Informational, Message = "{0} frame {1} decoded in {2} ms")]
    public void FrameDecoded(string format, int frame, int milliseconds)
    {
        if (IsEnabled(EventLevel.Informational, EventKeywords.All))
        {
            WriteEvent(3, format, frame, milliseconds);
        }
    }

    /// <summary>An encoder wrote its image.</summary>
    /// <param name="format">The image format.</param>
    /// <param name="frames">The number of frames written.</param>
    /// <param name="milliseconds">The time the final encode took.</param>
    [Event(4, Level = EventLevel.Informational, Message = "{0} encoder committed {1} frame(s) in {2} ms")]
    public void EncoderCommitted(string format, int frames, int milliseconds)
    {
        if (IsEnabled(EventLevel.Informational, EventKeywords.All))
        {
            WriteEvent(4, format, frames, milliseconds);
        }
    }

    /// <summary>A codec method failed; the HRESULT is the one returned to the caller.</summary>
    /// <param name="hresult">The HRESULT.</param>
    /// <param name="exceptionType">The type of the exception.</param>
    /// <param name="message">The message of the exception.</param>
    [Event(5, Level = EventLevel.Warning, Message = "0x{0:X8} {1}: {2}")]
    public void Failure(int hresult, string exceptionType, string message)
    {
        if (IsEnabled(EventLevel.Warning, EventKeywords.All))
        {
            WriteEvent(5, hresult, exceptionType, message);
        }
    }

    /// <summary>Codecs were registered or unregistered by DllRegisterServer / DllUnregisterServer.</summary>
    /// <param name="action">"Register" or "Unregister".</param>
    /// <param name="scope">"Machine" or "User".</param>
    /// <param name="formats">The number of formats.</param>
    [Event(6, Level = EventLevel.Informational, Message = "{0} ({1}): {2} format(s)")]
    public void Registration(string action, string scope, int formats)
    {
        if (IsEnabled(EventLevel.Informational, EventKeywords.All))
        {
            WriteEvent(6, action, scope, formats);
        }
    }
}
