using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;

namespace WicCodecsSharp.Decoding;

/// <summary>
/// The state a decoder shares with the frames it handed out: the stream and the frames of the image. COM callers may
/// release the decoder before its frames, so the state lives until the last of them is released, and then closes the
/// stream at once.
/// </summary>
internal sealed class DecoderCore
{
    private readonly Stream _stream;
    private int _references = 1;

    /// <summary>Initializes a new instance of the <see cref="DecoderCore"/> class, with one reference.</summary>
    /// <param name="format">The format of the image.</param>
    /// <param name="stream">The encoded image; the core owns it.</param>
    /// <param name="source">The frames of the image; the core owns them.</param>
    public DecoderCore(FormatDescriptor format, Stream stream, FrameSource source)
    {
        Format = format;
        _stream = stream;
        Source = source;
        CodecConfiguration.AddObject();
    }

    /// <summary>Gets the lock that serializes every use of the stream and of the frames.</summary>
    public Lock SyncRoot { get; } = new();

    /// <summary>Gets the format of the image.</summary>
    public FormatDescriptor Format { get; }

    /// <summary>Gets the frames of the image. Use under <see cref="SyncRoot"/>.</summary>
    public FrameSource Source { get; }

    /// <summary>Adds a reference for a COM object that uses the core.</summary>
    public void AddReference() => Interlocked.Increment(ref _references);

    /// <summary>Removes a reference; the last one closes the frames and the stream.</summary>
    public void Release()
    {
        if (Interlocked.Decrement(ref _references) != 0)
        {
            return;
        }

        lock (SyncRoot)
        {
            try
            {
                Source.Dispose();
            }
            finally
            {
                _stream.Dispose();
                CodecConfiguration.RemoveObject();
            }
        }
    }
}
