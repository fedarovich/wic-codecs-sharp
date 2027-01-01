using System.Globalization;
using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// Drives codecs the way a WIC application does: through their COM interfaces, with pixels in native memory. The codecs
/// of this project come from the JIT-compiled assembly, or from a published native AOT DLL when the environment variable
/// <c>WICCODECSSHARP_NATIVE_DLL</c> holds its path. The codecs of Windows come from the WIC factory.
/// </summary>
internal static unsafe class WicDriver
{
    /// <summary>The widest pixel WIC has: buffers use this stride so any pixel format fits.</summary>
    public const int MaxBytesPerPixel = 16;

    private static readonly Guid s_vendorMicrosoft = new("F0E749CA-EDEF-4589-A73A-EE0E626A2A2B");

    private static readonly delegate* unmanaged[Stdcall]<Guid*, Guid*, nint*, int> s_getClassObject = LoadNative();

    /// <summary>Creates a codec of this project.</summary>
    /// <param name="clsid">The CLSID of a decoder or of an encoder.</param>
    /// <param name="iid">The interface to return.</param>
    /// <returns>An owned interface pointer.</returns>
    public static nint CreateCodec(Guid clsid, Guid iid)
    {
        var factoryIid = WicGuids.IID_IClassFactory;
        nint pointer;
        var hresult = s_getClassObject is not null ? s_getClassObject(&clsid, &factoryIid, &pointer) : Exports.GetClassObject(&clsid, &factoryIid, &pointer);
        Marshal.ThrowExceptionForHR(hresult);
        var factory = ComRuntime.Attach<IClassFactory>(pointer);
        try
        {
            nint result;
            factory.CreateInstance(0, &iid, &result);
            return result;
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    /// <summary>Creates the decoder Windows ships for a container format.</summary>
    /// <param name="containerFormat">The container format.</param>
    /// <returns>An owned IWICBitmapDecoder pointer.</returns>
    public static nint CreateInboxDecoder(Guid containerFormat)
    {
        var factory = ComRuntime.CreateFactory();
        try
        {
            var vendor = s_vendorMicrosoft;
            nint decoder;
            factory.CreateDecoder(&containerFormat, &vendor, &decoder);
            return decoder;
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    /// <summary>Creates the encoder Windows ships for a container format.</summary>
    /// <param name="containerFormat">The container format.</param>
    /// <returns>An owned IWICBitmapEncoder pointer.</returns>
    public static nint CreateInboxEncoder(Guid containerFormat)
    {
        var factory = ComRuntime.CreateFactory();
        try
        {
            var vendor = s_vendorMicrosoft;
            nint encoder;
            factory.CreateEncoder(&containerFormat, &vendor, &encoder);
            return encoder;
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    /// <summary>Decodes the first frame of a stream into a buffer and releases the decoder.</summary>
    /// <param name="decoderPointer">An IWICBitmapDecoder; the call consumes the reference.</param>
    /// <param name="stream">The stream, positioned at the start of the file.</param>
    /// <param name="buffer">The buffer that receives the pixels, <see cref="MaxBytesPerPixel"/> bytes per pixel wide.</param>
    /// <param name="bufferSize">The size of the buffer.</param>
    /// <returns>The pixel format of the frame.</returns>
    public static Guid Decode(nint decoderPointer, nint stream, byte* buffer, nuint bufferSize)
    {
        var decoder = ComRuntime.Attach<IWICBitmapDecoder>(decoderPointer);
        try
        {
            decoder.Initialize(stream, 0);
            nint framePointer;
            decoder.GetFrame(0, &framePointer);
            var frame = ComRuntime.Attach<IWICBitmapFrameDecode>(framePointer);
            try
            {
                uint width, height;
                Guid pixelFormat;
                frame.GetSize(&width, &height);
                frame.GetPixelFormat(&pixelFormat);
                frame.CopyPixels(null, width * MaxBytesPerPixel, (uint)Math.Min(bufferSize, uint.MaxValue), buffer);
                return pixelFormat;
            }
            finally
            {
                ComRuntime.Release(frame);
            }
        }
        finally
        {
            ComRuntime.Release(decoder);
        }
    }

    /// <summary>
    /// Reads the thumbnail of the first frame of a stream, at most 256 pixels wide and high, and releases the decoder.
    /// </summary>
    /// <param name="decoderPointer">An IWICBitmapDecoder; the call consumes the reference.</param>
    /// <param name="stream">The stream, positioned at the start of the file.</param>
    /// <param name="buffer">The buffer that receives the pixels, <see cref="MaxBytesPerPixel"/> bytes per pixel wide.</param>
    /// <param name="bufferSize">The size of the buffer.</param>
    /// <param name="fromFrame">
    /// <see langword="true"/> to ask the frame for its thumbnail (<c>GetThumbnail</c>); <see langword="false"/> to put the
    /// scaler of WIC on the frame, which is how an application gets a thumbnail from a decoder that stores none.
    /// </param>
    /// <returns>The width of the thumbnail.</returns>
    public static int Thumbnail(nint decoderPointer, nint stream, byte* buffer, nuint bufferSize, bool fromFrame)
    {
        const uint ThumbnailSize = 256;
        const int InterpolationFant = 3;
        var decoder = ComRuntime.Attach<IWICBitmapDecoder>(decoderPointer);
        try
        {
            decoder.Initialize(stream, 0);
            nint framePointer;
            decoder.GetFrame(0, &framePointer);
            var frame = ComRuntime.Attach<IWICBitmapFrameDecode>(framePointer);
            try
            {
                nint thumbnailPointer;
                if (fromFrame)
                {
                    frame.GetThumbnail(&thumbnailPointer);
                }
                else
                {
                    uint frameWidth, frameHeight;
                    frame.GetSize(&frameWidth, &frameHeight);
                    var longestSide = Math.Max(Math.Max(frameWidth, frameHeight), ThumbnailSize);
                    var factory = ComRuntime.CreateFactory();
                    try
                    {
                        factory.CreateBitmapScaler(&thumbnailPointer);
                        var scaler = ComRuntime.Wrap<IWICBitmapScaler>(thumbnailPointer);
                        try
                        {
                            scaler.Initialize(framePointer, Math.Max(1, frameWidth * ThumbnailSize / longestSide), Math.Max(1, frameHeight * ThumbnailSize / longestSide), InterpolationFant);
                        }
                        catch
                        {
                            Marshal.Release(thumbnailPointer);
                            throw;
                        }
                        finally
                        {
                            ComRuntime.Release(scaler);
                        }
                    }
                    finally
                    {
                        ComRuntime.Release(factory);
                    }
                }

                var thumbnail = ComRuntime.Attach<IWICBitmapSource>(thumbnailPointer);
                try
                {
                    uint width, height;
                    thumbnail.GetSize(&width, &height);
                    thumbnail.CopyPixels(null, width * MaxBytesPerPixel, (uint)Math.Min(bufferSize, uint.MaxValue), buffer);
                    return (int)width;
                }
                finally
                {
                    ComRuntime.Release(thumbnail);
                }
            }
            finally
            {
                ComRuntime.Release(frame);
            }
        }
        finally
        {
            ComRuntime.Release(decoder);
        }
    }

    /// <summary>Encodes one frame into a new memory stream and releases the encoder.</summary>
    /// <param name="encoderPointer">An IWICBitmapEncoder; the call consumes the reference.</param>
    /// <param name="width">The width of the frame.</param>
    /// <param name="height">The height of the frame.</param>
    /// <param name="pixelFormat">The pixel format of <paramref name="pixels"/>, which the encoder must accept.</param>
    /// <param name="pixels">The pixels.</param>
    /// <param name="stride">The distance between rows of <paramref name="pixels"/>.</param>
    /// <returns>The size of the file.</returns>
    public static long Encode(nint encoderPointer, int width, int height, Guid pixelFormat, byte* pixels, nuint stride) =>
        Encode(encoderPointer, ComRuntime.CreateMemoryStream([]), width, height, pixelFormat, pixels, stride);

    /// <summary>Encodes one frame to a stream as an application does and releases the encoder and the stream.</summary>
    /// <param name="encoderPointer">An IWICBitmapEncoder; the call consumes the reference.</param>
    /// <param name="stream">The IStream that receives the file; the call consumes the reference.</param>
    /// <param name="width">The width of the frame.</param>
    /// <param name="height">The height of the frame.</param>
    /// <param name="pixelFormat">The pixel format of <paramref name="pixels"/>, which the encoder must accept.</param>
    /// <param name="pixels">The pixels.</param>
    /// <param name="stride">The distance between rows of <paramref name="pixels"/>.</param>
    /// <returns>The size of the file.</returns>
    public static long Encode(nint encoderPointer, nint stream, int width, int height, Guid pixelFormat, byte* pixels, nuint stride) =>
        Encode(encoderPointer, stream, width, height, pixelFormat, pixels, stride, null, null);

    /// <summary>Encodes one frame with encoder options into a new memory stream and releases the encoder.</summary>
    /// <param name="encoderPointer">An IWICBitmapEncoder; the call consumes the reference.</param>
    /// <param name="width">The width of the frame.</param>
    /// <param name="height">The height of the frame.</param>
    /// <param name="pixelFormat">The pixel format of <paramref name="pixels"/>, which the encoder must accept.</param>
    /// <param name="pixels">The pixels.</param>
    /// <param name="stride">The distance between rows of <paramref name="pixels"/>.</param>
    /// <param name="format">The format of the encoder.</param>
    /// <param name="options">The options to write to the property bag of the frame, by name.</param>
    /// <returns>The size of the file.</returns>
    public static long Encode(nint encoderPointer, int width, int height, Guid pixelFormat, byte* pixels, nuint stride, FormatDescriptor format, Dictionary<string, object> options) =>
        Encode(encoderPointer, ComRuntime.CreateMemoryStream([]), width, height, pixelFormat, pixels, stride, format, options);

    private static long Encode(nint encoderPointer, nint stream, int width, int height, Guid pixelFormat, byte* pixels, nuint stride, FormatDescriptor? format, Dictionary<string, object>? options)
    {
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(encoderPointer);
        try
        {
            encoder.Initialize(stream, 2);
            nint framePointer, bag;
            encoder.CreateNewFrame(&framePointer, &bag);
            var frame = ComRuntime.Attach<IWICBitmapFrameEncode>(framePointer);
            try
            {
                // Nothing is done to the bag for a case without options: it is the encode of an application that sets none
                if (format is not null && options is { Count: > 0 })
                {
                    SetOptions(format, bag, options);
                }

                frame.Initialize(bag);
                frame.SetSize((uint)width, (uint)height);
                var accepted = pixelFormat;
                frame.SetPixelFormat(&accepted);
                if (accepted != pixelFormat)
                {
                    throw new InvalidOperationException("The encoder does not take the pixel format of the benchmark.");
                }

                frame.WritePixels((uint)height, (uint)stride, (uint)Math.Min(stride * (nuint)height, uint.MaxValue), pixels);
                frame.Commit();
            }
            finally
            {
                ComRuntime.Release(frame);
                if (bag != 0)
                {
                    Marshal.Release(bag);
                }
            }

            encoder.Commit();
            using var result = new ComStream(stream);
            return result.Length;
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    // Writes option values to the property bag of a frame, each with the type the encoder declares for it
    private static void SetOptions(FormatDescriptor format, nint propertyBag, Dictionary<string, object> options)
    {
        var bag = ComRuntime.Wrap<IPropertyBag2>(propertyBag);
        try
        {
            foreach (var (name, value) in options)
            {
                var definition = format.EncoderOptions.FirstOrDefault(o => o.Name == name) ?? throw new ArgumentException($"{format.Key} has no option {name}.");
                VARIANT variant = default;
                variant.vt = (ushort)definition.Type;
                switch (definition.Type)
                {
                    case OptionType.Boolean:
                        variant.value.i2 = (short)((bool)value ? -1 : 0);
                        break;
                    case OptionType.Byte:
                        variant.value.u1 = System.Convert.ToByte(value, CultureInfo.InvariantCulture);
                        break;
                    case OptionType.Int32:
                        variant.value.i4 = System.Convert.ToInt32(value, CultureInfo.InvariantCulture);
                        break;
                    case OptionType.Single:
                        variant.value.r4 = System.Convert.ToSingle(value, CultureInfo.InvariantCulture);
                        break;
                    default:
                        throw new NotSupportedException($"The benchmark does not write options of type {definition.Type}.");
                }

                fixed (char* namePointer = name)
                {
                    PROPBAG2 property = default;
                    property.dwType = PROPBAG2.PROPBAG2_TYPE_DATA;
                    property.vt = variant.vt;
                    property.pstrName = namePointer;
                    Marshal.ThrowExceptionForHR(bag.Write(1, &property, &variant));
                }
            }
        }
        finally
        {
            ComRuntime.Release(bag);
        }
    }

    /// <summary>Asks an encoder which pixel format it stores when offered a proposal.</summary>
    /// <param name="encoderPointer">An IWICBitmapEncoder; the call consumes the reference.</param>
    /// <param name="proposed">The proposed pixel format.</param>
    /// <returns>The pixel format the encoder takes.</returns>
    public static Guid NegotiatePixelFormat(nint encoderPointer, Guid proposed)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(encoderPointer);
        try
        {
            encoder.Initialize(stream, 2);
            nint framePointer, bag;
            encoder.CreateNewFrame(&framePointer, &bag);
            var frame = ComRuntime.Attach<IWICBitmapFrameEncode>(framePointer);
            try
            {
                frame.Initialize(bag);
                frame.SetPixelFormat(&proposed);
                return proposed;
            }
            finally
            {
                ComRuntime.Release(frame);
                if (bag != 0)
                {
                    Marshal.Release(bag);
                }
            }
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    /// <summary>Converts pixels to another WIC pixel format with the format converter of Windows.</summary>
    /// <param name="source">The pixels, tightly packed.</param>
    /// <param name="target">The WIC pixel format to produce.</param>
    /// <param name="destination">The buffer that receives the pixels, <see cref="MaxBytesPerPixel"/> bytes per pixel wide.</param>
    /// <param name="destinationSize">The size of the buffer.</param>
    public static void Convert(NativeFramePixels source, Guid target, byte* destination, nuint destinationSize)
    {
        var factory = ComRuntime.CreateFactory();
        try
        {
            var sourceFormat = PixelFormatMap.ToWic(source.Format);
            nint bitmap, converted;
            factory.CreateBitmapFromMemory((uint)source.Width, (uint)source.Height, &sourceFormat, (uint)source.Stride, (uint)(source.Stride * (nuint)source.Height), source.Data, &bitmap);
            try
            {
                Marshal.ThrowExceptionForHR(ComRuntime.WICConvertBitmapSource(&target, bitmap, &converted));
                var result = ComRuntime.Attach<IWICBitmapSource>(converted);
                try
                {
                    result.CopyPixels(null, (uint)source.Width * MaxBytesPerPixel, (uint)Math.Min(destinationSize, uint.MaxValue), destination);
                }
                finally
                {
                    ComRuntime.Release(result);
                }
            }
            finally
            {
                Marshal.Release(bitmap);
            }
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    /// <summary>Creates a photo-like test image: smooth gradients, edges and a little noise, fully opaque.</summary>
    /// <param name="size">The width and height.</param>
    /// <returns>The image.</returns>
    public static Image<Rgba32> CreateSample(int size)
    {
        var image = new Image<Rgba32>(size, size);
        image.Frames[0].ProcessPixelRows(rows =>
        {
            var noise = 0x9E3779B9u;
            for (var y = 0; y < rows.Height; y++)
            {
                var row = rows.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    noise ^= noise << 13;
                    noise ^= noise >> 17;
                    noise ^= noise << 5;
                    var grain = (int)(noise & 7);
                    var block = ((x >> 6) + (y >> 6)) & 1;
                    row[x] = new Rgba32(
                        (byte)Math.Min(255, (x * 200 / size) + (block * 40) + grain),
                        (byte)Math.Min(255, (y * 200 / size) + grain),
                        (byte)Math.Min(255, ((x + y) * 100 / size) + (block * 30) + grain),
                        255);
                }
            }
        });
        return image;
    }

    private static delegate* unmanaged[Stdcall]<Guid*, Guid*, nint*, int> LoadNative()
    {
        var path = Environment.GetEnvironmentVariable("WICCODECSSHARP_NATIVE_DLL");
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var library = NativeLibrary.Load(Path.GetFullPath(path));
        return (delegate* unmanaged[Stdcall]<Guid*, Guid*, nint*, int>)NativeLibrary.GetExport(library, "DllGetClassObject");
    }
}
