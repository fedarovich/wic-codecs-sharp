using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// Encoding the formats that can be written both ways, once lossy and once lossless, every other option at its default:
/// the WIC encoder of this project, which gets the option through the property bag of the frame as from an application,
/// against the imaging library called directly. The column "File" of the summary shows what each way costs in bytes.
/// </summary>
[MemoryDiagnoser]
public unsafe class CompressionEncodeBenchmarks
{
    private FormatDescriptor _format = null!;
    private Dictionary<string, object> _options = null!;
    private NativeFramePixels? _pixels;
    private Guid _pixelFormat;
    private long _librarySize;
    private long _codecSize;

    /// <summary>Gets or sets the format, the size of the image and the way of writing.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.Compressions))]
    public CompressionCase Case { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;
        _options = Case.Options;
        _pixels = Samples.CreatePixels(_format.EncoderPixelFormats[0], Case.Size);
        _pixelFormat = PixelFormatMap.ToWic(_pixels.Format);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _pixels?.Dispose();
        FileSizes.Record(typeof(CompressionEncodeBenchmarks), nameof(Library), _librarySize, Case);
        FileSizes.Record(typeof(CompressionEncodeBenchmarks), nameof(Codec), _codecSize, Case);
    }

    /// <summary>The imaging library, saving an image to a memory stream.</summary>
    /// <returns>The size of the file.</returns>
    [Benchmark(Baseline = true)]
    public long Library()
    {
        using var stream = new MemoryStream();
        _pixels!.Image.Save(stream, _format.EncoderFactory(new OptionValues(_options)));
        return _librarySize = stream.Length;
    }

    /// <summary>The WIC encoder of this project: create, Initialize, CreateNewFrame, set the option, WritePixels, Commit, release.</summary>
    /// <returns>The size of the file.</returns>
    [Benchmark]
    public long Codec() =>
        _codecSize = WicDriver.Encode(WicDriver.CreateCodec(_format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder), Case.Size, Case.Size, _pixelFormat, _pixels!.Data, _pixels.Stride, _format, _options);
}

/// <summary>
/// Decoding the files <see cref="CompressionEncodeBenchmarks"/> writes, the lossy and the lossless one of every format:
/// the WIC decoder of this project against the imaging library called directly. The column "File" of the summary shows
/// the size of the file that is decoded.
/// </summary>
[MemoryDiagnoser]
public unsafe class CompressionDecodeBenchmarks
{
    private byte[] _file = [];
    private nint _stream;
    private ComStream? _position;
    private byte* _buffer;
    private nuint _bufferSize;
    private FormatDescriptor _format = null!;
    private PixelFormat _pixelFormat;

    /// <summary>Gets or sets the format, the size of the image and the way the file was written.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.Compressions))]
    public CompressionCase Case { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;

        // The same pixels and options as the encode benchmark: the file is the one whose size that benchmark shows
        using (var pixels = Samples.CreatePixels(_format.EncoderPixelFormats[0], Case.Size))
        using (var encoded = new MemoryStream())
        {
            pixels.Image.Save(encoded, _format.EncoderFactory(new OptionValues(Case.Options)));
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
        FileSizes.Record(typeof(CompressionDecodeBenchmarks), nameof(Library), _file.Length, Case);
        FileSizes.Record(typeof(CompressionDecodeBenchmarks), nameof(Codec), _file.Length, Case);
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
