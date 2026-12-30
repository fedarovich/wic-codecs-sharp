using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Metadata;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Encoding;

/// <summary>One frame of an image being encoded (IWICBitmapFrameEncode).</summary>
/// <remarks>
/// The pixels a caller writes go to native memory in the layout of the imaging library, so that the library encodes
/// them in place when the frame is committed.
/// </remarks>
[GeneratedComClass]
internal sealed unsafe partial class WicFrameEncode : IWICBitmapFrameEncode, IComExposedObject
{
    // A source is asked for at most this many bytes at a time, so that the size of a band fits the 32 bits of CopyPixels
    private const ulong MaxBandBytes = 1UL << 30;

    private static readonly VtableSet s_vtables = VtableSet.Create(new ComInterfaceDefinition(WicGuids.IID_IWICBitmapFrameEncode, typeof(IWICBitmapFrameEncode), 14));

    private readonly WicEncoder _encoder;
    private State _state;
    private OptionValues _options = new();
    private int _width;
    private int _height;
    private PixelFormat _pixelFormat;
    private double _dpiX;
    private double _dpiY;
    private byte[]? _colorProfile;
    private NativeFramePixels? _pixels;
    private int _linesWritten;

    /// <summary>Initializes a new instance of the <see cref="WicFrameEncode"/> class.</summary>
    /// <param name="encoder">The encoder the frame belongs to.</param>
    public WicFrameEncode(WicEncoder encoder)
    {
        _encoder = encoder;
    }

    private enum State
    {
        Created,
        Initialized,
        Committed,
        Released,
    }

    /// <inheritdoc />
    public VtableSet Vtables => s_vtables;

    /// <inheritdoc />
    public void Initialize(nint encoderOptions)
    {
        // The property bag is read outside the lock: it is an object of the caller
        var options = encoderOptions != 0 ? EncoderPropertyBag.Read(encoderOptions, _encoder.Format.EncoderOptions) : new OptionValues();
        lock (_encoder.SyncRoot)
        {
            if (_state != State.Created)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The frame is already initialized.");
            }

            // Building the encoder now reports an invalid option here, not when the file is written
            _encoder.Format.EncoderFactory(options);
            _options = options;
            _state = State.Initialized;
        }
    }

    /// <inheritdoc />
    public void SetSize(uint width, uint height)
    {
        lock (_encoder.SyncRoot)
        {
            RequireInitialized();
            RequireNoPixels();
            if (width == 0 || height == 0 || width > int.MaxValue || height > int.MaxValue)
            {
                throw new WicException(HResults.WINCODEC_ERR_IMAGESIZEOUTOFRANGE);
            }

            _width = (int)width;
            _height = (int)height;
        }
    }

    /// <inheritdoc />
    public void SetResolution(double dpiX, double dpiY)
    {
        lock (_encoder.SyncRoot)
        {
            RequireInitialized();
            if (!(dpiX > 0) || !(dpiY > 0) || !double.IsFinite(dpiX) || !double.IsFinite(dpiY))
            {
                throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, "The resolution must be positive.");
            }

            _dpiX = dpiX;
            _dpiY = dpiY;
        }
    }

    /// <inheritdoc />
    public void SetPixelFormat(Guid* pixelFormat)
    {
        ArgumentNullException.ThrowIfNull(pixelFormat);
        lock (_encoder.SyncRoot)
        {
            RequireInitialized();
            RequireNoPixels();

            // The caller proposes a format and gets back the one the encoder takes: its own when the format stores it,
            // otherwise the closest one, which the caller converts to
            _pixelFormat = ChoosePixelFormat(*pixelFormat);
            *pixelFormat = PixelFormatMap.ToWic(_pixelFormat);
        }
    }

    /// <inheritdoc />
    public void SetColorContexts(uint count, nint* contexts)
    {
        var profile = ColorContexts.ReadProfile(count, contexts);
        lock (_encoder.SyncRoot)
        {
            RequireInitialized();
            _colorProfile = profile;
        }
    }

    /// <inheritdoc />
    public void SetPalette(nint palette) => throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION, "The encoder takes no indexed pixels.");

    /// <inheritdoc />
    public void SetThumbnail(nint thumbnail) => throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);

    /// <inheritdoc />
    public void WritePixels(uint lineCount, uint stride, uint bufferSize, byte* pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        lock (_encoder.SyncRoot)
        {
            RequireInitialized();
            if (_width == 0 || _pixelFormat == PixelFormat.Unknown)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The size and the pixel format of the frame must be set before its pixels.");
            }

            if (lineCount == 0)
            {
                throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER);
            }

            if (lineCount > (uint)(_height - _linesWritten))
            {
                throw new WicException(HResults.WINCODEC_ERR_CODECTOOMANYSCANLINES);
            }

            var destination = GetPixels();
            if (stride < destination.Stride)
            {
                throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, "The stride is smaller than a row.");
            }

            if (bufferSize < ((ulong)(lineCount - 1) * stride) + destination.Stride)
            {
                throw new WicException(HResults.WINCODEC_ERR_INSUFFICIENTBUFFER);
            }

            var target = destination.Data + ((nuint)_linesWritten * destination.Stride);
            if (stride == destination.Stride)
            {
                NativeMemory.Copy(pixels, target, destination.Stride * lineCount);
            }
            else
            {
                for (var line = 0u; line < lineCount; line++)
                {
                    NativeMemory.Copy(pixels, target, destination.Stride);
                    pixels += stride;
                    target += destination.Stride;
                }
            }

            _linesWritten += (int)lineCount;
        }
    }

    /// <inheritdoc />
    public void WriteSource(nint source, WICRect* rect)
    {
        if (source == 0)
        {
            throw new WicException(HResults.E_INVALIDARG);
        }

        lock (_encoder.SyncRoot)
        {
            RequireInitialized();
            var bitmap = ComRuntime.Wrap<IWICBitmapSource>(source);
            try
            {
                uint sourceWidth, sourceHeight;
                bitmap.GetSize(&sourceWidth, &sourceHeight);
                var area = rect is not null ? *rect : new WICRect { Width = (int)sourceWidth, Height = (int)sourceHeight };
                if (area.X < 0 || area.Y < 0 || area.Width <= 0 || area.Height <= 0
                    || (long)area.X + area.Width > sourceWidth || (long)area.Y + area.Height > sourceHeight)
                {
                    throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, "The rectangle is outside the source.");
                }

                // What the caller did not set comes from the source
                Guid sourceFormat;
                bitmap.GetPixelFormat(&sourceFormat);
                if (_width == 0)
                {
                    _width = area.Width;
                    _height = area.Height;
                }

                if (_pixelFormat == PixelFormat.Unknown)
                {
                    _pixelFormat = ChoosePixelFormat(sourceFormat);
                }

                if (_dpiX == 0)
                {
                    double dpiX, dpiY;
                    bitmap.GetResolution(&dpiX, &dpiY);
                    if (dpiX > 0 && dpiY > 0 && double.IsFinite(dpiX) && double.IsFinite(dpiY))
                    {
                        _dpiX = dpiX;
                        _dpiY = dpiY;
                    }
                }

                if (area.Width != _width)
                {
                    throw new WicException(HResults.WINCODEC_ERR_SOURCERECTDOESNOTMATCHDIMENSIONS);
                }

                if (area.Height > _height - _linesWritten)
                {
                    throw new WicException(HResults.WINCODEC_ERR_CODECTOOMANYSCANLINES);
                }

                var targetFormat = PixelFormatMap.ToWic(_pixelFormat);
                if (sourceFormat == targetFormat)
                {
                    CopyFrom(bitmap, area);
                    return;
                }

                // WIC converts while it copies: the pixels arrive in the layout of the encoder without an intermediate bitmap
                nint converted;
                WicException.ThrowIfFailed(ComRuntime.WICConvertBitmapSource(&targetFormat, source, &converted));
                var convertedBitmap = ComRuntime.Attach<IWICBitmapSource>(converted);
                try
                {
                    CopyFrom(convertedBitmap, area);
                }
                finally
                {
                    ComRuntime.Release(convertedBitmap);
                }
            }
            finally
            {
                ComRuntime.Release(bitmap);
            }
        }
    }

    /// <inheritdoc />
    public void Commit()
    {
        lock (_encoder.SyncRoot)
        {
            RequireInitialized();
            if (_pixels is null || _linesWritten != _height)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, $"The frame has {_linesWritten} of its {_height} lines.");
            }

            var pixels = _pixels;
            _pixels = null;
            _state = State.Committed;
            if (!_encoder.Format.EncodePixels.HasFlag(PixelCapabilities.Alpha))
            {
                // The format has no transparency: the alpha channel of the pixel format is padding
                pixels.MakeOpaque();
            }

            ApplyMetadata(pixels.Image.Metadata);
            _encoder.CommitFrame(this, new EncodedFrame(pixels, _options));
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
        lock (_encoder.SyncRoot)
        {
            if (_state != State.Committed)
            {
                _encoder.AbandonFrame(this);
            }

            _state = State.Released;
            _pixels?.Dispose();
            _pixels = null;
        }
    }

    private PixelFormat ChoosePixelFormat(in Guid proposed) =>
        _encoder.RequiredPixelFormat ?? PixelFormatMap.ChooseClosest(proposed, _encoder.Format.EncoderPixelFormats);

    private void RequireInitialized()
    {
        switch (_state)
        {
            case State.Created:
                throw new WicException(HResults.WINCODEC_ERR_NOTINITIALIZED, "The frame is not initialized.");
            case State.Committed or State.Released:
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The frame is already committed.");
        }
    }

    private void RequireNoPixels()
    {
        if (_pixels is not null)
        {
            throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The pixels of the frame are already being written.");
        }
    }

    private NativeFramePixels GetPixels() => _pixels ??= NativeFramePixels.Allocate(_pixelFormat, _width, _height);

    private void CopyFrom(IWICBitmapSource bitmap, WICRect area)
    {
        var destination = GetPixels();
        var stride = destination.Stride;
        if (stride > uint.MaxValue)
        {
            throw new WicException(HResults.WINCODEC_ERR_IMAGESIZEOUTOFRANGE);
        }

        var linesPerBand = (int)Math.Clamp(MaxBandBytes / stride, 1, (ulong)area.Height);
        var band = area;
        for (var remaining = area.Height; remaining > 0; remaining -= band.Height)
        {
            band.Height = Math.Min(linesPerBand, remaining);
            var target = destination.Data + ((nuint)_linesWritten * stride);
            bitmap.CopyPixels(&band, (uint)stride, checked((uint)(stride * (nuint)band.Height)), target);
            band.Y += band.Height;
            _linesWritten += band.Height;
        }
    }

    private void ApplyMetadata(ImageMetadata metadata)
    {
        if (_dpiX > 0)
        {
            metadata.Resolution = new ImageResolution(_dpiX, _dpiY);
        }

        var profile = _colorProfile ?? _encoder.ColorProfile;
        if (profile is null)
        {
            return;
        }

        try
        {
            metadata.IccProfile = new IccProfile(new MetadataBlob(profile));
        }
        catch (Exception e) when (e is ImageException or ArgumentException)
        {
            // A profile the library cannot read is left out: it must not cost the caller its image
            CodecEventSource.Log.Failure(ErrorMapper.ToHResult(e), e.GetType().Name, "The color profile was skipped: " + e.Message);
        }
    }
}
