using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Tests;

/// <summary>The small building blocks: error mapping, pixel format mapping, option values, frame buffers.</summary>
public class UnitTests
{
    public static IEnumerable<(Func<Exception> Create, int Expected)> ErrorCases()
    {
        yield return (() => new WicException(HResults.WINCODEC_ERR_FRAMEMISSING, "x"), HResults.WINCODEC_ERR_FRAMEMISSING);
        yield return (() => new UnknownImageFormatException("x"), HResults.WINCODEC_ERR_UNKNOWNIMAGEFORMAT);
        yield return (() => new InvalidImageContentException("x"), HResults.WINCODEC_ERR_BADIMAGE);
        yield return (() => new UnsupportedImageFeatureException("x"), HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);
        yield return (() => new OutOfMemoryException(), HResults.E_OUTOFMEMORY);
        yield return (() => new OperationCanceledException(), HResults.E_ABORT);
        yield return (() => new ObjectDisposedException("x"), HResults.WINCODEC_ERR_WRONGSTATE);
        yield return (() => new EndOfStreamException(), HResults.WINCODEC_ERR_STREAMREAD);
        yield return (() => new ArgumentNullException("x"), HResults.E_POINTER);
        yield return (() => new ArgumentOutOfRangeException("x"), HResults.WINCODEC_ERR_INVALIDPARAMETER);
        yield return (() => new NotSupportedException(), HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);
        yield return (() => new OverflowException(), HResults.WINCODEC_ERR_VALUEOVERFLOW);
        yield return (() => new InvalidOperationException(), HResults.WINCODEC_ERR_WRONGSTATE);
        yield return (() => new FormatException(), HResults.WINCODEC_ERR_INTERNALERROR);
    }

    [Test]
    [MethodDataSource(nameof(ErrorCases))]
    public async Task Exception_maps_to_the_hresult_wic_callers_expect(Func<Exception> create, int expected)
    {
        var hresult = ErrorMapper.ToHResult(create());

        await Assert.That(hresult).IsEqualTo(expected);
        await Assert.That(hresult).IsLessThan(0);
    }

    [Test]
    public async Task Every_exchanged_pixel_format_has_one_wic_format()
    {
        var all = PixelFormatMap.Enumerate(PixelCapabilities.Depth8 | PixelCapabilities.Depth16 | PixelCapabilities.Float | PixelCapabilities.Alpha | PixelCapabilities.Gray | PixelCapabilities.Cmyk);
        var guids = new HashSet<Guid>();

        await Assert.That(all.Length).IsEqualTo(12);
        foreach (var format in all)
        {
            var wic = PixelFormatMap.ToWic(format);
            await Assert.That(guids.Add(wic)).IsTrue();
            await Assert.That(PixelFormatMap.TryFromWic(wic, out var back) && back == format).IsTrue();
            await Assert.That(PixelFormatMap.GetDecodeTarget(format)).IsEqualTo(format == PixelFormat.Rgba32 ? PixelFormat.Bgra32 : format);
        }

        await Assert.That(PixelFormatMap.ToWic(PixelFormat.Bgra32)).IsEqualTo(WicGuids.PixelFormat32bppBGRA);
        await Assert.That(PixelFormatMap.ToWic(PixelFormat.Cmyk32)).IsEqualTo(WicGuids.PixelFormat32bppCMYK);
        await Assert.That(PixelFormatMap.TryFromWic(WicGuids.PixelFormat32bppPBGRA, out _)).IsFalse();
    }

    [Test]
    public async Task Stored_formats_without_a_wic_layout_widen_without_losing_samples()
    {
        await Assert.That(PixelFormatMap.GetDecodeTarget(PixelFormat.La16)).IsEqualTo(PixelFormat.Bgra32);
        await Assert.That(PixelFormatMap.GetDecodeTarget(PixelFormat.La32)).IsEqualTo(PixelFormat.Rgba64);
        await Assert.That(PixelFormatMap.GetDecodeTarget(PixelFormat.Rgba1010102)).IsEqualTo(PixelFormat.Rgba64);
        await Assert.That(PixelFormatMap.GetDecodeTarget(PixelFormat.GrayHalf)).IsEqualTo(PixelFormat.GrayFloat);
        await Assert.That(PixelFormatMap.GetDecodeTarget(PixelFormat.Bgr565)).IsEqualTo(PixelFormat.Rgb24);
    }

    [Test]
    public async Task Option_values_fall_back_to_defaults_and_check_ranges()
    {
        var values = new OptionValues(new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["Flag"] = true,
            ["Number"] = 7d,
            ["Text"] = "abc",
            ["TooLarge"] = 300d,
        });

        await Assert.That(values.Boolean("Flag", false, "d")).IsTrue();
        await Assert.That(values.Boolean("Other", true, "d")).IsTrue();
        await Assert.That(values.Int32("Number", 1, "d")).IsEqualTo(7);
        await Assert.That(values.Int32("Missing", 5, "d")).IsEqualTo(5);
        await Assert.That(values.Single("Number", 1f, "d")).IsEqualTo(7f);
        await Assert.That(values.String("Text", null, "d")).IsEqualTo("abc");
        await Assert.That(values.String("Missing", null, "d")).IsNull();
        await Assert.That(() => values.Byte("TooLarge", 0, "d")).ThrowsException();
    }

    [Test]
    public async Task Native_frame_buffer_is_aligned_and_shared_with_the_library_image()
    {
        using var pixels = NativeFramePixels.Allocate(PixelFormat.Rgb24, 5, 3);
        nint address;
        int stride;
        unsafe
        {
            address = (nint)pixels.Data;
            stride = (int)pixels.Stride;
            new Span<byte>((void*)pixels.Data, stride * 3).Clear();
            ((byte*)pixels.Data)[stride + 3] = 200;
        }

        var image = (Image<Rgb24>)pixels.Image;

        await Assert.That(address % 64).IsEqualTo((nint)0);
        await Assert.That(stride).IsEqualTo(15);
        await Assert.That(image.Frames[0][1, 1].R).IsEqualTo((byte)200);
    }

    [Test]
    public async Task Decode_limits_follow_the_memory_of_the_machine()
    {
        var limits = CodecConfiguration.Default.Limits;

        await Assert.That(limits.MaxFramePixels).IsGreaterThanOrEqualTo(100_000_000L);
    }
}
