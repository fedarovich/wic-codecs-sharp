using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Metadata;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Decoding;

/// <summary>What a decoder knows of a frame without decoding its pixels.</summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="PixelFormat">The pixel format the frame decodes to.</param>
/// <param name="Metadata">The metadata of the frame, when the file has some.</param>
internal sealed record FrameDescription(int Width, int Height, PixelFormat PixelFormat, ImageMetadata? Metadata);

/// <summary>
/// The frames of an encoded image. A source hides how the imaging library reads the format: frame by frame, entry by
/// entry or whole. Calls are serialized by the owner of the source (<see cref="DecoderCore"/>).
/// </summary>
internal abstract class FrameSource : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="FrameSource"/> class.</summary>
    /// <param name="format">The format of the image.</param>
    /// <param name="stream">The encoded image; the source reads it but does not own it.</param>
    protected FrameSource(FormatDescriptor format, Stream stream)
    {
        Format = format;
        Stream = stream;
    }

    /// <summary>Gets the number of frames WIC callers see.</summary>
    public abstract int FrameCount { get; }

    /// <summary>Gets a value indicating whether frames can be decoded at a reduced size.</summary>
    public virtual bool SupportsScaling => false;

    /// <summary>Gets the format of the image.</summary>
    protected FormatDescriptor Format { get; }

    /// <summary>Gets the encoded image.</summary>
    protected Stream Stream { get; }

    /// <summary>
    /// Identifies an encoded image and opens its frames. No pixel is decoded.
    /// </summary>
    /// <param name="format">The format of the decoder.</param>
    /// <param name="stream">The encoded image.</param>
    /// <returns>The frames.</returns>
    /// <exception cref="WicException">The stream holds another format than the one of the decoder.</exception>
    public static FrameSource Open(FormatDescriptor format, Stream stream)
    {
        var info = Identify(stream, ImageIdentifyMode.Header);

        // Several formats share a signature (TIFF and DNG, the generic brands of HEIC and AVIF): each decoder only takes
        // the files the library attributes to its own format and leaves the others to the next decoder.
        if (info.Format != format.Format)
        {
            throw new WicException(HResults.WINCODEC_ERR_UNKNOWNIMAGEFORMAT, $"The stream holds a {info.Format} image, not a {format.Format} image.");
        }

        return format.DecodeModel switch
        {
            DecodeModel.Collection => new CollectionFrameSource(format, stream),
            DecodeModel.Whole => new WholeImageFrameSource(format, stream, info),
            _ => new SequentialFrameSource(format, stream, info),
        };
    }

    /// <summary>Reads the description of an encoded image from the start of a stream.</summary>
    /// <param name="stream">The encoded image.</param>
    /// <param name="mode">How much of the file is read.</param>
    /// <returns>The description.</returns>
    public static ImageInfo Identify(Stream stream, ImageIdentifyMode mode)
    {
        stream.Position = 0;
        return Image.Identify(stream, new ImageIdentifyOptions { Configuration = CodecConfiguration.Default, Mode = mode });
    }

    /// <summary>Describes a frame.</summary>
    /// <param name="index">The index of the frame.</param>
    /// <returns>The description.</returns>
    public abstract FrameDescription Describe(int index);

    /// <summary>Decodes a frame at its full size.</summary>
    /// <param name="index">The index of the frame.</param>
    /// <returns>The pixels, owned by the caller.</returns>
    public abstract FramePixels Decode(int index);

    /// <summary>Returns the size the source decodes to when a caller wants a frame of at least a given size.</summary>
    /// <param name="index">The index of the frame.</param>
    /// <param name="width">The width wanted.</param>
    /// <param name="height">The height wanted.</param>
    /// <returns>The closest size the source decodes natively, never smaller than the size wanted unless that exceeds the frame.</returns>
    public virtual (int Width, int Height) GetClosestSize(int index, int width, int height)
    {
        var description = Describe(index);
        return (description.Width, description.Height);
    }

    /// <summary>Decodes a frame at a size returned by <see cref="GetClosestSize"/>.</summary>
    /// <param name="index">The index of the frame.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <returns>The pixels, owned by the caller.</returns>
    public virtual FramePixels DecodeScaled(int index, int width, int height) =>
        throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION, "The format does not decode at a reduced size.");

    /// <summary>
    /// Decodes a frame straight into memory of the caller, at its full size or at a size returned by
    /// <see cref="GetClosestSize"/>, where the source can: no memory is allocated for the frame and nothing is kept.
    /// </summary>
    /// <param name="index">The index of the frame.</param>
    /// <param name="width">The width to decode at.</param>
    /// <param name="height">The height to decode at.</param>
    /// <param name="destination">The first byte of the first row.</param>
    /// <param name="stride">The distance between rows, in bytes; at least a row of pixels.</param>
    /// <returns><see langword="false"/> when the source only decodes into memory of its own; nothing was written then.</returns>
    public virtual unsafe bool TryDecodeInto(int index, int width, int height, byte* destination, int stride) => false;

    /// <inheritdoc />
    public abstract void Dispose();

    /// <summary>Counts the frames of an animation whose header does not give their number.</summary>
    /// <param name="info">The description read from the header.</param>
    /// <returns>The number of frames, at least 1.</returns>
    protected int CountFrames(ImageInfo info)
    {
        if (info.FrameCount is { } count)
        {
            return Math.Max(count, 1);
        }

        if (info.IsAnimated == false)
        {
            return 1;
        }

        try
        {
            return Math.Max(Identify(Stream, ImageIdentifyMode.FullScan).FrameCount ?? 1, 1);
        }
        catch (ImageException)
        {
            // A damaged animation still shows its first frame
            return 1;
        }
    }

    /// <summary>Chooses the pixel format frames decode to.</summary>
    /// <param name="source">The pixel format the library reports for the stored image.</param>
    /// <param name="colorModel">The color model of the stored image.</param>
    /// <param name="bitsPerComponent">The precision of the stored samples.</param>
    /// <returns>A pixel format WIC has a GUID for.</returns>
    protected PixelFormat ChooseTarget(PixelFormat source, ImageColorModel colorModel, int bitsPerComponent)
    {
        // Process colors stay process colors: converting them to RGB is the job of the color management of the caller,
        // which has the profile of the image and of the output device
        if (colorModel is ImageColorModel.Cmyk or ImageColorModel.Ycck && Format.DecodePixels.HasFlag(PixelCapabilities.Cmyk))
        {
            return bitsPerComponent > 8 ? PixelFormat.Cmyk64 : PixelFormat.Cmyk32;
        }

        return PixelFormatMap.GetDecodeTarget(source);
    }

    /// <summary>Returns the decoding options of a pixel format.</summary>
    /// <param name="target">The pixel format frames decode to.</param>
    /// <returns>The options.</returns>
    protected static ImageDecodeOptions CreateDecodeOptions(PixelFormat target) => new()
    {
        Configuration = CodecConfiguration.Default,
        CmykConversion = PixelFormats.IsCmyk(target) ? null : CmykConversionOptions.Default,
    };
}

/// <summary>
/// The frames of a still image or of an animation, read in order by a reader of the library straight into the native
/// memory of the frame that is asked for. Going back to an earlier frame restarts the reader.
/// </summary>
internal sealed class SequentialFrameSource : FrameSource
{
    private readonly FrameDescription _description;
    private readonly int _frameCount;
    private FrameReader? _reader;
    private (int Width, int Height, int ClosestWidth, int ClosestHeight) _closest;
    private Image? _loaded;
    private bool _hasNoReducedSize;

    /// <summary>Initializes a new instance of the <see cref="SequentialFrameSource"/> class.</summary>
    /// <param name="format">The format of the image.</param>
    /// <param name="stream">The encoded image.</param>
    /// <param name="info">The description read from the header.</param>
    public SequentialFrameSource(FormatDescriptor format, Stream stream, ImageInfo info)
        : base(format, stream)
    {
        _description = new FrameDescription(info.Width, info.Height, ChooseTarget(info.PixelFormat, info.ColorModel, info.BitsPerComponent), info.Metadata);
        _frameCount = CountFrames(info);
    }

    /// <inheritdoc />
    public override int FrameCount => _frameCount;

    /// <inheritdoc />
    public override bool SupportsScaling => Format.SupportsScaledDecode;

    /// <inheritdoc />
    public override FrameDescription Describe(int index) => _description;

    /// <inheritdoc />
    public override FramePixels Decode(int index)
    {
        if (TakeLoaded(_description.Width, _description.Height) is { } loaded)
        {
            return loaded;
        }

        var pixels = NativeFramePixels.Allocate(_description.PixelFormat, _description.Width, _description.Height);
        try
        {
            ReadFull(index, pixels.Image);
            return pixels;
        }
        catch
        {
            pixels.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public override unsafe bool TryDecodeInto(int index, int width, int height, byte* destination, int stride)
    {
        var fullSize = width == _description.Width && height == _description.Height;
        if (!fullSize && (!SupportsScaling || Format.ScalesOnlyWhenLoaded))
        {
            return false;
        }

        if (_loaded is not null && _loaded.Width == width && _loaded.Height == height)
        {
            // Already decoded, while finding the size the file reduces to: the frame takes that image
            return false;
        }

        // The library sees the memory of the caller as an image and writes the frame into it
        using var target = Image.WrapMemory(_description.PixelFormat, destination, width, height, stride, release: null, CodecConfiguration.Default);
        if (fullSize)
        {
            ReadFull(index, target);
        }
        else
        {
            ReadScaled(index, width, height, target);
        }

        return true;
    }

    /// <inheritdoc />
    public override (int Width, int Height) GetClosestSize(int index, int width, int height)
    {
        if (!SupportsScaling || (width >= _description.Width && height >= _description.Height))
        {
            return (_description.Width, _description.Height);
        }

        width = Math.Max(width, 1);
        height = Math.Max(height, 1);
        if (_closest.Width != width || _closest.Height != height)
        {
            if (Format.ScalesOnlyWhenLoaded)
            {
                var (closestWidth, closestHeight) = LoadReduced(width, height);
                _closest = (width, height, closestWidth, closestHeight);
            }
            else
            {
                // The library picks the reduction; the header it then reports is the size it will produce
                CloseReader();
                using var reader = OpenReader(new Size(width, height));
                _closest = (width, height, reader.Info.Width, reader.Info.Height);
            }
        }

        return (_closest.ClosestWidth, _closest.ClosestHeight);
    }

    /// <inheritdoc />
    public override FramePixels DecodeScaled(int index, int width, int height)
    {
        if (width == _description.Width && height == _description.Height)
        {
            return Decode(index);
        }

        if (!SupportsScaling)
        {
            return base.DecodeScaled(index, width, height);
        }

        if (Format.ScalesOnlyWhenLoaded)
        {
            var loaded = TakeLoaded(width, height);
            if (loaded is null)
            {
                LoadReduced(width, height);
                loaded = TakeLoaded(width, height);
            }

            return loaded
                ?? throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, $"The frame does not decode at {width}x{height}; ask GetClosestSize for a size it decodes at.");
        }

        var pixels = NativeFramePixels.Allocate(_description.PixelFormat, width, height);
        try
        {
            ReadScaled(index, width, height, pixels.Image);
            return pixels;
        }
        catch
        {
            pixels.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        CloseReader();
        ReleaseLoaded();
    }

    // A format whose reduced size only comes from decoding the file at once (JPEG XL: an eighth of the size, from the
    // low-frequency image of a lossy still image without extra channels) tells the size it reduces to by decoding. The
    // image is kept for the frame, which asks for it next. A file that has no reduced size comes out whole: the frame
    // takes that, so nothing is decoded twice
    private (int Width, int Height) LoadReduced(int width, int height)
    {
        const int Reduction = 8;
        var full = (_description.Width, _description.Height);
        if (_hasNoReducedSize || _frameCount != 1
            || (_description.Width + Reduction - 1) / Reduction < width || (_description.Height + Reduction - 1) / Reduction < height)
        {
            return full;
        }

        CloseReader();
        ReleaseLoaded();
        Stream.Position = 0;
        var target = _description.PixelFormat;
        var image = PixelDispatch.Load(target, Stream, new ImageDecodeOptions
        {
            Configuration = CodecConfiguration.Default,
            TargetSize = new Size(width, height),
            CmykConversion = PixelFormats.IsCmyk(target) ? null : CmykConversionOptions.Default,
        });
        _loaded = image;
        _hasNoReducedSize = (image.Width, image.Height) == full;
        return (image.Width, image.Height);
    }

    private ImageFramePixels? TakeLoaded(int width, int height)
    {
        var image = _loaded;
        if (image is null || image.Width != width || image.Height != height)
        {
            return null;
        }

        // The library decoded into memory of its own, which becomes the store of the frame
        _loaded = null;
        return new ImageFramePixels(image, 0, ownsImage: true);
    }

    private void ReleaseLoaded()
    {
        var image = _loaded;
        _loaded = null;
        image?.Dispose();
    }

    private static void ReadUpTo(FrameReader reader, int index, Image target)
    {
        // The reader composites on a canvas of its own, so the frames before the one wanted can pass through the same memory
        while (reader.FramesRead <= index)
        {
            if (!reader.ReadInto(target))
            {
                throw new WicException(HResults.WINCODEC_ERR_FRAMEMISSING, $"The image has no frame {index}.");
            }
        }
    }

    private void ReadFull(int index, Image target)
    {
        try
        {
            if (_reader is null || _reader.FramesRead > index)
            {
                CloseReader();
                _reader = OpenReader(targetSize: null);
            }

            ReadUpTo(_reader, index, target);
            if (_reader.FramesRead >= _frameCount)
            {
                // Nothing left to read: give back the working memory of the reader now
                CloseReader();
            }
        }
        catch
        {
            CloseReader();
            throw;
        }
    }

    private void ReadScaled(int index, int width, int height, Image target)
    {
        CloseReader();
        using var reader = OpenReader(new Size(width, height));
        if (reader.Info.Width != width || reader.Info.Height != height)
        {
            throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, $"The frame does not decode at {width}x{height}; ask GetClosestSize for a size it decodes at.");
        }

        ReadUpTo(reader, index, target);
    }

    private FrameReader OpenReader(Size? targetSize)
    {
        Stream.Position = 0;
        var target = _description.PixelFormat;
        return FrameReader.Open(target, Stream, new ImageReaderOptions
        {
            Configuration = CodecConfiguration.Default,
            LeaveOpen = true,
            TargetSize = targetSize,
            CmykConversion = PixelFormats.IsCmyk(target) ? null : CmykConversionOptions.Default,
        });
    }

    private void CloseReader()
    {
        var reader = _reader;
        _reader = null;
        reader?.Dispose();
    }
}

/// <summary>
/// The entries of a file that holds independent images: the pages of a TIFF, the sizes of an icon, the surfaces of a
/// texture. Each entry is one WIC frame and decodes on its own.
/// </summary>
internal sealed class CollectionFrameSource : FrameSource
{
    private readonly ImageCollection _collection;
    private readonly FrameDescription?[] _descriptions;

    /// <summary>Initializes a new instance of the <see cref="CollectionFrameSource"/> class.</summary>
    /// <param name="format">The format of the image.</param>
    /// <param name="stream">The encoded image.</param>
    public CollectionFrameSource(FormatDescriptor format, Stream stream)
        : base(format, stream)
    {
        stream.Position = 0;
        _collection = ImageCollection.Load(stream, CodecConfiguration.Default);
        _descriptions = new FrameDescription?[_collection.Count];
    }

    /// <inheritdoc />
    public override int FrameCount => _descriptions.Length;

    /// <inheritdoc />
    public override FrameDescription Describe(int index)
    {
        if (_descriptions[index] is { } description)
        {
            return description;
        }

        var entry = _collection[index];
        var target = ChooseTarget(entry.PixelFormat, entry.ColorModel, entry.BitsPerComponent);
        return _descriptions[index] = new FrameDescription(entry.Size.Width, entry.Size.Height, target, entry.Metadata);
    }

    /// <inheritdoc />
    public override FramePixels Decode(int index)
    {
        var description = Describe(index);
        var image = PixelDispatch.Decode(_collection[index], description.PixelFormat, CreateDecodeOptions(description.PixelFormat));
        if (image.Width != description.Width || image.Height != description.Height)
        {
            image.Dispose();
            throw new WicException(HResults.WINCODEC_ERR_BADIMAGE, "The entry does not have the size its directory announces.");
        }

        // The library decoded into memory of its own: it becomes the store of the frame, a second copy would only cost
        return new ImageFramePixels(image, 0, ownsImage: true);
    }

    /// <inheritdoc />
    public override void Dispose() => _collection.Dispose();
}

/// <summary>
/// The frames of a file the library only reads whole: the steps of an animated cursor, a developed raw photo. The image
/// is decoded when the first frame is asked for.
/// </summary>
internal sealed class WholeImageFrameSource : FrameSource
{
    private readonly FrameDescription _description;
    private readonly int _frameCount;
    private Image? _image;

    /// <summary>Initializes a new instance of the <see cref="WholeImageFrameSource"/> class.</summary>
    /// <param name="format">The format of the image.</param>
    /// <param name="stream">The encoded image.</param>
    /// <param name="info">The description read from the header.</param>
    public WholeImageFrameSource(FormatDescriptor format, Stream stream, ImageInfo info)
        : base(format, stream)
    {
        _description = new FrameDescription(info.Width, info.Height, ChooseTarget(info.PixelFormat, info.ColorModel, info.BitsPerComponent), info.Metadata);
        _frameCount = CountFrames(info);
    }

    /// <inheritdoc />
    public override int FrameCount => _frameCount;

    /// <inheritdoc />
    public override FrameDescription Describe(int index) => _description;

    /// <inheritdoc />
    public override FramePixels Decode(int index)
    {
        var image = _image;
        if (image is null)
        {
            Stream.Position = 0;
            image = PixelDispatch.Load(_description.PixelFormat, Stream, CreateDecodeOptions(_description.PixelFormat));
            if (image.Width != _description.Width || image.Height != _description.Height)
            {
                image.Dispose();
                throw new WicException(HResults.WINCODEC_ERR_BADIMAGE, "The image does not have the size its header announces.");
            }
        }

        if (index >= image.Frames.Count)
        {
            if (_image is null)
            {
                image.Dispose();
            }

            throw new WicException(HResults.WINCODEC_ERR_FRAMEMISSING, $"The image has no frame {index}.");
        }

        if (_frameCount == 1)
        {
            // A single frame takes the image with it, so its memory goes when the frame is released
            return new ImageFramePixels(image, index, ownsImage: true);
        }

        _image = image;
        return new ImageFramePixels(image, index, ownsImage: false);
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        var image = _image;
        _image = null;
        image?.Dispose();
    }
}
