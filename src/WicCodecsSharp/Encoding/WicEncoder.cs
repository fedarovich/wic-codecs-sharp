using System.Diagnostics;
using System.Runtime.InteropServices.Marshalling;
using WicCodecsSharp.Decoding;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Encoding;

/// <summary>The WIC encoder of one image format (IWICBitmapEncoder).</summary>
[GeneratedComClass]
internal sealed unsafe partial class WicEncoder : IWICBitmapEncoder, IComExposedObject
{
    private const int StreamBufferSize = 64 * 1024;

    private static readonly VtableSet s_vtables = VtableSet.Create(new ComInterfaceDefinition(WicGuids.IID_IWICBitmapEncoder, typeof(IWICBitmapEncoder), 13));

    private readonly FormatDescriptor _format;
    private BufferedComStream? _stream;
    private EncodeSession? _session;
    private WicFrameEncode? _openFrame;
    private long _started;
    private bool _committed;

    /// <summary>Initializes a new instance of the <see cref="WicEncoder"/> class.</summary>
    /// <param name="format">The format the encoder writes.</param>
    public WicEncoder(FormatDescriptor format)
    {
        _format = format;
    }

    /// <inheritdoc />
    public VtableSet Vtables => s_vtables;

    /// <summary>Gets the lock shared by the encoder and its frames.</summary>
    public Lock SyncRoot { get; } = new();

    /// <summary>Gets the format the encoder writes.</summary>
    public FormatDescriptor Format => _format;

    /// <summary>Gets the color profile set on the encoder, used by the frames that have none of their own. Use under <see cref="SyncRoot"/>.</summary>
    public byte[]? ColorProfile { get; private set; }

    /// <summary>
    /// Gets the pixel format the next frame must have, or <see langword="null"/> when it is free to choose. Use under <see cref="SyncRoot"/>.
    /// </summary>
    public Meziantou.Framework.Imaging.PixelFormat? RequiredPixelFormat => _session?.RequiredPixelFormat;

    /// <inheritdoc />
    public void Initialize(nint stream, int cacheOption)
    {
        if (stream == 0)
        {
            throw new WicException(HResults.E_INVALIDARG);
        }

        lock (SyncRoot)
        {
            if (_stream is not null || _committed)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The encoder is already initialized.");
            }

            _stream = new BufferedComStream(stream, StreamBufferSize, fromStart: false) { ReserveAhead = true };
            _session = new EncodeSession(_format, _stream);
            _started = Stopwatch.GetTimestamp();
            CodecConfiguration.AddObject();
        }
    }

    /// <inheritdoc />
    public void GetContainerFormat(Guid* containerFormat)
    {
        ArgumentNullException.ThrowIfNull(containerFormat);
        *containerFormat = _format.ContainerFormat;
    }

    /// <inheritdoc />
    public void GetEncoderInfo(nint* encoderInfo)
    {
        ArgumentNullException.ThrowIfNull(encoderInfo);
        *encoderInfo = ComponentInfo.Create(_format.EncoderClsid, WicGuids.IID_IWICBitmapEncoderInfo);
    }

    /// <inheritdoc />
    public void SetColorContexts(uint count, nint* contexts)
    {
        var profile = ColorContexts.ReadProfile(count, contexts);
        lock (SyncRoot)
        {
            GetSession();
            ColorProfile = profile;
        }
    }

    /// <inheritdoc />
    public void SetPalette(nint palette) => throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION, "The encoder takes no indexed pixels.");

    /// <inheritdoc />
    public void SetThumbnail(nint thumbnail) => throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);

    /// <inheritdoc />
    public void SetPreview(nint preview) => throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);

    /// <inheritdoc />
    public void CreateNewFrame(nint* frame, nint* encoderOptions)
    {
        ArgumentNullException.ThrowIfNull(frame);
        *frame = 0;
        if (encoderOptions is not null)
        {
            *encoderOptions = 0;
        }

        lock (SyncRoot)
        {
            var session = GetSession();
            if (_openFrame is not null)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The previous frame is not committed.");
            }

            if (session.HasUncommittedFrame)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "A frame was written and released without being committed.");
            }

            if (!session.AcceptsFrame)
            {
                throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION, $"A {_format.DisplayName} file holds one image.");
            }

            nint bag = 0;
            if (encoderOptions is not null)
            {
                bag = EncoderPropertyBag.Create(_format.EncoderOptions);
            }

            try
            {
                var result = new WicFrameEncode(this);
                *frame = CodecComWrappers.GetInterface(result, WicGuids.IID_IWICBitmapFrameEncode);
                _openFrame = result;
            }
            catch
            {
                if (bag != 0)
                {
                    System.Runtime.InteropServices.Marshal.Release(bag);
                }

                throw;
            }

            if (encoderOptions is not null)
            {
                *encoderOptions = bag;
            }
        }
    }

    /// <inheritdoc />
    public void Commit()
    {
        lock (SyncRoot)
        {
            var session = GetSession();
            if (_openFrame is not null)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The last frame is not committed.");
            }

            try
            {
                session.Complete();

                // The file is whole: the stream of the host gets the size of the file, where more was reserved
                _stream!.TrimReservation();
                CodecEventSource.Log.EncoderCommitted(_format.Key, session.FrameCount, (int)Stopwatch.GetElapsedTime(_started).TotalMilliseconds);
            }
            finally
            {
                // Whatever the outcome, the encoder is done: the stream goes back to its owner now
                Close();
            }
        }
    }

    /// <inheritdoc />
    public void GetMetadataQueryWriter(nint* writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        *writer = 0;
        throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);
    }

    /// <inheritdoc />
    public void OnFinalRelease()
    {
        lock (SyncRoot)
        {
            Close();
        }
    }

    /// <summary>Takes the frame a caller committed. Call under <see cref="SyncRoot"/>.</summary>
    /// <param name="frame">The COM object of the frame.</param>
    /// <param name="content">The pixels and the options of the frame; the encoder owns them from here on.</param>
    public void CommitFrame(WicFrameEncode frame, EncodedFrame content)
    {
        EncodeSession session;
        try
        {
            session = GetSession();
            if (!ReferenceEquals(_openFrame, frame))
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The frame does not belong to the encoder any more.");
            }
        }
        catch
        {
            content.Dispose();
            throw;
        }

        _openFrame = null;
        session.Add(content);
    }

    /// <summary>
    /// Tells whether <see cref="TryWriteFrameDirect"/> would write the frame: the format writes a frame as soon as it
    /// has it. Call under <see cref="SyncRoot"/>.
    /// </summary>
    /// <param name="frame">The COM object of the frame.</param>
    /// <returns><see langword="true"/> when the frame can be written from the memory of its caller.</returns>
    public bool CanWriteFrameDirect(WicFrameEncode frame) => ReferenceEquals(_openFrame, frame) && _session is { CanWriteDirect: true };

    /// <summary>
    /// Writes a frame from pixels that are only there during the call, if the format writes a frame as soon as it has
    /// it. Call under <see cref="SyncRoot"/>.
    /// </summary>
    /// <param name="frame">The COM object of the frame.</param>
    /// <param name="image">The image of the library over the pixels, carrying the metadata of the frame.</param>
    /// <param name="options">The options the caller set on the frame.</param>
    /// <returns><see langword="false"/> when the format holds its frames back: the frame must keep the pixels.</returns>
    public bool TryWriteFrameDirect(WicFrameEncode frame, Meziantou.Framework.Imaging.Image image, OptionValues options)
    {
        var session = GetSession();
        if (!ReferenceEquals(_openFrame, frame) || !session.CanWriteDirect)
        {
            return false;
        }

        session.WriteDirect(image, options);
        return true;
    }

    /// <summary>Takes the commit of a frame written with <see cref="TryWriteFrameDirect"/>. Call under <see cref="SyncRoot"/>.</summary>
    /// <param name="frame">The COM object of the frame.</param>
    public void CommitDirectFrame(WicFrameEncode frame)
    {
        var session = GetSession();
        if (!ReferenceEquals(_openFrame, frame))
        {
            throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The frame does not belong to the encoder any more.");
        }

        _openFrame = null;
        session.CommitDirect();
    }

    /// <summary>Forgets a frame that was released without being committed. Call under <see cref="SyncRoot"/>.</summary>
    /// <param name="frame">The COM object of the frame.</param>
    public void AbandonFrame(WicFrameEncode frame)
    {
        if (ReferenceEquals(_openFrame, frame))
        {
            _openFrame = null;
        }
    }

    private EncodeSession GetSession()
    {
        if (_committed)
        {
            throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The encoder is already committed.");
        }

        return _session ?? throw new WicException(HResults.WINCODEC_ERR_NOTINITIALIZED, "The encoder is not initialized.");
    }

    private void Close()
    {
        _committed = true;
        _openFrame = null;
        var session = _session;
        var stream = _stream;
        _session = null;
        _stream = null;
        if (stream is null)
        {
            return;
        }

        try
        {
            session?.Dispose();
        }
        finally
        {
            try
            {
                stream.Dispose();
            }
            catch (IOException)
            {
                // A failed flush of an abandoned file: nothing left to tell the caller
            }
            finally
            {
                CodecConfiguration.RemoveObject();
            }
        }
    }
}

/// <summary>Reads the color profile out of the color contexts a caller gives an encoder.</summary>
internal static unsafe class ColorContexts
{
    private const int ColorContextProfile = 1;

    /// <summary>Returns the ICC profile of the first color context that holds one.</summary>
    /// <param name="count">The number of color contexts.</param>
    /// <param name="contexts">The IWICColorContext pointers.</param>
    /// <returns>The profile, or <see langword="null"/>.</returns>
    public static byte[]? ReadProfile(uint count, nint* contexts)
    {
        if (count == 0)
        {
            return null;
        }

        ArgumentNullException.ThrowIfNull(contexts);
        for (var i = 0u; i < count; i++)
        {
            if (contexts[i] == 0)
            {
                continue;
            }

            var context = ComRuntime.Wrap<IWICColorContext>(contexts[i]);
            try
            {
                int type;
                context.GetType(&type);
                if (type != ColorContextProfile)
                {
                    continue;
                }

                uint size;
                context.GetProfileBytes(0, null, &size);
                if (size == 0)
                {
                    continue;
                }

                var profile = new byte[size];
                fixed (byte* pointer = profile)
                {
                    context.GetProfileBytes(size, pointer, &size);
                }

                return profile;
            }
            finally
            {
                ComRuntime.Release(context);
            }
        }

        return null;
    }
}
