using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>Every decoder returns the pixels the imaging library decodes, through the COM interfaces of WIC.</summary>
public class DecoderRoundTripTests
{
    public static IEnumerable<(string Key, PixelFormat Stored, PixelFormat Decoded)> PixelFormatCases()
    {
        yield return ("Png", PixelFormat.Rgba32, PixelFormat.Bgra32);
        yield return ("Png", PixelFormat.Rgb24, PixelFormat.Rgb24);
        yield return ("Png", PixelFormat.Gray8, PixelFormat.Gray8);
        yield return ("Png", PixelFormat.Gray16, PixelFormat.Gray16);
        yield return ("Png", PixelFormat.Rgb48, PixelFormat.Rgb48);
        yield return ("Png", PixelFormat.Rgba64, PixelFormat.Rgba64);
        yield return ("Png", PixelFormat.La16, PixelFormat.Bgra32);
        yield return ("Tiff", PixelFormat.Rgba64, PixelFormat.Rgba64);
        yield return ("Tiff", PixelFormat.Gray8, PixelFormat.Gray8);
        yield return ("Tiff", PixelFormat.RgbaFloat, PixelFormat.RgbaFloat);
        yield return ("Tiff", PixelFormat.Cmyk32, PixelFormat.Cmyk32);
        yield return ("Jpeg", PixelFormat.Gray8, PixelFormat.Gray8);
        yield return ("Jpeg", PixelFormat.Cmyk32, PixelFormat.Cmyk32);
        // The library reports half-precision OpenEXR samples as single precision
        yield return ("OpenExr", PixelFormat.RgbaHalf, PixelFormat.RgbaFloat);
        yield return ("OpenExr", PixelFormat.RgbaFloat, PixelFormat.RgbaFloat);
        yield return ("Psd", PixelFormat.Rgba64, PixelFormat.Rgba64);
        yield return ("JpegXl", PixelFormat.Rgba64, PixelFormat.Rgba64);
    }

    public static IEnumerable<string> LosslessAlphaFormats() => ["Png", "Qoi", "Tga", "Tiff", "JpegXl"];

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Decoder_returns_the_pixels_of_the_library(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format);

        using var decoder = TestDecoder.Open(format, data);
        var frameCount = decoder.FrameCount;
        using var frame = decoder.GetFrame(0);
        var actual = frame.Read();
        var expected = Samples.ReferenceDecode(data, actual.Format);

        await Assert.That(frameCount).IsGreaterThanOrEqualTo(1);
        await Assert.That(actual.Width).IsEqualTo(expected.Width);
        await Assert.That(actual.Height).IsEqualTo(expected.Height);
        await Assert.That(actual.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(LosslessAlphaFormats))]
    public async Task Lossless_format_returns_the_source_pixels(string key)
    {
        var format = Samples.Format(key);
        using var source = Samples.Gradient(37, 23);
        var options = key == "JpegXl" ? new Dictionary<string, object> { ["Lossless"] = true } : null;
        var data = Samples.Encode(format, source, options);
        var expected = Samples.ToBuffer(source, PixelFormat.Bgra32);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var actual = frame.Read();

        await Assert.That(actual.Format).IsEqualTo(PixelFormat.Bgra32);
        await Assert.That((actual.Width, actual.Height)).IsEqualTo((37, 23));
        await Assert.That(actual.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(PixelFormatCases))]
    public async Task Decoder_keeps_the_precision_of_the_stored_pixels(string key, PixelFormat stored, PixelFormat decoded)
    {
        var format = Samples.Format(key);
        using var gradient = Samples.Gradient(19, 11, alpha: PixelFormats.HasAlpha(stored));
        using var source = Samples.Convert(gradient, stored);
        var data = Samples.Encode(format, source, key == "JpegXl" ? new Dictionary<string, object> { ["Lossless"] = true } : null);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var actual = frame.Read();
        var expected = Samples.ReferenceDecode(data, decoded);

        await Assert.That(actual.Format).IsEqualTo(decoded);
        await Assert.That(actual.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
    }

    [Test]
    public async Task CopyPixels_returns_a_rectangle_with_the_stride_of_the_caller()
    {
        var format = Samples.Format("Png");
        var data = Samples.EncodeSample(format, 40, 30);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var full = frame.Read();
        var rect = new WICRect { X = 7, Y = 5, Width = 13, Height = 9 };
        const int Stride = (13 * 4) + 12;

        var part = frame.Read(rect, Stride);

        var same = true;
        for (var y = 0; y < rect.Height; y++)
        {
            var expected = full.Pixels.AsSpan(((rect.Y + y) * full.Stride) + (rect.X * 4), rect.Width * 4);
            same &= part.AsSpan(y * Stride, rect.Width * 4).SequenceEqual(expected);
        }

        await Assert.That(same).IsTrue();
    }

    [Test]
    public async Task Frame_is_decoded_once_for_callers_that_copy_in_bands()
    {
        var format = Samples.Format("Jpeg");
        var data = Samples.EncodeSample(format, 64, 64);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var full = frame.Read();

        var bands = new byte[full.Pixels.Length];
        for (var y = 0; y < 64; y += 16)
        {
            frame.Read(new WICRect { X = 0, Y = y, Width = 64, Height = 16 }, full.Stride).CopyTo(bands, y * full.Stride);
        }

        await Assert.That(bands.AsSpan().SequenceEqual(full.Pixels)).IsTrue();
    }

    [Test]
    [Arguments("Bmp")]
    [Arguments("Tga")]
    [Arguments("Png")]
    [Arguments("Jpeg")]
    [Arguments("Gif")]
    [Arguments("Qoi")]
    [Arguments("Tiff")]
    [Arguments("Dds")]
    public async Task Whole_frame_is_the_same_however_often_and_in_whatever_pieces_it_is_copied(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format, 40, 30);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);

        // The first whole copy is decoded straight into the buffer of the caller where the format allows it; what
        // follows comes from memory the frame keeps
        var first = frame.Read();
        var second = frame.Read();
        var bands = new byte[first.Pixels.Length];
        for (var y = 0; y < 30; y += 10)
        {
            frame.Read(new WICRect { X = 0, Y = y, Width = 40, Height = 10 }, first.Stride).CopyTo(bands, y * first.Stride);
        }

        var expected = Samples.ReferenceDecode(data, first.Format);
        await Assert.That(first.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
        await Assert.That(second.Pixels.AsSpan().SequenceEqual(first.Pixels)).IsTrue();
        await Assert.That(bands.AsSpan().SequenceEqual(first.Pixels)).IsTrue();
    }

    [Test]
    [Arguments("Bmp")]
    [Arguments("Png")]
    [Arguments("Dds")]
    public async Task Whole_frame_copied_with_a_wider_stride_leaves_the_padding_alone(string key)
    {
        const int Padding = 12;
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format, 40, 30);
        PixelBuffer expected;
        using (var reference = TestDecoder.Open(format, data))
        using (var frame = reference.GetFrame(0))
        {
            expected = frame.Read();
        }

        using var decoder = TestDecoder.Open(format, data);
        using var padded = decoder.GetFrame(0);
        var stride = expected.Stride + Padding;
        var pixels = new byte[stride * 30];
        pixels.AsSpan().Fill(0xCD);
        var hresult = CopyWhole(padded, pixels, stride, withRectangle: true);

        var rowsMatch = true;
        var paddingUntouched = true;
        for (var y = 0; y < 30; y++)
        {
            rowsMatch &= pixels.AsSpan(y * stride, expected.Stride).SequenceEqual(expected.Pixels.AsSpan(y * expected.Stride, expected.Stride));
            paddingUntouched &= !pixels.AsSpan((y * stride) + expected.Stride, Padding).ContainsAnyExcept((byte)0xCD);
        }

        await Assert.That(hresult).IsEqualTo(0);
        await Assert.That(rowsMatch).IsTrue();
        await Assert.That(paddingUntouched).IsTrue();
    }

    [Test]
    public async Task Whole_frame_is_not_written_to_a_buffer_that_is_too_small()
    {
        var format = Samples.Format("Bmp");
        var data = Samples.EncodeSample(format, 40, 30);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var stride = frame.Size.Width * PixelFormats.GetBytesPerPixel(frame.PixelFormat);
        var small = new byte[(stride * 30) - 1];
        var narrow = new byte[(stride - 1) * 30];

        var tooSmall = CopyWhole(frame, small, stride, withRectangle: false);
        var tooNarrow = CopyWhole(frame, narrow, stride - 1, withRectangle: false);
        var afterwards = frame.Read();

        await Assert.That(tooSmall).IsEqualTo(HResults.WINCODEC_ERR_INSUFFICIENTBUFFER);
        await Assert.That(tooNarrow).IsEqualTo(HResults.WINCODEC_ERR_INVALIDPARAMETER);
        await Assert.That(small.AsSpan().ContainsAnyExcept((byte)0)).IsFalse();
        await Assert.That(afterwards.Pixels.AsSpan().SequenceEqual(Samples.ReferenceDecode(data, afterwards.Format).Pixels)).IsTrue();
    }

    [Test]
    public async Task Scaled_frame_is_the_same_copied_whole_or_in_bands()
    {
        var format = Samples.Format("Jpeg");
        var data = Samples.EncodeSample(format, 640, 480);
        using var decoder = TestDecoder.Open(format, data);
        using var whole = decoder.GetFrame(0);
        using var banded = decoder.GetFrame(0);

        // Whole: straight into the buffer of the caller, then from memory the frame keeps. In bands: always from memory
        var first = ReadScaled(whole, 100, 100, bands: 1);
        var second = ReadScaled(whole, 100, 100, bands: 1);
        var inBands = ReadScaled(banded, 100, 100, bands: 3);

        await Assert.That((first.Width, first.Height)).IsEqualTo((160, 120));
        await Assert.That(second.Pixels.AsSpan().SequenceEqual(first.Pixels)).IsTrue();
        await Assert.That(inBands.Pixels.AsSpan().SequenceEqual(first.Pixels)).IsTrue();
    }

    [Test]
    public async Task Wic_converts_a_frame_of_the_decoder()
    {
        var format = Samples.Format("Qoi");
        using var source = Samples.Gradient(21, 17, alpha: false);
        var data = Samples.Encode(format, source);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var expected = Samples.ToBuffer(source, PixelFormat.Rgb24);

        // The format converter of Windows pulls the pixels through the native interface of the frame
        var converted = Convert(frame.Pointer, WicGuids.PixelFormat24bppRGB);
        byte[] actual;
        try
        {
            actual = Com.CopyPixels(converted, 21 * 3, 17);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.Release(converted);
        }

        await Assert.That(actual.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
    }

    [Test]
    public async Task Scaled_decode_is_offered_by_jpeg_and_matches_the_library()
    {
        var format = Samples.Format("Jpeg");
        var data = Samples.EncodeSample(format, 640, 480);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);

        var (width, height, pixels) = ReadScaled(frame, 100, 100, bands: 3);

        using var stream = new MemoryStream(data);
        using var reader = FrameReader.Open(PixelFormat.Rgb24, stream, new ImageReaderOptions { TargetSize = new Size(100, 100) });
        using var reference = new Image<Rgb24>(reader.Info.Width, reader.Info.Height);
        reader.ReadInto(reference);
        var expected = Samples.ToBuffer(reference, PixelFormat.Rgb24);

        await Assert.That((width, height)).IsEqualTo((160, 120));
        await Assert.That(pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
    }

    [Test]
    public async Task Scaled_decode_of_jpeg_xl_gives_an_eighth_of_a_lossy_photo()
    {
        var format = Samples.Format("JpegXl");
        using var gradient = Samples.Gradient(1024, 768, alpha: false);
        using var source = gradient.CloneAs<Rgb24>();
        var data = Samples.Encode(format, source, new() { ["Lossless"] = false });
        using var decoder = TestDecoder.Open(format, data);
        using var whole = decoder.GetFrame(0);
        using var banded = decoder.GetFrame(0);
        using var full = decoder.GetFrame(0);
        var pixelFormat = whole.PixelFormat;

        // An eighth is the only reduction: a caller that wants more pixels than that gets the whole frame
        var first = ReadScaled(whole, 100, 90, bands: 1);
        var second = ReadScaled(whole, 100, 90, bands: 1);
        var inBands = ReadScaled(banded, 128, 96, bands: 3);
        var tooLarge = ReadScaled(full, 129, 96, bands: 2);

        using var stream = new MemoryStream(data);
        using var reference = Image.Load<Rgb24>(stream, new ImageDecodeOptions { TargetSize = new Size(100, 90) });
        var expected = Samples.ToBuffer(reference, PixelFormat.Rgb24);

        await Assert.That(pixelFormat).IsEqualTo(PixelFormat.Rgb24);
        await Assert.That((first.Width, first.Height)).IsEqualTo((128, 96));
        await Assert.That(first.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
        await Assert.That(second.Pixels.AsSpan().SequenceEqual(first.Pixels)).IsTrue();
        await Assert.That(inBands.Pixels.AsSpan().SequenceEqual(first.Pixels)).IsTrue();
        await Assert.That((tooLarge.Width, tooLarge.Height)).IsEqualTo((1024, 768));
        await Assert.That(tooLarge.Pixels.AsSpan().SequenceEqual(Samples.ReferenceDecode(data, PixelFormat.Rgb24).Pixels)).IsTrue();
    }

    [Test]
    public async Task Jpeg_xl_without_a_reduced_size_gives_the_whole_frame_decoded_once()
    {
        // A lossless file has no image of an eighth of its size, which only shows when it is decoded
        var format = Samples.Format("JpegXl");
        using var gradient = Samples.Gradient(320, 240, alpha: false);
        using var source = gradient.CloneAs<Rgb24>();
        var data = Samples.Encode(format, source, new() { ["Lossless"] = true });
        var expected = Samples.ReferenceDecode(data, PixelFormat.Rgb24);
        using var decoder = TestDecoder.Open(format, data);
        using var banded = decoder.GetFrame(0);
        using var whole = decoder.GetFrame(0);
        using var plain = decoder.GetFrame(0);

        var inBands = ReadScaled(banded, 20, 20, bands: 3);
        var atOnce = ReadScaled(whole, 20, 20, bands: 1);
        var again = ReadScaled(whole, 30, 30, bands: 1);
        var read = plain.Read();

        await Assert.That((inBands.Width, inBands.Height)).IsEqualTo((320, 240));
        await Assert.That(inBands.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
        await Assert.That(atOnce.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
        await Assert.That(again.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
        await Assert.That(read.Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
    }

    [Test]
    [Arguments("Jpeg", true)]
    [Arguments("Jpeg2000", true)]
    [Arguments("JpegXl", true)]
    [Arguments("Png", false)]
    [Arguments("Tiff", false)]
    public async Task Source_transform_is_only_exposed_by_formats_that_scale(string key, bool expected)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);

        var hresult = Com.QueryInterface(frame.Pointer, WicGuids.IID_IWICBitmapSourceTransform);

        await Assert.That(hresult >= 0).IsEqualTo(expected);
        await Assert.That(Com.QueryInterface(frame.Pointer, WicGuids.IID_IWICBitmapSource)).IsEqualTo(0);
        await Assert.That(Com.QueryInterface(frame.Pointer, WicGuids.IID_IWICMetadataBlockReader)).IsEqualTo(0);
    }

    [Test]
    public async Task Large_image_decodes_into_native_memory()
    {
        // 24 megapixels: 72 MB of pixels that must not land on the managed heap of the host
        const int Width = 6000;
        const int Height = 4000;
        var format = Samples.Format("Jpeg");
        byte[] data;
        using (var source = new Image<Rgb24>(Width, Height, new Rgb24(40, 120, 200)))
        {
            source.Frames[0][Width - 1, Height - 1] = new Rgb24(255, 255, 255);
            data = Samples.Encode(format, source);
        }

        // The heap is measured for the whole process, and other tests allocate on it while this one runs: of a few
        // decodes, the one with the smallest growth tells what the decode itself leaves on the heap
        var growth = long.MaxValue;
        for (var attempt = 0; attempt < 4 && growth >= Width * Height; attempt++)
        {
            using var decoder = TestDecoder.Open(format, data);
            using var frame = decoder.GetFrame(0);
            GC.Collect();
            var before = GC.GetTotalMemory(forceFullCollection: true);
            var row = frame.Read(new WICRect { X = 0, Y = 0, Width = Width, Height = 1 }, Width * 3);
            var after = GC.GetTotalMemory(forceFullCollection: true);
            growth = Math.Min(growth, after - before);

            await Assert.That(frame.Size).IsEqualTo((Width, Height));
            await Assert.That(Math.Abs(row[0] - 40)).IsLessThanOrEqualTo(3);
            await Assert.That(Math.Abs(row[2] - 200)).IsLessThanOrEqualTo(3);
        }

        // Under the native AOT DLL the heap of the codec is not the one measured here; the bound is for the managed build
        if (!CodecHost.IsNative)
        {
            await Assert.That(growth).IsLessThan(Width * Height);
        }
    }

    // Asks for the whole frame, with or without naming its rectangle, and returns the HRESULT
    private static unsafe int CopyWhole(TestFrame frame, byte[] pixels, int stride, bool withRectangle)
    {
        var (width, height) = frame.Size;
        return Com.HResultOf(() =>
        {
            var rect = new WICRect { X = 0, Y = 0, Width = width, Height = height };
            fixed (byte* buffer = pixels)
            {
                frame.Frame.CopyPixels(withRectangle ? &rect : null, (uint)stride, (uint)pixels.Length, buffer);
            }
        });
    }

    private static unsafe nint Convert(nint source, Guid pixelFormat)
    {
        nint converted;
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(ComRuntime.WICConvertBitmapSource(&pixelFormat, source, &converted));
        return converted;
    }

    private static unsafe (int Width, int Height, byte[] Pixels) ReadScaled(TestFrame frame, int wantedWidth, int wantedHeight, int bands)
    {
        var iid = WicGuids.IID_IWICBitmapSourceTransform;
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(System.Runtime.InteropServices.Marshal.QueryInterface(frame.Pointer, in iid, out var pointer));
        var transform = ComRuntime.Attach<IWICBitmapSourceTransform>(pointer);
        try
        {
            var width = (uint)wantedWidth;
            var height = (uint)wantedHeight;
            transform.GetClosestSize(&width, &height);
            Guid pixelFormat = default;
            transform.GetClosestPixelFormat(&pixelFormat);
            var stride = (int)width * 3;
            var pixels = new byte[stride * (int)height];
            var bandHeight = (int)height / bands;
            fixed (byte* buffer = pixels)
            {
                for (var y = 0; y < (int)height; y += bandHeight)
                {
                    var rect = new WICRect { X = 0, Y = y, Width = (int)width, Height = Math.Min(bandHeight, (int)height - y) };
                    transform.CopyPixels(&rect, width, height, &pixelFormat, 0, (uint)stride, (uint)(stride * rect.Height), buffer + (y * stride));
                }
            }

            return ((int)width, (int)height, pixels);
        }
        finally
        {
            ComRuntime.Release(transform);
        }
    }
}
