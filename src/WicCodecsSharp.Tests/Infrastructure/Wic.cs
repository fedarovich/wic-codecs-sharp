using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Tests.Infrastructure;

/// <summary>The pixels of a frame, as a WIC caller got or gives them.</summary>
internal sealed record PixelBuffer(int Width, int Height, PixelFormat Format, byte[] Pixels)
{
    public int Stride => Width * PixelFormats.GetBytesPerPixel(Format);
}

/// <summary>A frame given to an encoder.</summary>
internal sealed record SourceFrame(PixelBuffer Pixels, Dictionary<string, object>? Options = null, double Dpi = 0, byte[]? ColorProfile = null);

/// <summary>A decoder of the codec pack opened on a memory stream, driven through its COM interfaces.</summary>
internal sealed unsafe class TestDecoder : IDisposable
{
    private nint _stream;
    private nint _pointer;

    private TestDecoder(FormatDescriptor format, nint stream, nint pointer)
    {
        Format = format;
        _stream = stream;
        _pointer = pointer;
        Decoder = ComRuntime.Wrap<IWICBitmapDecoder>(pointer);
    }

    public FormatDescriptor Format { get; }

    public IWICBitmapDecoder Decoder { get; }

    public nint Stream => _stream;

    public int FrameCount
    {
        get
        {
            uint count;
            Decoder.GetFrameCount(&count);
            return (int)count;
        }
    }

    /// <summary>Creates the decoder of a format and initializes it on encoded bytes.</summary>
    public static TestDecoder Open(FormatDescriptor format, ReadOnlySpan<byte> data)
    {
        var decoder = Create(format, data);
        try
        {
            decoder.Decoder.Initialize(decoder._stream, 0);
            return decoder;
        }
        catch
        {
            decoder.Dispose();
            throw;
        }
    }

    /// <summary>Creates the decoder of a format and initializes it on a stream, which the decoder object takes over.</summary>
    public static TestDecoder Open(FormatDescriptor format, nint stream)
    {
        TestDecoder decoder;
        try
        {
            decoder = new TestDecoder(format, stream, CodecHost.CreateInstance(format.DecoderClsid, WicGuids.IID_IWICBitmapDecoder));
        }
        catch
        {
            Marshal.Release(stream);
            throw;
        }

        try
        {
            decoder.Decoder.Initialize(stream, 0);
            return decoder;
        }
        catch
        {
            decoder.Dispose();
            throw;
        }
    }

    /// <summary>Creates the decoder of a format without initializing it.</summary>
    public static TestDecoder Create(FormatDescriptor format, ReadOnlySpan<byte> data)
    {
        var stream = ComRuntime.CreateMemoryStream(data);
        try
        {
            return new TestDecoder(format, stream, CodecHost.CreateInstance(format.DecoderClsid, WicGuids.IID_IWICBitmapDecoder));
        }
        catch
        {
            Marshal.Release(stream);
            throw;
        }
    }

    public TestFrame GetFrame(int index)
    {
        nint frame;
        Decoder.GetFrame((uint)index, &frame);
        return new TestFrame(frame);
    }

    /// <summary>Decodes every frame.</summary>
    public List<PixelBuffer> ReadAllFrames()
    {
        var frames = new List<PixelBuffer>();
        for (var i = 0; i < FrameCount; i++)
        {
            using var frame = GetFrame(i);
            frames.Add(frame.Read());
        }

        return frames;
    }

    /// <summary>Releases the decoder but keeps the stream, and returns the stream.</summary>
    public nint ReleaseDecoderOnly()
    {
        ComRuntime.Release(Decoder);
        if (_pointer != 0)
        {
            Marshal.Release(_pointer);
            _pointer = 0;
        }

        return _stream;
    }

    public void Dispose()
    {
        ReleaseDecoderOnly();
        if (_stream != 0)
        {
            Marshal.Release(_stream);
            _stream = 0;
        }
    }
}

/// <summary>A frame of a <see cref="TestDecoder"/>.</summary>
internal sealed unsafe class TestFrame : IDisposable
{
    private nint _pointer;

    public TestFrame(nint pointer)
    {
        _pointer = pointer;
        Frame = ComRuntime.Wrap<IWICBitmapFrameDecode>(pointer);
    }

    public nint Pointer => _pointer;

    public IWICBitmapFrameDecode Frame { get; }

    public (int Width, int Height) Size
    {
        get
        {
            uint width, height;
            Frame.GetSize(&width, &height);
            return ((int)width, (int)height);
        }
    }

    public Guid WicPixelFormat
    {
        get
        {
            Guid format;
            Frame.GetPixelFormat(&format);
            return format;
        }
    }

    public PixelFormat PixelFormat => PixelFormatMap.TryFromWic(WicPixelFormat, out var format) ? format : throw new InvalidOperationException("Unknown WIC pixel format.");

    public (double X, double Y) Resolution
    {
        get
        {
            double x, y;
            Frame.GetResolution(&x, &y);
            return (x, y);
        }
    }

    /// <summary>Copies the whole frame.</summary>
    public PixelBuffer Read()
    {
        var (width, height) = Size;
        var format = PixelFormat;
        var stride = width * PixelFormats.GetBytesPerPixel(format);
        var pixels = new byte[stride * height];
        fixed (byte* buffer = pixels)
        {
            Frame.CopyPixels(null, (uint)stride, (uint)pixels.Length, buffer);
        }

        return new PixelBuffer(width, height, format, pixels);
    }

    /// <summary>Copies a rectangle with a caller-chosen stride.</summary>
    public byte[] Read(WICRect rect, int stride)
    {
        var pixels = new byte[stride * rect.Height];
        fixed (byte* buffer = pixels)
        {
            Frame.CopyPixels(&rect, (uint)stride, (uint)pixels.Length, buffer);
        }

        return pixels;
    }

    /// <summary>Copies the thumbnail of the frame, converted by WIC to 32-bit BGRA.</summary>
    public PixelBuffer ReadThumbnail()
    {
        nint thumbnail, converted;
        Frame.GetThumbnail(&thumbnail);
        try
        {
            var target = WicGuids.PixelFormat32bppBGRA;
            WicException.ThrowIfFailed(ComRuntime.WICConvertBitmapSource(&target, thumbnail, &converted));
        }
        finally
        {
            Marshal.Release(thumbnail);
        }

        var source = ComRuntime.Attach<IWICBitmapSource>(converted);
        try
        {
            uint width, height;
            source.GetSize(&width, &height);
            var stride = (int)width * 4;
            var pixels = new byte[stride * (int)height];
            fixed (byte* buffer = pixels)
            {
                source.CopyPixels(null, (uint)stride, (uint)pixels.Length, buffer);
            }

            return new PixelBuffer((int)width, (int)height, PixelFormat.Bgra32, pixels);
        }
        finally
        {
            ComRuntime.Release(source);
        }
    }

    /// <summary>Returns the ICC profile of the frame through a color context of WIC, or null.</summary>
    public byte[]? ReadColorProfile()
    {
        uint count;
        Frame.GetColorContexts(0, null, &count);
        if (count == 0)
        {
            return null;
        }

        var factory = ComRuntime.CreateFactory();
        try
        {
            nint context;
            factory.CreateColorContext(&context);
            var wrapper = ComRuntime.Wrap<IWICColorContext>(context);
            try
            {
                Frame.GetColorContexts(1, &context, &count);
                uint size;
                wrapper.GetProfileBytes(0, null, &size);
                var profile = new byte[size];
                fixed (byte* buffer = profile)
                {
                    wrapper.GetProfileBytes(size, buffer, &size);
                }

                return profile;
            }
            finally
            {
                ComRuntime.Release(wrapper);
                Marshal.Release(context);
            }
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    public void Dispose()
    {
        ComRuntime.Release(Frame);
        if (_pointer != 0)
        {
            Marshal.Release(_pointer);
            _pointer = 0;
        }
    }
}

/// <summary>Drives the encoders of the codec pack through their COM interfaces.</summary>
internal static unsafe class TestEncoder
{
    /// <summary>Encodes frames with the encoder of a format, giving it the pixels with WritePixels.</summary>
    public static byte[] Encode(FormatDescriptor format, params ReadOnlySpan<SourceFrame> frames)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        try
        {
            EncodeTo(stream, format, frames);
            return ReadStream(stream);
        }
        finally
        {
            Marshal.Release(stream);
        }
    }

    /// <summary>Encodes frames to a stream of the caller, from the position the stream is at.</summary>
    public static void EncodeTo(nint stream, FormatDescriptor format, params ReadOnlySpan<SourceFrame> frames)
    {
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            foreach (var source in frames)
            {
                WriteFrame(format, encoder, source);
            }

            encoder.Commit();
        }
        finally
        {
            ComRuntime.Release(encoder);
        }
    }

    /// <summary>Creates a frame of an encoder and returns it with its property bag.</summary>
    public static (IWICBitmapFrameEncode Frame, nint PropertyBag) CreateFrame(IWICBitmapEncoder encoder)
    {
        nint frame, bag;
        encoder.CreateNewFrame(&frame, &bag);
        return (ComRuntime.Attach<IWICBitmapFrameEncode>(frame), bag);
    }

    /// <summary>Writes option values to the property bag of a frame.</summary>
    public static void SetOptions(FormatDescriptor format, nint propertyBag, Dictionary<string, object> options)
    {
        var bag = ComRuntime.Wrap<IPropertyBag2>(propertyBag);
        try
        {
            foreach (var (name, value) in options)
            {
                OptionDefinition? definition = null;
                foreach (var candidate in format.EncoderOptions)
                {
                    if (candidate.Name == name)
                    {
                        definition = candidate;
                    }
                }

                if (definition is null)
                {
                    throw new ArgumentException($"{format.Key} has no option {name}.");
                }

                VARIANT variant = default;
                variant.vt = (ushort)definition.Type;
                switch (definition.Type)
                {
                    case OptionType.Boolean:
                        variant.value.i2 = (short)((bool)value ? -1 : 0);
                        break;
                    case OptionType.Byte:
                        variant.value.u1 = Convert.ToByte(value);
                        break;
                    case OptionType.Int32:
                        variant.value.i4 = Convert.ToInt32(value);
                        break;
                    case OptionType.UInt32:
                        variant.value.i4 = unchecked((int)Convert.ToUInt32(value));
                        break;
                    case OptionType.Single:
                        variant.value.r4 = Convert.ToSingle(value);
                        break;
                    case OptionType.String:
                        variant.value.ptr = Marshal.StringToBSTR((string)value);
                        break;
                }

                fixed (char* namePointer = name)
                {
                    PROPBAG2 property = default;
                    property.dwType = PROPBAG2.PROPBAG2_TYPE_DATA;
                    property.vt = variant.vt;
                    property.pstrName = namePointer;
                    var hresult = bag.Write(1, &property, &variant);
                    ComRuntime.VariantClear(&variant);
                    Marshal.ThrowExceptionForHR(hresult);
                }
            }
        }
        finally
        {
            ComRuntime.Release(bag);
        }
    }

    /// <summary>Reads the whole content of a COM stream.</summary>
    public static byte[] ReadStream(nint stream)
    {
        using var input = new ComStream(stream);
        input.Position = 0;
        var data = new byte[input.Length];
        input.ReadExactly(data);
        return data;
    }

    private static void WriteFrame(FormatDescriptor format, IWICBitmapEncoder encoder, SourceFrame source)
    {
        var (frame, bag) = CreateFrame(encoder);
        try
        {
            if (source.Options is not null)
            {
                SetOptions(format, bag, source.Options);
            }

            frame.Initialize(bag);
            var pixels = source.Pixels;
            frame.SetSize((uint)pixels.Width, (uint)pixels.Height);
            var wanted = PixelFormatMap.ToWic(pixels.Format);
            var accepted = wanted;
            frame.SetPixelFormat(&accepted);
            if (accepted != wanted)
            {
                throw new InvalidOperationException($"The {format.Key} encoder does not take {pixels.Format} pixels.");
            }

            if (source.Dpi > 0)
            {
                frame.SetResolution(source.Dpi, source.Dpi);
            }

            if (source.ColorProfile is not null)
            {
                SetColorProfile(frame, source.ColorProfile);
            }

            fixed (byte* buffer = pixels.Pixels)
            {
                frame.WritePixels((uint)pixels.Height, (uint)pixels.Stride, (uint)pixels.Pixels.Length, buffer);
            }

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
    }

    private static void SetColorProfile(IWICBitmapFrameEncode frame, byte[] profile)
    {
        var factory = ComRuntime.CreateFactory();
        try
        {
            nint context;
            factory.CreateColorContext(&context);
            try
            {
                var wrapper = ComRuntime.Wrap<IWICColorContext>(context);
                try
                {
                    fixed (byte* buffer = profile)
                    {
                        wrapper.InitializeFromMemory(buffer, (uint)profile.Length);
                    }
                }
                finally
                {
                    ComRuntime.Release(wrapper);
                }

                frame.SetColorContexts(1, &context);
            }
            finally
            {
                Marshal.Release(context);
            }
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }
}
