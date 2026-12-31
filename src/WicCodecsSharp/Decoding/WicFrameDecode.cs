using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Metadata;

namespace WicCodecsSharp.Decoding;

/// <summary>
/// One frame of a decoded image: IWICBitmapFrameDecode, IWICMetadataBlockReader and, for formats that decode at a
/// reduced size, IWICBitmapSourceTransform.
/// </summary>
/// <remarks>
/// The pixels are decoded the first time a caller copies them and are kept, outside the garbage-collected heap, until
/// the frame is released. Callers that copy a frame in bands therefore decode it once.
/// </remarks>
[GeneratedComClass]
internal sealed unsafe partial class WicFrameDecode : IWICBitmapFrameDecode, IWICBitmapSourceTransform, IWICMetadataBlockReader, IComExposedObject
{
    private const double DefaultDpi = 96;
    private const int TransformRotate0 = 0;
    private const int InterpolationNearestNeighbor = 0;
    private const int InterpolationFant = 3;

    /// <summary>The longest side of a thumbnail, in pixels.</summary>
    internal const int ThumbnailSize = 256;

    private static readonly VtableSet s_vtables = VtableSet.Create(
        new ComInterfaceDefinition(WicGuids.IID_IWICBitmapFrameDecode, typeof(IWICBitmapFrameDecode), 11),
        new ComInterfaceDefinition(WicGuids.IID_IWICBitmapSource, typeof(IWICBitmapFrameDecode), 11),
        new ComInterfaceDefinition(WicGuids.IID_IWICMetadataBlockReader, typeof(IWICMetadataBlockReader), 7));

    private static readonly VtableSet s_scalingVtables = VtableSet.Create(
        new ComInterfaceDefinition(WicGuids.IID_IWICBitmapFrameDecode, typeof(IWICBitmapFrameDecode), 11),
        new ComInterfaceDefinition(WicGuids.IID_IWICBitmapSource, typeof(IWICBitmapFrameDecode), 11),
        new ComInterfaceDefinition(WicGuids.IID_IWICMetadataBlockReader, typeof(IWICMetadataBlockReader), 7),
        new ComInterfaceDefinition(WicGuids.IID_IWICBitmapSourceTransform, typeof(IWICBitmapSourceTransform), 7));

    private readonly int _index;
    private readonly FrameDescription _description;
    private readonly bool _supportsScaling;
    private DecoderCore? _core;
    private FramePixels? _pixels;
    private FramePixels? _scaledPixels;
    private (int Width, int Height) _directSize;
    private nint[]? _metadataReaders;

    /// <summary>Initializes a new instance of the <see cref="WicFrameDecode"/> class.</summary>
    /// <param name="core">The state of the decoder; the frame takes a reference on it.</param>
    /// <param name="index">The index of the frame.</param>
    /// <param name="description">The description of the frame.</param>
    /// <param name="supportsScaling">Whether the frame decodes at a reduced size.</param>
    public WicFrameDecode(DecoderCore core, int index, FrameDescription description, bool supportsScaling)
    {
        _core = core;
        _index = index;
        _description = description;
        _supportsScaling = supportsScaling;
        core.AddReference();
    }

    /// <inheritdoc />
    public VtableSet Vtables => _supportsScaling ? s_scalingVtables : s_vtables;

    /// <inheritdoc />
    public void GetSize(uint* width, uint* height)
    {
        ArgumentNullException.ThrowIfNull(width);
        ArgumentNullException.ThrowIfNull(height);
        *width = (uint)_description.Width;
        *height = (uint)_description.Height;
    }

    /// <inheritdoc />
    public void GetPixelFormat(Guid* pixelFormat)
    {
        ArgumentNullException.ThrowIfNull(pixelFormat);
        *pixelFormat = PixelFormatMap.ToWic(_description.PixelFormat);
    }

    /// <inheritdoc />
    public void GetResolution(double* dpiX, double* dpiY)
    {
        ArgumentNullException.ThrowIfNull(dpiX);
        ArgumentNullException.ThrowIfNull(dpiY);
        var resolution = _description.Metadata?.Resolution;
        *dpiX = Dpi(resolution?.HorizontalDpi);
        *dpiY = Dpi(resolution?.VerticalDpi);

        static double Dpi(double? value) => value is { } dpi && double.IsFinite(dpi) && dpi > 0 ? dpi : DefaultDpi;
    }

    /// <inheritdoc />
    public void CopyPalette(nint palette) => throw new WicException(HResults.WINCODEC_ERR_PALETTEUNAVAILABLE);

    /// <inheritdoc />
    public void CopyPixels(WICRect* rect, uint stride, uint bufferSize, byte* buffer)
    {
        var core = GetCore();
        lock (core.SyncRoot)
        {
            if (_pixels is null && TryDecodeDirect(core, rect, _description.Width, _description.Height, stride, bufferSize, buffer))
            {
                return;
            }

            GetPixels(core).CopyTo(rect, stride, bufferSize, buffer);
        }
    }

    /// <inheritdoc />
    public void GetMetadataQueryReader(nint* reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        *reader = 0;

        // WIC builds the query reader on the metadata blocks of this frame. A frame without metadata gives a reader
        // that finds nothing, as the decoders of Windows do: the thumbnail provider of Explorer gives up on a JPEG
        // file whose frame has no query reader
        var blockReader = CodecComWrappers.GetInterface(this, WicGuids.IID_IWICMetadataBlockReader);
        try
        {
            var factory = ComRuntime.CreateFactory();
            try
            {
                factory.CreateQueryReaderFromBlockReader(blockReader, reader);
            }
            finally
            {
                ComRuntime.Release(factory);
            }
        }
        finally
        {
            Marshal.Release(blockReader);
        }
    }

    /// <inheritdoc />
    public void GetColorContexts(uint count, nint* contexts, uint* actualCount)
    {
        ArgumentNullException.ThrowIfNull(actualCount);
        var profile = _description.Metadata?.IccProfile;
        *actualCount = profile is null ? 0u : 1u;
        if (profile is null || count == 0)
        {
            return;
        }

        // The caller created the color contexts; the frame fills the first one with the profile of the image
        ArgumentNullException.ThrowIfNull(contexts);
        var context = ComRuntime.Wrap<IWICColorContext>(contexts[0]);
        try
        {
            var data = profile.Data.Span;
            fixed (byte* pointer = data)
            {
                context.InitializeFromMemory(pointer, (uint)data.Length);
            }
        }
        finally
        {
            ComRuntime.Release(context);
        }
    }

    /// <inheritdoc />
    public void GetThumbnail(nint* thumbnail)
    {
        ArgumentNullException.ThrowIfNull(thumbnail);
        *thumbnail = 0;
        GetCore();

        // The thumbnail is the frame, reduced by the scaler of WIC. The scaler asks the frame to decode at a reduced
        // size where the format can, and nothing is decoded before the scaler asks for a size or for pixels: a JPEG
        // XL file is decoded when it asks for the closest size, as only then is it known whether the file has one.
        // The scaler gives deep, floating-point and CMYK frames in a pixel format of its own
        var source = CodecComWrappers.GetInterface(this, WicGuids.IID_IWICBitmapSource);
        try
        {
            var longestSide = Math.Max(_description.Width, _description.Height);
            if (longestSide <= ThumbnailSize)
            {
                *thumbnail = source;
                source = 0;
                return;
            }

            var width = Math.Max(1, (int)((long)_description.Width * ThumbnailSize / longestSide));
            var height = Math.Max(1, (int)((long)_description.Height * ThumbnailSize / longestSide));
            *thumbnail = CreateScaler(source, width, height);
        }
        finally
        {
            if (source != 0)
            {
                Marshal.Release(source);
            }
        }
    }

    /// <inheritdoc />
    public void CopyPixels(WICRect* rect, uint width, uint height, Guid* destinationFormat, int transform, uint stride, uint bufferSize, byte* buffer)
    {
        if (transform != TransformRotate0)
        {
            throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION, "The frame does not rotate or flip.");
        }

        if (destinationFormat is not null && *destinationFormat != PixelFormatMap.ToWic(_description.PixelFormat))
        {
            throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT, "The frame only decodes to its own pixel format.");
        }

        if (width == 0 || height == 0 || width > (uint)_description.Width || height > (uint)_description.Height)
        {
            throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, "The size is outside the frame.");
        }

        var core = GetCore();
        lock (core.SyncRoot)
        {
            if (width == (uint)_description.Width && height == (uint)_description.Height)
            {
                if (_pixels is null && TryDecodeDirect(core, rect, _description.Width, _description.Height, stride, bufferSize, buffer))
                {
                    return;
                }

                GetPixels(core).CopyTo(rect, stride, bufferSize, buffer);
                return;
            }

            // Callers copy in bands: the reduced frame is kept until another size is asked for
            if (_scaledPixels is null || _scaledPixels.Width != (int)width || _scaledPixels.Height != (int)height)
            {
                if (TryDecodeDirect(core, rect, (int)width, (int)height, stride, bufferSize, buffer))
                {
                    return;
                }

                _scaledPixels?.Dispose();
                _scaledPixels = null;
                var start = Stopwatch.GetTimestamp();
                _scaledPixels = core.Source.DecodeScaled(_index, (int)width, (int)height);
                CodecEventSource.Log.FrameDecoded(core.Format.Key, _index, (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }

            _scaledPixels.CopyTo(rect, stride, bufferSize, buffer);
        }
    }

    /// <inheritdoc />
    public void GetClosestSize(uint* width, uint* height)
    {
        ArgumentNullException.ThrowIfNull(width);
        ArgumentNullException.ThrowIfNull(height);
        var core = GetCore();
        lock (core.SyncRoot)
        {
            var wantedWidth = (int)Math.Min(*width, (uint)_description.Width);
            var wantedHeight = (int)Math.Min(*height, (uint)_description.Height);
            var (closestWidth, closestHeight) = core.Source.GetClosestSize(_index, wantedWidth, wantedHeight);
            *width = (uint)closestWidth;
            *height = (uint)closestHeight;
        }
    }

    /// <inheritdoc />
    public void GetClosestPixelFormat(Guid* destinationFormat)
    {
        ArgumentNullException.ThrowIfNull(destinationFormat);
        *destinationFormat = PixelFormatMap.ToWic(_description.PixelFormat);
    }

    /// <inheritdoc />
    public void DoesSupportTransform(int transform, int* isSupported)
    {
        ArgumentNullException.ThrowIfNull(isSupported);
        *isSupported = transform == TransformRotate0 ? 1 : 0;
    }

    /// <inheritdoc />
    public void GetContainerFormat(Guid* containerFormat)
    {
        ArgumentNullException.ThrowIfNull(containerFormat);
        *containerFormat = GetCore().Format.ContainerFormat;
    }

    /// <inheritdoc />
    public void GetCount(uint* count)
    {
        ArgumentNullException.ThrowIfNull(count);
        *count = 0;
        *count = (uint)GetMetadataReaders().Length;
    }

    /// <inheritdoc />
    public void GetReaderByIndex(uint index, nint* reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        *reader = 0;
        var readers = GetMetadataReaders();
        if (index >= (uint)readers.Length)
        {
            throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, $"The frame has no metadata block {index}.");
        }

        Marshal.AddRef(readers[index]);
        *reader = readers[index];
    }

    /// <inheritdoc />
    public void GetEnumerator(nint* enumerator)
    {
        ArgumentNullException.ThrowIfNull(enumerator);
        *enumerator = 0;
        var result = new ComEnumUnknown(GetMetadataReaders());
        try
        {
            *enumerator = CodecComWrappers.GetInterface(result, WicGuids.IID_IEnumUnknown);
        }
        catch
        {
            result.OnFinalRelease();
            throw;
        }
    }

    /// <inheritdoc />
    public void OnFinalRelease()
    {
        var core = Interlocked.Exchange(ref _core, null);
        if (core is null)
        {
            return;
        }

        try
        {
            lock (core.SyncRoot)
            {
                _pixels?.Dispose();
                _pixels = null;
                _scaledPixels?.Dispose();
                _scaledPixels = null;
                MetadataBlocks.Release(_metadataReaders);
                _metadataReaders = null;
            }
        }
        finally
        {
            core.Release();
        }
    }

    private DecoderCore GetCore() => _core ?? throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The frame was released.");

    // A caller that asks for a whole frame at once gets it decoded straight into its buffer: the frame then needs no
    // memory of its own and no copy, which for the formats that store pixels as they are is most of the work. Nothing
    // is kept, as with the decoders of Windows, which decode again at every call. A caller that comes back for the
    // same size is taken to want more than one copy: its frame is decoded into memory of the frame and kept.
    private bool TryDecodeDirect(DecoderCore core, WICRect* rect, int width, int height, uint stride, uint bufferSize, byte* buffer)
    {
        if (_directSize == (width, height) || stride > int.MaxValue)
        {
            return false;
        }

        if (rect is not null && (rect->X != 0 || rect->Y != 0 || rect->Width != width || rect->Height != height))
        {
            return false;
        }

        FramePixels.ValidateBuffer(width, height, PixelFormats.GetBytesPerPixel(_description.PixelFormat), stride, bufferSize, buffer);
        var start = Stopwatch.GetTimestamp();
        if (!core.Source.TryDecodeInto(_index, width, height, buffer, (int)stride))
        {
            return false;
        }

        _directSize = (width, height);
        CodecEventSource.Log.FrameDecoded(core.Format.Key, _index, (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        return true;
    }

    private FramePixels GetPixels(DecoderCore core)
    {
        if (_pixels is null)
        {
            var start = Stopwatch.GetTimestamp();
            _pixels = core.Source.Decode(_index);
            CodecEventSource.Log.FrameDecoded(core.Format.Key, _index, (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        return _pixels;
    }

    private static nint CreateScaler(nint source, int width, int height)
    {
        var factory = ComRuntime.CreateFactory();
        try
        {
            // Fant averages the pixels it leaves out. The scaler does not offer it for every pixel format
            foreach (var mode in (ReadOnlySpan<int>)[InterpolationFant, InterpolationNearestNeighbor])
            {
                nint pointer;
                factory.CreateBitmapScaler(&pointer);
                var scaler = ComRuntime.Wrap<IWICBitmapScaler>(pointer);
                var initialized = false;
                try
                {
                    scaler.Initialize(source, (uint)width, (uint)height, mode);
                    initialized = true;
                    return pointer;
                }
                catch (Exception e) when (e is COMException or NotSupportedException or ArgumentException or InvalidOperationException)
                {
                    // The next mode is tried
                }
                finally
                {
                    ComRuntime.Release(scaler);
                    if (!initialized)
                    {
                        Marshal.Release(pointer);
                    }
                }
            }
        }
        finally
        {
            ComRuntime.Release(factory);
        }

        throw new WicException(HResults.WINCODEC_ERR_CODECNOTHUMBNAIL, "WIC does not scale the pixel format of the frame.");
    }

    private nint[] GetMetadataReaders()
    {
        var core = GetCore();
        lock (core.SyncRoot)
        {
            return _metadataReaders ??= MetadataBlocks.CreateReaders(_description.Metadata);
        }
    }
}
