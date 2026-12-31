using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Decoding;

/// <summary>The WIC decoder of one image format (IWICBitmapDecoder).</summary>
/// <remarks>
/// <c>Initialize</c> reads the header of the image only. Pixels are decoded when a caller copies them from a frame.
/// </remarks>
[GeneratedComClass]
internal sealed unsafe partial class WicDecoder : IWICBitmapDecoder, IComExposedObject
{
    private const uint CapabilityCanDecodeAllImages = 0x2;
    private const uint CapabilityCanEnumerateMetadata = 0x8;
    private const uint CapabilityCanDecodeThumbnail = 0x10;
    private const int StreamBufferSize = 64 * 1024;

    private static readonly VtableSet s_vtables = VtableSet.Create(new ComInterfaceDefinition(WicGuids.IID_IWICBitmapDecoder, typeof(IWICBitmapDecoder), 14));

    private readonly Lock _lock = new();
    private readonly FormatDescriptor _format;
    private DecoderCore? _core;

    /// <summary>Initializes a new instance of the <see cref="WicDecoder"/> class.</summary>
    /// <param name="format">The format the decoder reads.</param>
    public WicDecoder(FormatDescriptor format)
    {
        _format = format;
    }

    /// <inheritdoc />
    public VtableSet Vtables => s_vtables;

    /// <inheritdoc />
    public void QueryCapability(nint stream, uint* capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        *capability = 0;
        if (stream == 0)
        {
            throw new WicException(HResults.E_INVALIDARG);
        }

        // The caller gets its stream back where it was
        using var input = new ComStream(stream);
        var position = input.Position;
        try
        {
            if (FrameSource.Identify(input, ImageIdentifyMode.Header).Format == _format.Format)
            {
                // When several decoders match a file, WIC asks each and keeps the one that answers the most, so
                // everything the frames do is declared: they enumerate their metadata blocks and give a thumbnail.
                // A decoder that answers no more than the PNG decoder of Windows makes WIC keep that one, and WIC
                // then fails to open the file: it initializes the decoder it already asked, which refuses that
                // (observed on Windows 11 24H2).
                *capability = CapabilityCanDecodeAllImages | CapabilityCanEnumerateMetadata | CapabilityCanDecodeThumbnail;
            }
        }
        catch (Exception e) when (e is ImageException or IOException or NotSupportedException)
        {
            // Not an image of this decoder: no capability, and no error either
        }
        finally
        {
            input.Position = position;
        }

        CodecEventSource.Log.CapabilityQueried(_format.Key, *capability);
    }

    /// <inheritdoc />
    public void Initialize(nint stream, int cacheOptions)
    {
        if (stream == 0)
        {
            throw new WicException(HResults.E_INVALIDARG);
        }

        lock (_lock)
        {
            if (_core is not null)
            {
                throw new WicException(HResults.WINCODEC_ERR_WRONGSTATE, "The decoder is already initialized.");
            }

            Stream input = new BufferedComStream(stream, StreamBufferSize, fromStart: true);
            try
            {
                var source = FrameSource.Open(_format, input);
                try
                {
                    _core = new DecoderCore(_format, input, source);
                }
                catch
                {
                    source.Dispose();
                    throw;
                }

                if (CodecEventSource.Log.IsEnabled() && source.FrameCount > 0)
                {
                    var first = source.Describe(0);
                    CodecEventSource.Log.DecoderInitialized(_format.Key, first.Width, first.Height);
                }
            }
            catch
            {
                if (_core is null)
                {
                    input.Dispose();
                }

                throw;
            }
        }
    }

    /// <inheritdoc />
    public void GetContainerFormat(Guid* containerFormat)
    {
        ArgumentNullException.ThrowIfNull(containerFormat);
        *containerFormat = _format.ContainerFormat;
    }

    /// <inheritdoc />
    public void GetDecoderInfo(nint* decoderInfo)
    {
        ArgumentNullException.ThrowIfNull(decoderInfo);
        *decoderInfo = ComponentInfo.Create(_format.DecoderClsid, WicGuids.IID_IWICBitmapDecoderInfo);
    }

    /// <inheritdoc />
    public void CopyPalette(nint palette) => throw new WicException(HResults.WINCODEC_ERR_PALETTEUNAVAILABLE);

    /// <inheritdoc />
    public void GetMetadataQueryReader(nint* reader)
    {
        // Metadata belongs to the frames
        ArgumentNullException.ThrowIfNull(reader);
        *reader = 0;
        throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);
    }

    /// <inheritdoc />
    public void GetPreview(nint* preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        *preview = 0;
        throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);
    }

    /// <inheritdoc />
    public void GetColorContexts(uint count, nint* contexts, uint* actualCount)
    {
        // Color profiles belong to the frames
        if (actualCount is not null)
        {
            *actualCount = 0;
        }

        throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);
    }

    /// <inheritdoc />
    public void GetThumbnail(nint* thumbnail)
    {
        ArgumentNullException.ThrowIfNull(thumbnail);
        *thumbnail = 0;
        throw new WicException(HResults.WINCODEC_ERR_CODECNOTHUMBNAIL);
    }

    /// <inheritdoc />
    public void GetFrameCount(uint* count)
    {
        ArgumentNullException.ThrowIfNull(count);
        *count = 0;
        var core = GetCore();
        lock (core.SyncRoot)
        {
            *count = (uint)core.Source.FrameCount;
        }
    }

    /// <inheritdoc />
    public void GetFrame(uint index, nint* frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        *frame = 0;
        var core = GetCore();
        WicFrameDecode result;
        lock (core.SyncRoot)
        {
            if (index >= (uint)core.Source.FrameCount)
            {
                throw new WicException(HResults.WINCODEC_ERR_FRAMEMISSING, $"The image has no frame {index}.");
            }

            result = new WicFrameDecode(core, (int)index, core.Source.Describe((int)index), core.Source.SupportsScaling);
        }

        try
        {
            *frame = CodecComWrappers.GetInterface(result, WicGuids.IID_IWICBitmapFrameDecode);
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
        DecoderCore? core;
        lock (_lock)
        {
            core = _core;
            _core = null;
        }

        core?.Release();
    }

    private DecoderCore GetCore()
    {
        lock (_lock)
        {
            return _core ?? throw new WicException(HResults.WINCODEC_ERR_NOTINITIALIZED, "The decoder is not initialized.");
        }
    }
}

/// <summary>Access to the component information WIC keeps of the registered codecs.</summary>
internal static unsafe class ComponentInfo
{
    /// <summary>Returns the WIC component information of a codec; it only exists when the codec is registered.</summary>
    /// <param name="clsid">The CLSID of the codec.</param>
    /// <param name="iid">IWICBitmapDecoderInfo or IWICBitmapEncoderInfo.</param>
    /// <returns>An owned interface pointer.</returns>
    public static nint Create(Guid clsid, Guid iid)
    {
        var factory = ComRuntime.CreateFactory();
        try
        {
            nint info;
            factory.CreateComponentInfo(&clsid, &info);
            try
            {
                WicException.ThrowIfFailed(Marshal.QueryInterface(info, in iid, out var result));
                return result;
            }
            finally
            {
                Marshal.Release(info);
            }
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }
}
