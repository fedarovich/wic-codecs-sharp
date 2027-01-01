using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// Encoding one image of every format at three sizes, with the default options: the WIC encoder of this project, driven
/// through COM as an application does, against the imaging library called directly. A format that can be written both
/// ways is encoded once lossless and once lossy; the codec gets that option through the property bag of the frame, as
/// from an application. The column "File" of the summary shows the size of the file.
/// </summary>
[MemoryDiagnoser]
public unsafe class EncodeBenchmarks
{
    private FormatDescriptor _format = null!;
    private Dictionary<string, object> _options = null!;
    private NativeFramePixels? _pixels;
    private Guid _pixelFormat;
    private long _librarySize;
    private long _codecSize;

    /// <summary>Gets or sets the format, the size of the image and, where the format has two, the way of writing.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.Ways))]
    public BenchmarkCase Case { get; set; } = null!;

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
        FileSizes.Record(typeof(EncodeBenchmarks), nameof(Library), _librarySize, Case);
        FileSizes.Record(typeof(EncodeBenchmarks), nameof(Codec), _codecSize, Case);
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

    /// <summary>
    /// The WIC encoder of this project: create, Initialize, CreateNewFrame, set the option if the case has one,
    /// WritePixels, Commit, release.
    /// </summary>
    /// <returns>The size of the file.</returns>
    [Benchmark]
    public long Codec() =>
        _codecSize = WicDriver.Encode(WicDriver.CreateCodec(_format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder), Case.Size, Case.Size, _pixelFormat, _pixels!.Data, _pixels.Stride, _format, _options);
}

/// <summary>
/// Encoding the formats Windows has its own codec for, GIF excepted (see <see cref="BenchmarkCase.InboxEncoders"/>), each
/// encoder with its default options and the pixel format it prefers for a color image: the encoder of this project
/// against the one of Windows. The files differ in size, which the column "File" of the summary shows; compare the times with that in mind.
/// </summary>
[MemoryDiagnoser]
public unsafe class InboxEncodeBenchmarks
{
    private FormatDescriptor _format = null!;
    private NativeFramePixels? _pixels;
    private Guid _pixelFormat;
    private byte* _inboxPixels;
    private Guid _inboxPixelFormat;
    private long _windowsSize;
    private long _codecSize;

    /// <summary>Gets or sets the format and the size of the image.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.InboxEncoders))]
    public BenchmarkCase Case { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;
        _pixels = Samples.CreatePixels(_format.EncoderPixelFormats.Contains(PixelFormat.Rgb24) ? PixelFormat.Rgb24 : _format.EncoderPixelFormats[0], Case.Size);
        _pixelFormat = PixelFormatMap.ToWic(_pixels.Format);

        // The encoder of Windows may store another layout (BGR for RGB, indexed for GIF): give it what it asks for
        _inboxPixelFormat = WicDriver.NegotiatePixelFormat(WicDriver.CreateInboxEncoder(_format.ContainerFormat), WicGuids.PixelFormat24bppBGR);
        var size = (nuint)Case.Size * (nuint)Case.Size * WicDriver.MaxBytesPerPixel;
        _inboxPixels = (byte*)NativeMemory.Alloc(size);
        WicDriver.Convert(_pixels, _inboxPixelFormat, _inboxPixels, size);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _pixels?.Dispose();
        NativeMemory.Free(_inboxPixels);
        FileSizes.Record(typeof(InboxEncodeBenchmarks), nameof(Windows), _windowsSize, Case);
        FileSizes.Record(typeof(InboxEncodeBenchmarks), nameof(Codec), _codecSize, Case);
    }

    /// <summary>The encoder of Windows.</summary>
    /// <returns>The size of the file.</returns>
    [Benchmark(Baseline = true)]
    public long Windows() =>
        _windowsSize = WicDriver.Encode(WicDriver.CreateInboxEncoder(_format.ContainerFormat), Case.Size, Case.Size, _inboxPixelFormat, _inboxPixels, (nuint)Case.Size * WicDriver.MaxBytesPerPixel);

    /// <summary>The encoder of this project.</summary>
    /// <returns>The size of the file.</returns>
    [Benchmark]
    public long Codec() =>
        _codecSize = WicDriver.Encode(WicDriver.CreateCodec(_format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder), Case.Size, Case.Size, _pixelFormat, _pixels!.Data, _pixels.Stride);
}

/// <summary>
/// Encoding a BMP to the streams applications hand an encoder: the encoder of this project against the one of Windows.
/// A file of pixels stored as they are is mostly written, hardly computed, so how an encoder gives its bytes to the
/// stream decides the time.
/// </summary>
[MemoryDiagnoser]
public unsafe class EncodeStreamBenchmarks
{
    private FormatDescriptor _format = null!;
    private NativeFramePixels? _pixels;
    private Guid _pixelFormat;
    private byte* _inboxPixels;
    private Guid _inboxPixelFormat;
    private long _windowsSize;
    private long _codecSize;

    /// <summary>Gets or sets the size of the image.</summary>
    [ParamsSource(typeof(BenchmarkCase), nameof(BenchmarkCase.LargeFiles))]
    public BenchmarkCase Case { get; set; } = null!;

    /// <summary>Gets or sets the stream the file goes to.</summary>
    [Params(HostStream.Memory, HostStream.GlobalMemory, HostStream.File)]
    public HostStream Stream { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _format = Case.Format;
        _pixels = Samples.CreatePixels(PixelFormat.Rgb24, Case.Size);
        _pixelFormat = PixelFormatMap.ToWic(_pixels.Format);
        _inboxPixelFormat = WicDriver.NegotiatePixelFormat(WicDriver.CreateInboxEncoder(_format.ContainerFormat), WicGuids.PixelFormat24bppBGR);
        var size = (nuint)Case.Size * (nuint)Case.Size * WicDriver.MaxBytesPerPixel;
        _inboxPixels = (byte*)NativeMemory.Alloc(size);
        WicDriver.Convert(_pixels, _inboxPixelFormat, _inboxPixels, size);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _pixels?.Dispose();
        NativeMemory.Free(_inboxPixels);
        File.Delete(HostStreams.FilePath);
        FileSizes.Record(typeof(EncodeStreamBenchmarks), nameof(Windows), _windowsSize, Case, Stream);
        FileSizes.Record(typeof(EncodeStreamBenchmarks), nameof(Codec), _codecSize, Case, Stream);
    }

    /// <summary>The encoder of Windows.</summary>
    /// <returns>The size of the file.</returns>
    [Benchmark(Baseline = true)]
    public long Windows() =>
        _windowsSize = WicDriver.Encode(WicDriver.CreateInboxEncoder(_format.ContainerFormat), HostStreams.Create(Stream), Case.Size, Case.Size, _inboxPixelFormat, _inboxPixels, (nuint)Case.Size * WicDriver.MaxBytesPerPixel);

    /// <summary>The encoder of this project.</summary>
    /// <returns>The size of the file.</returns>
    [Benchmark]
    public long Codec() =>
        _codecSize = WicDriver.Encode(WicDriver.CreateCodec(_format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder), HostStreams.Create(Stream), Case.Size, Case.Size, _pixelFormat, _pixels!.Data, _pixels.Stride);
}

/// <summary>The pixels the encode benchmarks start from.</summary>
internal static unsafe class Samples
{
    /// <summary>Creates the sample image in native memory, in a pixel format.</summary>
    /// <param name="format">The pixel format.</param>
    /// <param name="size">The width and height.</param>
    /// <returns>The pixels.</returns>
    public static NativeFramePixels CreatePixels(PixelFormat format, int size)
    {
        using var sample = WicDriver.CreateSample(size);
        using var converted = Convert(sample, format);
        var pixels = NativeFramePixels.Allocate(format, size, size);
        converted.Frames[0].CopyPixelBytesTo(new Span<byte>(pixels.Data, checked((int)(pixels.Stride * (nuint)size))));
        return pixels;
    }

    private static Image Convert(Image<Rgba32> image, PixelFormat format) => format switch
    {
        PixelFormat.Bgra32 => image.CloneAs<Bgra32>(),
        PixelFormat.Rgba32 => image.CloneAs<Rgba32>(),
        PixelFormat.Rgb24 => image.CloneAs<Rgb24>(),
        PixelFormat.Gray8 => image.CloneAs<Gray8>(),
        PixelFormat.Rgba64 => image.CloneAs<Rgba64>(),
        PixelFormat.Rgb48 => image.CloneAs<Rgb48>(),
        PixelFormat.RgbaFloat => image.CloneAs<RgbaFloat>(),
        PixelFormat.RgbaHalf => image.CloneAs<RgbaHalf>(),
        _ => throw new NotSupportedException($"No sample in {format}."),
    };
}
