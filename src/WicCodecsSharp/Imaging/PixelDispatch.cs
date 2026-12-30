using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Metadata;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Imaging;

// The imaging library is generic over the pixel type; WIC names pixel formats at run time. The switches below bridge the
// two without reflection (which native AOT could not compile ahead of time): every pixel format the codecs exchange with
// WIC is listed once per operation.

/// <summary>A sequential reader of the frames of an image, in a pixel format chosen at run time.</summary>
internal abstract class FrameReader : IDisposable
{
    /// <summary>Gets the description of the image, as decoded by this reader (a reduced size when one was asked for).</summary>
    public abstract ImageInfo Info { get; }

    /// <summary>Gets the number of frames read so far.</summary>
    public abstract int FramesRead { get; }

    /// <summary>Opens a reader.</summary>
    /// <param name="format">The pixel format of the frames.</param>
    /// <param name="stream">The encoded image.</param>
    /// <param name="options">The options of the reader.</param>
    /// <returns>The reader.</returns>
    public static FrameReader Open(PixelFormat format, Stream stream, ImageReaderOptions options) => format switch
    {
        PixelFormat.Bgra32 => new FrameReader<Bgra32>(stream, options),
        PixelFormat.Rgba32 => new FrameReader<Rgba32>(stream, options),
        PixelFormat.Rgb24 => new FrameReader<Rgb24>(stream, options),
        PixelFormat.Gray8 => new FrameReader<Gray8>(stream, options),
        PixelFormat.Rgba64 => new FrameReader<Rgba64>(stream, options),
        PixelFormat.Rgb48 => new FrameReader<Rgb48>(stream, options),
        PixelFormat.Gray16 => new FrameReader<Gray16>(stream, options),
        PixelFormat.RgbaFloat => new FrameReader<RgbaFloat>(stream, options),
        PixelFormat.RgbaHalf => new FrameReader<RgbaHalf>(stream, options),
        PixelFormat.GrayFloat => new FrameReader<GrayFloat>(stream, options),
        PixelFormat.Cmyk32 => new FrameReader<Cmyk32>(stream, options),
        PixelFormat.Cmyk64 => new FrameReader<Cmyk64>(stream, options),
        _ => throw PixelDispatch.Unsupported(format),
    };

    /// <summary>Reads the next frame, composited on the canvas, into an image of the pixel format of the reader.</summary>
    /// <param name="destination">The image that receives the frame; its metadata receives the timing of the frame.</param>
    /// <returns><see langword="false"/> when the image has no more frames.</returns>
    public abstract bool ReadInto(Image destination);

    /// <inheritdoc />
    public abstract void Dispose();
}

/// <summary>A <see cref="FrameReader"/> for one pixel type.</summary>
/// <typeparam name="TPixel">The pixel type.</typeparam>
internal sealed class FrameReader<TPixel> : FrameReader
    where TPixel : unmanaged
{
    private readonly ImageReader<TPixel> _reader;

    /// <summary>Initializes a new instance of the <see cref="FrameReader{TPixel}"/> class.</summary>
    /// <param name="stream">The encoded image.</param>
    /// <param name="options">The options of the reader.</param>
    public FrameReader(Stream stream, ImageReaderOptions options)
    {
        _reader = Image.OpenReader<TPixel>(stream, options);
    }

    /// <inheritdoc />
    public override ImageInfo Info => _reader.Info;

    /// <inheritdoc />
    public override int FramesRead => _reader.FramesRead;

    /// <inheritdoc />
    public override bool ReadInto(Image destination) => _reader.ReadFrameInto((Image<TPixel>)destination);

    /// <inheritdoc />
    public override void Dispose() => _reader.Dispose();
}

/// <summary>A sequential writer of the frames of an animation, in a pixel format chosen at run time.</summary>
internal abstract class FrameWriter : IDisposable
{
    /// <summary>Creates a writer.</summary>
    /// <param name="format">The pixel format of the frames.</param>
    /// <param name="stream">The stream that receives the encoded image.</param>
    /// <param name="options">The options of the writer.</param>
    /// <returns>The writer.</returns>
    public static FrameWriter Create(PixelFormat format, Stream stream, ImageWriterOptions options) => format switch
    {
        PixelFormat.Bgra32 => new FrameWriter<Bgra32>(stream, options),
        PixelFormat.Rgba32 => new FrameWriter<Rgba32>(stream, options),
        PixelFormat.Rgb24 => new FrameWriter<Rgb24>(stream, options),
        PixelFormat.Gray8 => new FrameWriter<Gray8>(stream, options),
        PixelFormat.Rgba64 => new FrameWriter<Rgba64>(stream, options),
        PixelFormat.Rgb48 => new FrameWriter<Rgb48>(stream, options),
        PixelFormat.Gray16 => new FrameWriter<Gray16>(stream, options),
        PixelFormat.RgbaFloat => new FrameWriter<RgbaFloat>(stream, options),
        PixelFormat.RgbaHalf => new FrameWriter<RgbaHalf>(stream, options),
        PixelFormat.GrayFloat => new FrameWriter<GrayFloat>(stream, options),
        PixelFormat.Cmyk32 => new FrameWriter<Cmyk32>(stream, options),
        PixelFormat.Cmyk64 => new FrameWriter<Cmyk64>(stream, options),
        _ => throw PixelDispatch.Unsupported(format),
    };

    /// <summary>Writes the first frame of an image of the pixel format of the writer.</summary>
    /// <param name="image">The image; the metadata of its frame gives the timing.</param>
    public abstract void Write(Image image);

    /// <summary>Finishes the file. A writer disposed without this call leaves an incomplete file.</summary>
    public abstract void Complete();

    /// <inheritdoc />
    public abstract void Dispose();
}

/// <summary>A <see cref="FrameWriter"/> for one pixel type.</summary>
/// <typeparam name="TPixel">The pixel type.</typeparam>
internal sealed class FrameWriter<TPixel> : FrameWriter
    where TPixel : unmanaged
{
    private readonly ImageWriter<TPixel> _writer;

    /// <summary>Initializes a new instance of the <see cref="FrameWriter{TPixel}"/> class.</summary>
    /// <param name="stream">The stream that receives the encoded image.</param>
    /// <param name="options">The options of the writer.</param>
    public FrameWriter(Stream stream, ImageWriterOptions options)
    {
        _writer = Image.CreateWriter<TPixel>(stream, options);
    }

    /// <inheritdoc />
    public override void Write(Image image) => _writer.WriteFrame(((Image<TPixel>)image).Frames[0]);

    /// <inheritdoc />
    public override void Complete() => _writer.Complete();

    /// <inheritdoc />
    public override void Dispose() => _writer.Dispose();
}

/// <summary>Calls of the generic entry points of the imaging library with a pixel format chosen at run time.</summary>
internal static class PixelDispatch
{
    /// <summary>Decodes a whole image, with every frame.</summary>
    /// <param name="format">The pixel format of the result.</param>
    /// <param name="stream">The encoded image.</param>
    /// <param name="options">The decoding options.</param>
    /// <returns>The image.</returns>
    public static Image Load(PixelFormat format, Stream stream, ImageDecodeOptions options) => format switch
    {
        PixelFormat.Bgra32 => Image.Load<Bgra32>(stream, options),
        PixelFormat.Rgba32 => Image.Load<Rgba32>(stream, options),
        PixelFormat.Rgb24 => Image.Load<Rgb24>(stream, options),
        PixelFormat.Gray8 => Image.Load<Gray8>(stream, options),
        PixelFormat.Rgba64 => Image.Load<Rgba64>(stream, options),
        PixelFormat.Rgb48 => Image.Load<Rgb48>(stream, options),
        PixelFormat.Gray16 => Image.Load<Gray16>(stream, options),
        PixelFormat.RgbaFloat => Image.Load<RgbaFloat>(stream, options),
        PixelFormat.RgbaHalf => Image.Load<RgbaHalf>(stream, options),
        PixelFormat.GrayFloat => Image.Load<GrayFloat>(stream, options),
        PixelFormat.Cmyk32 => Image.Load<Cmyk32>(stream, options),
        PixelFormat.Cmyk64 => Image.Load<Cmyk64>(stream, options),
        _ => throw Unsupported(format),
    };

    /// <summary>Decodes one entry of a collection (a page, a representation, a texture surface).</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="format">The pixel format of the result.</param>
    /// <param name="options">The decoding options.</param>
    /// <returns>The image.</returns>
    public static Image Decode(ImageCollectionEntry entry, PixelFormat format, ImageDecodeOptions options) => format switch
    {
        PixelFormat.Bgra32 => entry.Decode<Bgra32>(options),
        PixelFormat.Rgba32 => entry.Decode<Rgba32>(options),
        PixelFormat.Rgb24 => entry.Decode<Rgb24>(options),
        PixelFormat.Gray8 => entry.Decode<Gray8>(options),
        PixelFormat.Rgba64 => entry.Decode<Rgba64>(options),
        PixelFormat.Rgb48 => entry.Decode<Rgb48>(options),
        PixelFormat.Gray16 => entry.Decode<Gray16>(options),
        PixelFormat.RgbaFloat => entry.Decode<RgbaFloat>(options),
        PixelFormat.RgbaHalf => entry.Decode<RgbaHalf>(options),
        PixelFormat.GrayFloat => entry.Decode<GrayFloat>(options),
        PixelFormat.Cmyk32 => entry.Decode<Cmyk32>(options),
        PixelFormat.Cmyk64 => entry.Decode<Cmyk64>(options),
        _ => throw Unsupported(format),
    };

    /// <summary>Copies the metadata of a frame (its timing, the hotspot of a cursor) to the frame of an image.</summary>
    /// <param name="image">The image whose first frame receives the metadata.</param>
    /// <param name="duration">The time the frame is shown, or <see langword="null"/> to leave it.</param>
    public static void SetFrameDuration(Image image, FrameDuration? duration)
    {
        if (duration is { } value)
        {
            image.Frames[0].Metadata.Duration = value;
        }
    }

    /// <summary>Returns the error of a pixel format the codecs do not exchange with WIC.</summary>
    /// <param name="format">The pixel format.</param>
    /// <returns>The exception to throw.</returns>
    public static WicException Unsupported(PixelFormat format) =>
        new(HResults.WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT, $"The codecs do not exchange {format} pixels with WIC.");
}
