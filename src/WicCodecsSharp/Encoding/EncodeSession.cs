using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Metadata;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Encoding;

/// <summary>A frame a caller committed: its pixels, in native memory, and the options of its property bag.</summary>
internal sealed class EncodedFrame : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="EncodedFrame"/> class.</summary>
    /// <param name="pixels">The pixels; the frame owns them. Their image carries the metadata of the frame.</param>
    /// <param name="options">The options the caller set on the frame.</param>
    public EncodedFrame(NativeFramePixels pixels, OptionValues options)
    {
        Pixels = pixels;
        Options = options;
    }

    /// <summary>Gets the pixels.</summary>
    public NativeFramePixels Pixels { get; }

    /// <summary>Gets the options the caller set on the frame.</summary>
    public OptionValues Options { get; }

    /// <summary>Gets the image of the library over the pixels.</summary>
    public Image Image => Pixels.Image;

    /// <inheritdoc />
    public void Dispose() => Pixels.Dispose();
}

/// <summary>
/// Turns the frames given to an encoder into a file. Frames are written as early as the format allows and their
/// memory is released as soon as they are written:
/// <list type="bullet">
/// <item>a format with one image per file is written when its frame is committed, or already when its pixels arrive,
/// if they arrive in one piece: the frame is then written from the memory of the caller and never copied;</item>
/// <item>an animation that can be streamed keeps its first frame (a file with a single frame is written as a still
/// image, not as an animation of one frame) and then writes every frame as it arrives;</item>
/// <item>an animation whose frame count precedes its data, and a collection, keep their frames until the encoder commits.</item>
/// </list>
/// The options of the file (compression, quality, number of plays) are the ones of the first frame.
/// </summary>
internal sealed class EncodeSession : IDisposable
{
    // A file that stores its pixels as they are has little else: a header, a palette, the padding of its rows
    private const long UncompressedFileOverhead = 64 * 1024;

    private readonly FormatDescriptor _format;
    private readonly BufferedComStream _stream;
    private readonly List<EncodedFrame> _pending = [];
    private FrameWriter? _writer;
    private PixelFormat _writerFormat;
    private Size _writerSize;
    private bool _completed;

    // A frame was written from the memory of its caller and is not committed yet
    private bool _directPending;

    /// <summary>Initializes a new instance of the <see cref="EncodeSession"/> class.</summary>
    /// <param name="format">The format to write.</param>
    /// <param name="stream">The stream that receives the file; the session does not own it.</param>
    public EncodeSession(FormatDescriptor format, BufferedComStream stream)
    {
        _format = format;
        _stream = stream;
    }

    /// <summary>Gets the number of frames committed so far.</summary>
    public int FrameCount { get; private set; }

    /// <summary>Gets a value indicating whether the format takes another frame.</summary>
    public bool AcceptsFrame => !_completed && !_directPending && (FrameCount == 0 || _format.EncodeModel != EncodeModel.Single);

    /// <summary>
    /// Gets a value indicating whether the next frame can be written with <see cref="WriteDirect"/>: the format writes a
    /// frame as soon as it has it.
    /// </summary>
    public bool CanWriteDirect => AcceptsFrame && _format.EncodeModel == EncodeModel.Single;

    /// <summary>
    /// Gets a value indicating whether a frame was written with <see cref="WriteDirect"/> and is not committed: the
    /// file has its pixels already, so the session takes no other frame.
    /// </summary>
    public bool HasUncommittedFrame => _directPending;

    /// <summary>
    /// Gets the pixel format the next frame must have, or <see langword="null"/> when it is free to choose: the frames of
    /// an animation share the pixel format of the first.
    /// </summary>
    public PixelFormat? RequiredPixelFormat
    {
        get
        {
            if (_format.EncodeModel is not (EncodeModel.AnimationStreamed or EncodeModel.AnimationBuffered))
            {
                return null;
            }

            return _writer is not null ? _writerFormat : _pending.Count > 0 ? _pending[0].Pixels.Format : null;
        }
    }

    /// <summary>
    /// Writes a frame from pixels that are only there during the call: the memory a caller passed to the encoder. The
    /// frame counts once <see cref="CommitDirect"/> is called; until then the session takes no other frame.
    /// </summary>
    /// <param name="image">The image of the library over the pixels, carrying the metadata of the frame.</param>
    /// <param name="options">The options the caller set on the frame.</param>
    public void WriteDirect(Image image, OptionValues options)
    {
        if (!CanWriteDirect)
        {
            throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The frame cannot be written yet.");
        }

        // Whatever happens now, the stream has part of a frame: the session is done with frames
        _directPending = true;
        SaveSingle(image, options);
    }

    /// <summary>Counts the frame written with <see cref="WriteDirect"/>: its caller committed it.</summary>
    public void CommitDirect()
    {
        if (!_directPending || _completed)
        {
            throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "No frame is waiting to be committed.");
        }

        _directPending = false;
        FrameCount++;
    }

    /// <summary>Takes a committed frame. The session owns it from here on, whatever happens.</summary>
    /// <param name="frame">The frame.</param>
    public void Add(EncodedFrame frame)
    {
        try
        {
            if (!AcceptsFrame)
            {
                throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION, $"A {_format.DisplayName} file holds one image.");
            }

            switch (_format.EncodeModel)
            {
                case EncodeModel.Single:
                    SaveSingle(frame.Image, frame.Options);
                    frame.Dispose();
                    break;

                case EncodeModel.AnimationStreamed when _writer is not null:
                    WriteFrame(_writer, frame);
                    frame.Dispose();
                    break;

                case EncodeModel.AnimationStreamed when _pending.Count == 1:
                    // A second frame: the file is an animation after all
                    var first = _pending[0];
                    CheckSameShape(first.Pixels.Format, first.Image.Size, frame);
                    _writer = CreateWriter(first, expectedFrameCount: null);
                    WriteFrame(_writer, first);
                    _pending.Clear();
                    first.Dispose();
                    WriteFrame(_writer, frame);
                    frame.Dispose();
                    break;

                default:
                    if (_pending.Count > 0 && _format.EncodeModel == EncodeModel.AnimationBuffered)
                    {
                        CheckSameShape(_pending[0].Pixels.Format, _pending[0].Image.Size, frame);
                    }

                    _pending.Add(frame);
                    break;
            }

            FrameCount++;
        }
        catch
        {
            frame.Dispose();
            throw;
        }
    }

    /// <summary>Writes what is still held and finishes the file.</summary>
    public void Complete()
    {
        if (_completed)
        {
            throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The encoder is already committed.");
        }

        if (FrameCount == 0)
        {
            throw new WicException(HResults.WINCODEC_ERR_FRAMEMISSING, "No frame was committed.");
        }

        _completed = true;
        if (_writer is not null)
        {
            _writer.Complete();
        }
        else if (_pending.Count == 1)
        {
            SaveSingle(_pending[0].Image, _pending[0].Options);
        }
        else if (_pending.Count > 1)
        {
            if (_format.EncodeModel == EncodeModel.Collection)
            {
                SaveCollection();
            }
            else
            {
                _writer = CreateWriter(_pending[0], _pending.Count);
                foreach (var frame in _pending)
                {
                    WriteFrame(_writer, frame);
                }

                _writer.Complete();
            }
        }

        ReleaseFrames();
        _stream.Flush();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _completed = true;
        ReleaseFrames();
    }

    private void ReleaseFrames()
    {
        var writer = _writer;
        _writer = null;
        try
        {
            writer?.Dispose();
        }
        finally
        {
            foreach (var frame in _pending)
            {
                frame.Dispose();
            }

            _pending.Clear();
        }
    }

    private void SaveSingle(Image image, OptionValues options)
    {
        ApplyFrameMetadata(image, options);
        ExpectPixels(image);
        options.ImageSize = image.Size;
        image.Save(_stream, _format.EncoderFactory(options));
    }

    // Tells the stream how much a format that stores pixels as they are is about to write, so that the stream of the
    // host is sized once. An option that compresses after all makes the file smaller than announced, which costs nothing.
    private void ExpectPixels(params ReadOnlySpan<Image> images)
    {
        if (!_format.StoresPixelsUncompressed)
        {
            return;
        }

        var total = UncompressedFileOverhead;
        foreach (var image in images)
        {
            // Rows may be padded to four bytes
            var row = (((long)image.Width * PixelFormats.GetBytesPerPixel(image.PixelFormat)) + 3) & ~3L;
            total = checked(total + (row * image.Height));
        }

        _stream.ExpectBytes(total);
    }

    private void SaveCollection()
    {
        using var collection = ImageCollection.Create(_format.CollectionKind, CodecConfiguration.Default);
        var sameSize = true;
        var images = new Image[_pending.Count];
        for (var i = 0; i < images.Length; i++)
        {
            images[i] = _pending[i].Image;
            sameSize &= images[i].Size == images[0].Size;
        }

        ExpectPixels(images);

        for (var i = 0; i < _pending.Count; i++)
        {
            var frame = _pending[i];
            if (_format.CollectionKind == ImageCollectionKind.TextureSurfaces)
            {
                // Surfaces of one size are the layers of an array; surfaces that shrink are the levels of a mipmap chain
                collection.Add(frame.Image, sameSize ? new TextureSurface(arrayIndex: i) : new TextureSurface(mipLevel: i));
            }
            else if (_format.SupportsHotspot)
            {
                var hotspot = HotspotOptions.Read(frame.Options);
                collection.Add(frame.Image, new Point(hotspot.X, hotspot.Y));
            }
            else
            {
                collection.Add(frame.Image);
            }
        }

        collection.Save(_stream, _format.EncoderFactory(_pending[0].Options));
    }

    private FrameWriter CreateWriter(EncodedFrame first, int? expectedFrameCount)
    {
        var animation = AnimationOptions.Read(first.Options, _format.SupportsLoopCount);
        _writerFormat = first.Pixels.Format;
        _writerSize = first.Image.Size;
        return FrameWriter.Create(_writerFormat, _stream, new ImageWriterOptions(_writerSize)
        {
            Encoder = _format.EncoderFactory(first.Options),
            ExpectedFrameCount = expectedFrameCount,
            Metadata = first.Image.Metadata,
            Animation = new AnimationMetadata { TotalPlays = animation.TotalPlays == 0 ? null : (int)Math.Min(animation.TotalPlays, int.MaxValue) },
            Configuration = CodecConfiguration.Default,
            LeaveOpen = true,
        });
    }

    private void WriteFrame(FrameWriter writer, EncodedFrame frame)
    {
        CheckSameShape(_writerFormat, _writerSize, frame);
        ApplyFrameMetadata(frame.Image, frame.Options);
        writer.Write(frame.Image);
    }

    private void ApplyFrameMetadata(Image image, OptionValues options)
    {
        var metadata = image.Frames[0].Metadata;
        if (_format.SupportsAnimation)
        {
            metadata.Duration = FrameDuration.FromMilliseconds(AnimationOptions.Read(options, _format.SupportsLoopCount).DurationMilliseconds);
        }

        if (_format.SupportsHotspot)
        {
            var hotspot = HotspotOptions.Read(options);
            metadata.Hotspot = new Point(hotspot.X, hotspot.Y);
        }
    }

    private static void CheckSameShape(PixelFormat format, Size size, EncodedFrame frame)
    {
        if (frame.Pixels.Format != format)
        {
            throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT, "The frames of an animation share the pixel format of the first frame.");
        }

        if (frame.Image.Size != size)
        {
            throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, "The frames of an animation have the size of the first frame.");
        }
    }
}
