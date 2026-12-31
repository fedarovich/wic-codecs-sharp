using Microsoft.Win32;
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

    [Test]
    [Arguments(null, null, null, 8, 16, 8)]
    [Arguments(null, null, null, 4, 8, 4)]
    [Arguments(null, null, null, 6, 6, 6)]
    [Arguments(null, null, null, 2, 2, 2)]
    [Arguments(null, null, null, 1, 2, 1)]
    [Arguments(null, null, null, 16, 32, 8)]
    [Arguments(null, null, null, 24, 32, 8)]
    [Arguments(null, null, null, 8, 4, 4)]
    [Arguments(null, null, null, 0, 16, 8)]
    [Arguments(null, null, null, 0, 4, 2)]
    [Arguments(null, null, null, 0, 1, 1)]
    [Arguments(null, null, null, 4, 0, 1)]
    public async Task Threads_default_to_one_per_core_up_to_eight(string? environment, object? user, object? machine, int cores, int processors, int expected)
    {
        await Assert.That(CodecSettings.ResolveThreads(environment, user, machine, cores, processors)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1", 4, 6, 1)]
    [Arguments("12", 4, 6, 12)]
    [Arguments(" 3 ", null, null, 3)]
    [Arguments("64", null, null, 16)]
    [Arguments("0", 4, 6, 8)]
    [Arguments("-1", 4, 6, 8)]
    [Arguments("many", 4, 6, 4)]
    [Arguments("", 4, 6, 4)]
    [Arguments(null, 4, 6, 4)]
    [Arguments(null, "5", 6, 5)]
    [Arguments(null, 0, 6, 8)]
    [Arguments(null, null, 6, 6)]
    [Arguments(null, null, "2", 2)]
    [Arguments(null, 1.5, 6, 6)]
    public async Task Threads_follow_the_environment_then_the_user_then_the_machine(string? environment, object? user, object? machine, int expected)
    {
        await Assert.That(CodecSettings.ResolveThreads(environment, user, machine, cores: 8, processors: 16)).IsEqualTo(expected);
    }

    [Test]
    public async Task Thread_setting_is_read_from_the_registry_as_a_number_or_as_text()
    {
        // A scratch key of the current user stands for HKEY_CURRENT_USER or HKEY_LOCAL_MACHINE
        var path = $@"Software\WicCodecsSharp.Tests\{Guid.NewGuid():N}";
        using var root = Registry.CurrentUser.CreateSubKey(path, writable: true);
        try
        {
            var missing = CodecSettings.ReadSetting(root, CodecSettings.ThreadsValue);
            using var settings = root.CreateSubKey(CodecSettings.SettingsKey, writable: true);
            settings.SetValue(CodecSettings.ThreadsValue, 3, RegistryValueKind.DWord);
            var number = CodecSettings.ReadSetting(root, CodecSettings.ThreadsValue);
            settings.SetValue(CodecSettings.ThreadsValue, "5", RegistryValueKind.String);
            var text = CodecSettings.ReadSetting(root, CodecSettings.ThreadsValue);
            settings.SetValue(CodecSettings.ThreadsValue, 6L, RegistryValueKind.QWord);
            var large = CodecSettings.ReadSetting(root, CodecSettings.ThreadsValue);
            settings.SetValue(CodecSettings.ThreadsValue, new byte[] { 2 }, RegistryValueKind.Binary);
            var other = CodecSettings.ReadSetting(root, CodecSettings.ThreadsValue);

            await Assert.That(missing).IsNull();
            await Assert.That(CodecSettings.ResolveThreads(null, missing, null, cores: 8, processors: 16)).IsEqualTo(8);
            await Assert.That(CodecSettings.ResolveThreads(null, number, null, cores: 8, processors: 16)).IsEqualTo(3);
            await Assert.That(CodecSettings.ResolveThreads(null, null, text, cores: 8, processors: 16)).IsEqualTo(5);
            await Assert.That(CodecSettings.ResolveThreads(null, large, null, cores: 8, processors: 16)).IsEqualTo(6);
            await Assert.That(CodecSettings.ResolveThreads(null, other, number, cores: 8, processors: 16)).IsEqualTo(3);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        }
    }

    [Test]
    public async Task Codecs_use_the_number_of_threads_of_the_settings()
    {
        // The tests set the environment variable before the first codec object is created (TestSetup)
        var threads = CodecConfiguration.Default.MaxDegreeOfParallelism;
        var expected = CodecSettings.ResolveThreads(Environment.GetEnvironmentVariable(CodecSettings.ThreadsVariable), user: null, machine: null, cores: 0, Environment.ProcessorCount);

        await Assert.That(Environment.GetEnvironmentVariable(CodecSettings.ThreadsVariable)).IsNotNull();
        await Assert.That(threads).IsEqualTo(CodecSettings.Threads);
        await Assert.That(threads).IsEqualTo(expected);
    }
}
