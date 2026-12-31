using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Imaging;

/// <summary>The pixels of one frame, in the memory layout of a pixel format the codecs exchange with WIC.</summary>
internal abstract unsafe class FramePixels : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="FramePixels"/> class.</summary>
    protected FramePixels(PixelFormat format, int width, int height)
    {
        Format = format;
        Width = width;
        Height = height;
        BytesPerPixel = PixelFormats.GetBytesPerPixel(format);
    }

    /// <summary>Gets the pixel format.</summary>
    public PixelFormat Format { get; }

    /// <summary>Gets the width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the size of a pixel in bytes.</summary>
    public int BytesPerPixel { get; }

    /// <summary>Copies a rectangle of pixels to a buffer of a COM caller.</summary>
    /// <param name="rect">The rectangle, or <see langword="null"/> for the whole frame.</param>
    /// <param name="stride">The distance between the rows of the buffer, in bytes.</param>
    /// <param name="bufferSize">The size of the buffer, in bytes.</param>
    /// <param name="buffer">The buffer.</param>
    public void CopyTo(WICRect* rect, uint stride, uint bufferSize, byte* buffer)
    {
        int x = 0, y = 0, width = Width, height = Height;
        if (rect is not null)
        {
            (x, y, width, height) = (rect->X, rect->Y, rect->Width, rect->Height);
            if (x < 0 || y < 0 || width <= 0 || height <= 0 || (long)x + width > Width || (long)y + height > Height)
            {
                throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, "The rectangle is outside the frame.");
            }
        }

        ValidateBuffer(width, height, BytesPerPixel, stride, bufferSize, buffer);
        CopyRows(x, y, width, height, buffer, stride);
    }

    /// <summary>Checks that a buffer of a COM caller holds a rectangle of pixels.</summary>
    /// <param name="width">The width of the rectangle, in pixels.</param>
    /// <param name="height">The height of the rectangle, in pixels.</param>
    /// <param name="bytesPerPixel">The size of a pixel in bytes.</param>
    /// <param name="stride">The distance between the rows of the buffer, in bytes.</param>
    /// <param name="bufferSize">The size of the buffer, in bytes.</param>
    /// <param name="buffer">The buffer.</param>
    /// <exception cref="WicException">The stride is smaller than a row, or the buffer is too small.</exception>
    public static void ValidateBuffer(int width, int height, int bytesPerPixel, uint stride, uint bufferSize, byte* buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var rowBytes = (ulong)width * (uint)bytesPerPixel;
        if (stride < rowBytes)
        {
            throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, "The stride is smaller than a row.");
        }

        if (bufferSize < ((ulong)(height - 1) * stride) + rowBytes)
        {
            throw new WicException(HResults.WINCODEC_ERR_INSUFFICIENTBUFFER);
        }
    }

    /// <inheritdoc />
    public abstract void Dispose();

    /// <summary>Copies rows that were validated by <see cref="CopyTo"/>.</summary>
    protected abstract void CopyRows(int x, int y, int width, int height, byte* destination, nuint stride);
}

/// <summary>
/// Pixels in native memory, outside the garbage-collected heap. The memory is wrapped in an image of the library, so
/// decoders write into it and encoders read from it without a copy.
/// </summary>
internal sealed unsafe class NativeFramePixels : FramePixels
{
    private const nuint Alignment = 64;

    private byte* _data;
    private Image? _image;

    private NativeFramePixels(PixelFormat format, int width, int height, byte* data, nuint stride)
        : base(format, width, height)
    {
        _data = data;
        Stride = stride;
        _image = Image.WrapMemory(format, data, width, height, checked((int)stride), release: null, CodecConfiguration.Default);
    }

    /// <summary>Finalizes an instance of the <see cref="NativeFramePixels"/> class: the memory of a frame a caller leaked.</summary>
    ~NativeFramePixels()
    {
        Free();
    }

    /// <summary>Gets the first byte of the first row.</summary>
    public byte* Data => _data is not null ? _data : throw new ObjectDisposedException(nameof(NativeFramePixels));

    /// <summary>Gets the distance between rows, in bytes.</summary>
    public nuint Stride { get; }

    /// <summary>Gets the image of the library whose only frame is this memory.</summary>
    public Image Image => _image ?? throw new ObjectDisposedException(nameof(NativeFramePixels));

    /// <summary>Allocates the pixels of a frame. The memory is not cleared.</summary>
    /// <param name="format">The pixel format.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The frame.</returns>
    public static NativeFramePixels Allocate(PixelFormat format, int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new WicException(HResults.WINCODEC_ERR_IMAGESIZEOUTOFRANGE);
        }

        var stride = checked((nuint)width * (nuint)PixelFormats.GetBytesPerPixel(format));
        var size = checked(stride * (nuint)height);
        var data = (byte*)NativeMemory.AlignedAlloc(size, Alignment);
        try
        {
            return new NativeFramePixels(format, width, height, data, stride);
        }
        catch
        {
            NativeMemory.AlignedFree(data);
            throw;
        }
    }

    /// <summary>
    /// Makes every pixel fully opaque. An encoder of a format without transparency does this to the frames it receives
    /// with an alpha channel, as the inbox encoders of such formats ignore the channel.
    /// </summary>
    public void MakeOpaque()
    {
        var count = (nuint)Width * (nuint)Height;
        switch (Format)
        {
            case PixelFormat.Bgra32 or PixelFormat.Rgba32:
                for (var alpha = Data + 3; count > 0; count--, alpha += 4)
                {
                    *alpha = 0xFF;
                }

                break;

            case PixelFormat.Rgba64 or PixelFormat.RgbaHalf:
                // 0x3C00 is 1.0 as a half-precision float
                var opaque = Format == PixelFormat.Rgba64 ? (ushort)0xFFFF : (ushort)0x3C00;
                for (var alpha = (ushort*)Data + 3; count > 0; count--, alpha += 4)
                {
                    *alpha = opaque;
                }

                break;

            case PixelFormat.RgbaFloat:
                for (var alpha = (float*)Data + 3; count > 0; count--, alpha += 4)
                {
                    *alpha = 1f;
                }

                break;
        }
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        var image = _image;
        _image = null;
        try
        {
            image?.Dispose();
        }
        finally
        {
            Free();
            GC.SuppressFinalize(this);
        }
    }

    /// <inheritdoc />
    protected override void CopyRows(int x, int y, int width, int height, byte* destination, nuint stride)
    {
        var rowBytes = (nuint)width * (nuint)BytesPerPixel;
        var source = Data + ((nuint)y * Stride) + ((nuint)x * (nuint)BytesPerPixel);
        if (rowBytes == Stride && stride == Stride)
        {
            NativeMemory.Copy(source, destination, rowBytes * (nuint)height);
            return;
        }

        for (var row = 0; row < height; row++)
        {
            NativeMemory.Copy(source, destination, rowBytes);
            source += Stride;
            destination += stride;
        }
    }

    private void Free()
    {
        var data = _data;
        _data = null;
        if (data is not null)
        {
            NativeMemory.AlignedFree(data);
        }
    }
}

/// <summary>Pixels of a frame of an image the library decoded into its own memory (pages, representations, cursors).</summary>
internal sealed unsafe class ImageFramePixels : FramePixels
{
    private readonly int _frameIndex;
    private readonly bool _ownsImage;
    private Image? _image;

    /// <summary>Initializes a new instance of the <see cref="ImageFramePixels"/> class.</summary>
    /// <param name="image">The decoded image.</param>
    /// <param name="frameIndex">The frame of the image.</param>
    /// <param name="ownsImage">Whether disposing the pixels disposes the image.</param>
    public ImageFramePixels(Image image, int frameIndex, bool ownsImage)
        : base(image.PixelFormat, image.Width, image.Height)
    {
        _image = image;
        _frameIndex = frameIndex;
        _ownsImage = ownsImage;
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        var image = _image;
        _image = null;
        if (_ownsImage)
        {
            image?.Dispose();
        }
    }

    /// <inheritdoc />
    protected override void CopyRows(int x, int y, int width, int height, byte* destination, nuint stride)
    {
        var image = _image ?? throw new ObjectDisposedException(nameof(ImageFramePixels));
        var request = new CopyRequest
        {
            Offset = x * BytesPerPixel,
            RowBytes = width * BytesPerPixel,
            FirstRow = y,
            RowCount = height,
            Destination = destination,
            Stride = stride,
        };
        image.Frames[_frameIndex].ProcessPixelBytes(request, static (pixels, request) =>
        {
            var destination = request.Destination;
            for (var row = 0; row < request.RowCount; row++)
            {
                pixels.GetRowSpan(request.FirstRow + row).Slice(request.Offset, request.RowBytes).CopyTo(new Span<byte>(destination, request.RowBytes));
                destination += request.Stride;
            }
        });
    }

    private struct CopyRequest
    {
        public int Offset;
        public int RowBytes;
        public int FirstRow;
        public int RowCount;
        public byte* Destination;
        public nuint Stride;
    }
}
