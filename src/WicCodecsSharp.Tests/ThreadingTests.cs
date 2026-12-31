using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>
/// Large images are decoded and encoded on several threads (<see cref="TestSetup.Threads"/> in the tests), with the
/// result of one thread and without taking the stream of the caller to another thread.
/// </summary>
public class ThreadingTests
{
    // More than the 65,536 pixels from which the library splits its work, with sides that are no multiple of a block
    private const int Width = 419;
    private const int Height = 331;

    private static readonly ImageConfiguration s_oneThread = new()
    {
        DecodingStrictness = CodecConfiguration.Default.DecodingStrictness,
        Limits = CodecConfiguration.Default.Limits,
        MaxDegreeOfParallelism = 1,
    };

    /// <summary>Gets the formats that store an image of the size of these tests: every one but icons and cursors.</summary>
    public static IEnumerable<string> LargeFormats()
    {
        foreach (var format in FormatRegistry.All)
        {
            if (format.Key is not ("Ico" or "Cur" or "Ani"))
            {
                yield return format.Key;
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(LargeFormats))]
    public async Task Large_image_decodes_to_the_pixels_of_one_thread(string key)
    {
        var format = Samples.Format(key);
        var (data, _) = EncodeOnOneThread(format);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var actual = frame.Read();
        var expected = DecodeOnOneThread(data, actual.Format);

        await Assert.That((actual.Width, actual.Height)).IsEqualTo((Width, Height));
        await Assert.That(actual.Pixels.AsSpan().SequenceEqual(expected)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(LargeFormats))]
    public async Task Large_image_encodes_to_the_file_of_one_thread(string key)
    {
        var format = Samples.Format(key);
        var (expected, source) = EncodeOnOneThread(format);

        var actual = TestEncoder.Encode(format, source);

        // A frame of an animation format carries a duration the plain save does not write
        if (format.SupportsAnimation)
        {
            await Assert.That(DecodeOnOneThread(actual, PixelFormat.Bgra32).AsSpan().SequenceEqual(DecodeOnOneThread(expected, PixelFormat.Bgra32))).IsTrue();
        }
        else
        {
            await Assert.That(actual.AsSpan().SequenceEqual(expected)).IsTrue();
        }
    }

    [Test]
    [MethodDataSource(nameof(LargeFormats))]
    public async Task Stream_of_the_caller_is_only_used_on_the_thread_that_calls_the_codec(string key)
    {
        var format = Samples.Format(key);
        var (_, source) = EncodeOnOneThread(format);

        var (caller, written, read, size) = Run();

        await Assert.That(string.Join(',', written)).IsEqualTo($"{caller}");
        await Assert.That(string.Join(',', read)).IsEqualTo($"{caller}");
        await Assert.That(size).IsEqualTo((Width, Height));

        // The codec is called on one thread from start to end: no await in between
        (int Caller, int[] Written, int[] Read, (int Width, int Height) Size) Run()
        {
            var thread = Environment.CurrentManagedThreadId;
            var output = new RecordingStream();
            var pointer = output.GetPointer();
            try
            {
                TestEncoder.EncodeTo(pointer, format, source);
            }
            finally
            {
                Marshal.Release(pointer);
            }

            var input = new RecordingStream(output.ToArray());
            using var decoder = TestDecoder.Open(format, input.GetPointer());
            using var frame = decoder.GetFrame(0);
            var pixels = frame.Read();
            return (thread, output.Threads, input.Threads, (pixels.Width, pixels.Height));
        }
    }

    // The library used directly works on the calling thread unless an image is given a configuration that says otherwise
    private static (byte[] Data, SourceFrame Source) EncodeOnOneThread(FormatDescriptor format)
    {
        var pixelFormat = format.EncoderPixelFormats[0];
        var alpha = format.EncodePixels.HasFlag(PixelCapabilities.Alpha) && PixelFormats.HasAlpha(pixelFormat);
        using var gradient = Samples.Gradient(Width, Height, alpha);
        using var image = Samples.Convert(gradient, pixelFormat);
        return (Samples.Encode(format, image), new SourceFrame(Samples.ToBuffer(image, pixelFormat)));
    }

    private static byte[] DecodeOnOneThread(byte[] data, PixelFormat format)
    {
        using var stream = new MemoryStream(data);
        using var image = PixelDispatch.Load(format, stream, new ImageDecodeOptions { Configuration = s_oneThread, CmykConversion = PixelFormats.IsCmyk(format) ? null : CmykConversionOptions.Default });
        var frame = image.Frames[0];
        var pixels = new byte[frame.Width * frame.Height * PixelFormats.GetBytesPerPixel(format)];
        frame.CopyPixelBytesTo(pixels);
        return pixels;
    }
}
