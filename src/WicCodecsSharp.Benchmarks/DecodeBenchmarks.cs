using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// Decoding one image of every format at three sizes: the WIC decoder of this project, driven through COM as an
/// application does, against the imaging library called directly. The difference is the cost of the COM layer. A
/// format that can be written both ways is decoded from a lossless and from a lossy file.
/// </summary>
[MemoryDiagnoser]
public unsafe class DecodeBenchmarks
{
    private byte[] _file = [];
    private nint _stream;
    private ComStream? _position;
    private byte* _buffer;
    private nuint _bufferSize;
    private FormatDescriptor _format = null!;
    private PixelFormat _pixelFormat;

    /// <summary>Gets or sets the format, the size of the image and, where the format has two, the way the file was written.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.Ways))]
    public BenchmarkCase Case { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;

        // Every decode benchmark reads a file the library wrote from the same 8-bit sample, whatever pixels the
        // encoder of the format prefers: the file of an encode benchmark can be another one (OpenEXR is given floats there)
        using (var sample = WicDriver.CreateSample(Case.Size))
        using (var encoded = new MemoryStream())
        {
            sample.Save(encoded, _format.EncoderFactory(new OptionValues(Case.Options)));
            _file = encoded.ToArray();
        }

        _stream = ComRuntime.CreateMemoryStream(_file);
        _position = new ComStream(_stream);
        _bufferSize = (nuint)Case.Size * (nuint)Case.Size * WicDriver.MaxBytesPerPixel;
        _buffer = (byte*)NativeMemory.Alloc(_bufferSize);
        var wic = WicDriver.Decode(WicDriver.CreateCodec(_format.DecoderClsid, WicGuids.IID_IWICBitmapDecoder), _stream, _buffer, _bufferSize);
        if (!PixelFormatMap.TryFromWic(wic, out _pixelFormat))
        {
            throw new InvalidOperationException("The decoder returned a pixel format the benchmark does not know.");
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _position?.Dispose();
        Marshal.Release(_stream);
        NativeMemory.Free(_buffer);
        FileSizes.Record(typeof(DecodeBenchmarks), nameof(Library), _file.Length, Case);
        FileSizes.Record(typeof(DecodeBenchmarks), nameof(Codec), _file.Length, Case);
    }

    /// <summary>The imaging library, decoding into its own managed memory.</summary>
    /// <returns>The width of the image.</returns>
    [Benchmark(Baseline = true)]
    public int Library()
    {
        using var stream = new MemoryStream(_file, writable: false);
        using var image = PixelDispatch.Load(_pixelFormat, stream, new ImageDecodeOptions { Configuration = CodecConfiguration.Default });
        return image.Width;
    }

    /// <summary>The WIC decoder of this project: create, Initialize, GetFrame, CopyPixels, release.</summary>
    /// <returns>The pixel format of the frame.</returns>
    [Benchmark]
    public Guid Codec()
    {
        _position!.Position = 0;
        return WicDriver.Decode(WicDriver.CreateCodec(_format.DecoderClsid, WicGuids.IID_IWICBitmapDecoder), _stream, _buffer, _bufferSize);
    }
}

/// <summary>
/// Decoding the formats Windows has its own codec for: the decoder of this project against the one of Windows, both
/// driven through the same COM calls.
/// </summary>
[MemoryDiagnoser]
public unsafe class InboxDecodeBenchmarks
{
    private nint _stream;
    private ComStream? _position;
    private byte* _buffer;
    private nuint _bufferSize;
    private FormatDescriptor _format = null!;

    /// <summary>Gets or sets the format and the size of the image.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.Inbox))]
    public BenchmarkCase Case { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;
        using (var sample = WicDriver.CreateSample(Case.Size))
        using (var encoded = new MemoryStream())
        {
            sample.Save(encoded, _format.EncoderFactory(new OptionValues()));
            _stream = ComRuntime.CreateMemoryStream(encoded.GetBuffer().AsSpan(0, (int)encoded.Length));
        }

        _position = new ComStream(_stream);
        _bufferSize = (nuint)Case.Size * (nuint)Case.Size * WicDriver.MaxBytesPerPixel;
        _buffer = (byte*)NativeMemory.Alloc(_bufferSize);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _position?.Dispose();
        Marshal.Release(_stream);
        NativeMemory.Free(_buffer);
    }

    /// <summary>The decoder of Windows.</summary>
    /// <returns>The pixel format of the frame.</returns>
    [Benchmark(Baseline = true)]
    public Guid Windows()
    {
        _position!.Position = 0;
        return WicDriver.Decode(WicDriver.CreateInboxDecoder(_format.ContainerFormat), _stream, _buffer, _bufferSize);
    }

    /// <summary>The decoder of this project.</summary>
    /// <returns>The pixel format of the frame.</returns>
    [Benchmark]
    public Guid Codec()
    {
        _position!.Position = 0;
        return WicDriver.Decode(WicDriver.CreateCodec(_format.DecoderClsid, WicGuids.IID_IWICBitmapDecoder), _stream, _buffer, _bufferSize);
    }
}

/// <summary>
/// The thumbnail of one image of every format, at most 256 pixels wide and high, as a file manager asks for it: the
/// decoder of this project is created, gives the thumbnail of its frame (<c>GetThumbnail</c>) and is released. A format
/// that decodes at a reduced size never decodes the whole image; the others decode it and reduce it.
/// </summary>
[MemoryDiagnoser]
public unsafe class ThumbnailBenchmarks
{
    private nint _stream;
    private ComStream? _position;
    private byte* _buffer;
    private nuint _bufferSize;
    private FormatDescriptor _format = null!;

    /// <summary>Gets or sets the format and the size of the image.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.Thumbnails))]
    public BenchmarkCase Case { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;
        _stream = ThumbnailSamples.CreateStream(_format, Case.Size);
        _position = new ComStream(_stream);
        _bufferSize = 256 * 256 * WicDriver.MaxBytesPerPixel;
        _buffer = (byte*)NativeMemory.Alloc(_bufferSize);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _position?.Dispose();
        Marshal.Release(_stream);
        NativeMemory.Free(_buffer);
    }

    /// <summary>The decoder of this project: create, Initialize, GetFrame, GetThumbnail, CopyPixels, release.</summary>
    /// <returns>The width of the thumbnail.</returns>
    [Benchmark]
    public int Codec()
    {
        _position!.Position = 0;
        return WicDriver.Thumbnail(WicDriver.CreateCodec(_format.DecoderClsid, WicGuids.IID_IWICBitmapDecoder), _stream, _buffer, _bufferSize, fromFrame: true);
    }
}

/// <summary>
/// The thumbnail of the formats Windows has its own codec for: the thumbnail of the frame of this project against the
/// frame of the decoder of Windows behind the scaler of WIC, which is how an application gets a thumbnail of a file
/// that stores none. The JPEG decoder of Windows decodes at a reduced size for the scaler, as the one of this project.
/// </summary>
[MemoryDiagnoser]
public unsafe class InboxThumbnailBenchmarks
{
    private nint _stream;
    private ComStream? _position;
    private byte* _buffer;
    private nuint _bufferSize;
    private FormatDescriptor _format = null!;

    /// <summary>Gets or sets the format and the size of the image.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.InboxThumbnails))]
    public BenchmarkCase Case { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;
        _stream = ThumbnailSamples.CreateStream(_format, Case.Size);
        _position = new ComStream(_stream);
        _bufferSize = 256 * 256 * WicDriver.MaxBytesPerPixel;
        _buffer = (byte*)NativeMemory.Alloc(_bufferSize);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _position?.Dispose();
        Marshal.Release(_stream);
        NativeMemory.Free(_buffer);
    }

    /// <summary>The decoder of Windows behind the scaler of WIC.</summary>
    /// <returns>The width of the thumbnail.</returns>
    [Benchmark(Baseline = true)]
    public int Windows()
    {
        _position!.Position = 0;
        return WicDriver.Thumbnail(WicDriver.CreateInboxDecoder(_format.ContainerFormat), _stream, _buffer, _bufferSize, fromFrame: false);
    }

    /// <summary>The thumbnail of the frame of this project.</summary>
    /// <returns>The width of the thumbnail.</returns>
    [Benchmark]
    public int Codec()
    {
        _position!.Position = 0;
        return WicDriver.Thumbnail(WicDriver.CreateCodec(_format.DecoderClsid, WicGuids.IID_IWICBitmapDecoder), _stream, _buffer, _bufferSize, fromFrame: true);
    }
}

/// <summary>The files the thumbnail benchmarks read.</summary>
internal static class ThumbnailSamples
{
    /// <summary>Encodes the sample image as a photo is stored and returns it as a stream of WIC.</summary>
    /// <param name="format">The format.</param>
    /// <param name="size">The width and height.</param>
    /// <returns>An owned IStream pointer.</returns>
    public static nint CreateStream(FormatDescriptor format, int size)
    {
        // Without transparency where the format has the choice, and lossy where it is a format of photos: what the
        // files of a folder of pictures are
        var options = new Dictionary<string, object>(StringComparer.Ordinal);
        if (format.Format is ImageFormat.JpegXl)
        {
            options["Lossless"] = false;
        }

        using var sample = WicDriver.CreateSample(size);
        using var opaque = format.EncoderPixelFormats.Contains(PixelFormat.Rgb24) ? sample.CloneAs<Rgb24>() : null;
        using var encoded = new MemoryStream();
        ((Image?)opaque ?? sample).Save(encoded, format.EncoderFactory(new OptionValues(options)));
        return ComRuntime.CreateMemoryStream(encoded.GetBuffer().AsSpan(0, (int)encoded.Length));
    }
}
