using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>The encoders, driven through the COM interfaces of WIC and checked with the imaging library.</summary>
public class EncoderTests
{
    public static IEnumerable<(string Key, PixelFormat Format)> EncoderPixelFormats()
    {
        foreach (var format in FormatRegistry.All)
        {
            foreach (var pixelFormat in format.EncoderPixelFormats)
            {
                yield return (format.Key, pixelFormat);
            }
        }
    }

    public static IEnumerable<string> LosslessFormats() => ["Png", "Qoi", "Tga", "Tiff", "Bmp"];

    public static IEnumerable<string> AnimatedFormats()
    {
        foreach (var format in FormatRegistry.All)
        {
            if (format.SupportsAnimation)
            {
                yield return format.Key;
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(EncoderPixelFormats))]
    public async Task Encoder_writes_a_file_of_its_format_from_every_pixel_format_it_accepts(string key, PixelFormat pixelFormat)
    {
        var format = Samples.Format(key);
        using var gradient = Samples.Gradient(40, 28, alpha: HasAlpha(format, pixelFormat));
        var source = Samples.ToBuffer(gradient, pixelFormat);

        var data = TestEncoder.Encode(format, new SourceFrame(source));

        using var stream = new MemoryStream(data);
        var info = Image.Identify(stream);
        await Assert.That(info.Format).IsEqualTo(format.Format);
        await Assert.That((info.Width, info.Height)).IsEqualTo((40, 28));
    }

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Encoder_writes_what_the_library_writes_from_the_same_pixels(string key)
    {
        var format = Samples.Format(key);
        var pixelFormat = format.EncoderPixelFormats[0];
        using var gradient = Samples.Gradient(33, 21, alpha: HasAlpha(format, pixelFormat));
        using var image = Samples.Convert(gradient, pixelFormat);
        var expected = Samples.Encode(format, image);

        var actual = TestEncoder.Encode(format, new SourceFrame(Samples.ToBuffer(image, pixelFormat)));

        // A frame of an animation format or of a cursor carries a duration or a hotspot the plain save does not write
        if (format.SupportsAnimation || format.SupportsHotspot)
        {
            var decoded = Samples.ReferenceDecode(actual, PixelFormat.Bgra32);
            await Assert.That(decoded.Pixels.AsSpan().SequenceEqual(Samples.ReferenceDecode(expected, PixelFormat.Bgra32).Pixels)).IsTrue();
        }
        else
        {
            await Assert.That(actual.AsSpan().SequenceEqual(expected)).IsTrue();
        }
    }

    [Test]
    [MethodDataSource(nameof(LosslessFormats))]
    public async Task Lossless_encoder_keeps_every_pixel(string key)
    {
        var format = Samples.Format(key);
        using var gradient = Samples.Gradient(29, 31);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);

        var data = TestEncoder.Encode(format, new SourceFrame(source));

        var decoded = Samples.ReferenceDecode(data, PixelFormat.Bgra32);
        await Assert.That(decoded.Pixels.AsSpan().SequenceEqual(source.Pixels)).IsTrue();
    }

    [Test]
    public async Task Property_bag_lists_every_option_with_its_default()
    {
        foreach (var format in FormatRegistry.All)
        {
            var (count, quality) = ReadPropertyBag(format);

            await Assert.That(count).IsEqualTo(format.EncoderOptions.Count).Because(format.Key);
            if (format.Format == ImageFormat.Jpeg)
            {
                await Assert.That(quality).IsNotNull();
                await Assert.That(quality!.Value).IsGreaterThan(0.5f);
            }
        }
    }

    [Test]
    public async Task Quality_option_changes_the_file()
    {
        var format = Samples.Format("Jpeg");
        using var gradient = Samples.Gradient(128, 128, alpha: false);
        var source = Samples.ToBuffer(gradient, PixelFormat.Rgb24);

        var low = TestEncoder.Encode(format, new SourceFrame(source, new() { ["ImageQuality"] = 0.1f }));
        var high = TestEncoder.Encode(format, new SourceFrame(source, new() { ["ImageQuality"] = 0.95f }));

        await Assert.That(low.Length).IsLessThan(high.Length);
    }

    [Test]
    public async Task Options_reach_the_encoder_of_the_library()
    {
        var format = Samples.Format("Png");
        using var gradient = Samples.Gradient(64, 64);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);
        var options = new Dictionary<string, object> { ["InterlaceOption"] = true, ["FilterOption"] = (byte)5 };
        using var image = Samples.Convert(gradient, PixelFormat.Bgra32);
        var expected = Samples.Encode(format, image, options);
        var defaults = Samples.Encode(format, image);

        var actual = TestEncoder.Encode(format, new SourceFrame(source, options));

        await Assert.That(actual.AsSpan().SequenceEqual(expected)).IsTrue();
        await Assert.That(actual.AsSpan().SequenceEqual(defaults)).IsFalse();
    }

    [Test]
    public async Task Invalid_option_is_reported_when_the_frame_is_initialized()
    {
        var format = Samples.Format("Png");

        var hresult = Com.HResultOf(() => InitializeFrame(format, new() { ["FilterOption"] = (byte)99 }));

        await Assert.That(hresult).IsEqualTo(HResults.WINCODEC_ERR_INVALIDPARAMETER);
    }

    [Test]
    [Arguments("Jpeg", PixelFormat.Bgra32, PixelFormat.Rgb24)]
    [Arguments("Jpeg", PixelFormat.Gray16, PixelFormat.Gray8)]
    [Arguments("Gif", PixelFormat.Rgba64, PixelFormat.Bgra32)]
    [Arguments("Radiance", PixelFormat.Rgb24, PixelFormat.RgbaFloat)]
    [Arguments("Png", PixelFormat.Rgb48, PixelFormat.Rgb48)]
    public async Task SetPixelFormat_answers_the_closest_format_the_encoder_takes(string key, PixelFormat proposed, PixelFormat expected)
    {
        var format = Samples.Format(key);

        var accepted = NegotiatePixelFormat(format, PixelFormatMap.ToWic(proposed));

        await Assert.That(accepted).IsEqualTo(PixelFormatMap.ToWic(expected));
    }

    [Test]
    public async Task SetPixelFormat_maps_formats_the_codecs_do_not_store()
    {
        var png = Samples.Format("Png");

        await Assert.That(NegotiatePixelFormat(png, WicGuids.PixelFormat32bppPBGRA)).IsEqualTo(WicGuids.PixelFormat32bppBGRA);
        await Assert.That(NegotiatePixelFormat(png, WicGuids.PixelFormat24bppBGR)).IsEqualTo(WicGuids.PixelFormat24bppRGB);
        await Assert.That(NegotiatePixelFormat(png, WicGuids.PixelFormat8bppIndexed)).IsEqualTo(WicGuids.PixelFormat32bppBGRA);
        await Assert.That(NegotiatePixelFormat(png, WicGuids.PixelFormatBlackWhite)).IsEqualTo(WicGuids.PixelFormat8bppGray);
    }

    [Test]
    public async Task WriteSource_converts_a_bitmap_of_wic_to_the_format_of_the_encoder()
    {
        var format = Samples.Format("Png");
        using var gradient = Samples.Gradient(30, 20, alpha: false);
        var bgr = Samples.ToBuffer(gradient, PixelFormat.Bgra32);
        var bitmap = Com.CreateWicBitmap(30, 20, WicGuids.PixelFormat32bppBGR, bgr.Pixels, bgr.Stride);
        byte[] data;
        try
        {
            data = EncodeFromSource(format, bitmap, setSizeAndFormat: false);
        }
        finally
        {
            Marshal.Release(bitmap);
        }

        var decoded = Samples.ReferenceDecode(data, PixelFormat.Rgb24);
        await Assert.That((decoded.Width, decoded.Height)).IsEqualTo((30, 20));
        await Assert.That(decoded.Pixels.AsSpan().SequenceEqual(Samples.ToBuffer(gradient, PixelFormat.Rgb24).Pixels)).IsTrue();
    }

    [Test]
    public async Task WriteSource_transcodes_a_frame_of_a_decoder()
    {
        using var gradient = Samples.Gradient(45, 35);
        var qoi = Samples.Encode(Samples.Format("Qoi"), gradient);
        using var decoder = TestDecoder.Open(Samples.Format("Qoi"), qoi);
        using var frame = decoder.GetFrame(0);

        var data = EncodeFromSource(Samples.Format("Tiff"), frame.Pointer, setSizeAndFormat: true);

        var decoded = Samples.ReferenceDecode(data, PixelFormat.Bgra32);
        await Assert.That(decoded.Pixels.AsSpan().SequenceEqual(Samples.ToBuffer(gradient, PixelFormat.Bgra32).Pixels)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(AnimatedFormats))]
    public async Task Several_frames_make_an_animation(string key)
    {
        var format = Samples.Format(key);
        var pixelFormat = format.EncoderPixelFormats[0];
        var frames = new SourceFrame[3];
        for (var i = 0; i < frames.Length; i++)
        {
            using var gradient = Samples.Gradient(32, 32, alpha: false, seed: i * 30);
            frames[i] = new SourceFrame(Samples.ToBuffer(gradient, pixelFormat), format.SupportsLoopCount ? new() { ["FrameDuration"] = (uint)(100 * (i + 1)), ["TotalPlays"] = 2u } : new() { ["FrameDuration"] = (uint)(100 * (i + 1)) });
        }

        var data = TestEncoder.Encode(format, frames);

        using var stream = new MemoryStream(data);
        using var image = Image.Load(stream);
        await Assert.That(image.Frames.Count).IsEqualTo(3);
        await Assert.That(image.Frames[1].Metadata.Duration.TotalMilliseconds).IsEqualTo(200d);
        await Assert.That(image.Frames[2].Metadata.Duration.TotalMilliseconds).IsEqualTo(300d);
        if (format.SupportsLoopCount)
        {
            await Assert.That(image.Animation?.TotalPlays).IsEqualTo(2);
        }
    }

    [Test]
    [Arguments("Gif")]
    [Arguments("WebP")]
    [Arguments("Png")]
    public async Task One_frame_makes_a_still_image(string key)
    {
        var format = Samples.Format(key);
        using var gradient = Samples.Gradient(16, 16, alpha: false);

        var data = TestEncoder.Encode(format, new SourceFrame(Samples.ToBuffer(gradient, format.EncoderPixelFormats[0])));

        using var stream = new MemoryStream(data);
        var info = Image.Identify(stream, new ImageIdentifyOptions { Mode = ImageIdentifyMode.FullScan });
        await Assert.That(info.IsAnimated).IsFalse();
        await Assert.That(info.FrameCount).IsEqualTo(1);
    }

    [Test]
    public async Task Several_frames_make_the_pages_of_a_tiff()
    {
        var format = Samples.Format("Tiff");
        using var first = Samples.Gradient(20, 10);
        using var second = Samples.Gradient(8, 12, alpha: false);

        var data = TestEncoder.Encode(
            format,
            new SourceFrame(Samples.ToBuffer(first, PixelFormat.Bgra32)),
            new SourceFrame(Samples.ToBuffer(second, PixelFormat.Gray16)));

        using var stream = new MemoryStream(data);
        using var collection = ImageCollection.Load(stream);
        await Assert.That(collection.Count).IsEqualTo(2);
        await Assert.That((collection[0].Size.Width, collection[0].Size.Height)).IsEqualTo((20, 10));
        await Assert.That((collection[1].Size.Width, collection[1].Size.Height, collection[1].PixelFormat)).IsEqualTo((8, 12, PixelFormat.Gray16));
    }

    [Test]
    public async Task Several_frames_make_the_sizes_of_an_icon_and_a_cursor_keeps_its_hotspot()
    {
        using var small = Samples.Gradient(16, 16);
        using var large = Samples.Gradient(32, 32);

        var icon = TestEncoder.Encode(
            Samples.Format("Ico"),
            new SourceFrame(Samples.ToBuffer(small, PixelFormat.Bgra32)),
            new SourceFrame(Samples.ToBuffer(large, PixelFormat.Bgra32)));
        var cursor = TestEncoder.Encode(
            Samples.Format("Cur"),
            new SourceFrame(Samples.ToBuffer(large, PixelFormat.Bgra32), new() { ["HotspotX"] = 3, ["HotspotY"] = 5 }));

        using var iconStream = new MemoryStream(icon);
        using var icons = ImageCollection.Load(iconStream);
        using var cursorStream = new MemoryStream(cursor);
        using var cursors = ImageCollection.Load(cursorStream);
        await Assert.That(icons.Format).IsEqualTo(ImageFormat.Ico);
        await Assert.That(icons.Count).IsEqualTo(2);
        await Assert.That(cursors.Format).IsEqualTo(ImageFormat.Cur);
        await Assert.That(cursors[0].Hotspot).IsEqualTo(new Point(3, 5));
    }

    [Test]
    public async Task Resolution_and_color_profile_are_stored()
    {
        var format = Samples.Format("Png");
        using var gradient = Samples.Gradient(8, 8);
        var profile = Meziantou.Framework.Imaging.Metadata.IccProfile.DisplayP3.Data.ToArray();

        var data = TestEncoder.Encode(format, new SourceFrame(Samples.ToBuffer(gradient, PixelFormat.Bgra32), Dpi: 300, ColorProfile: profile));

        using var stream = new MemoryStream(data);
        var metadata = Image.Identify(stream).Metadata;
        await Assert.That(Math.Abs(metadata.Resolution!.HorizontalDpi - 300)).IsLessThan(0.1);
        await Assert.That(metadata.IccProfile).IsNotNull();
        await Assert.That(metadata.IccProfile!.Data.Span.SequenceEqual(profile)).IsTrue();
    }

    [Test]
    public async Task Encoder_reports_state_errors()
    {
        var jpeg = Samples.Format("Jpeg");
        using var gradient = Samples.Gradient(8, 8, alpha: false);
        var source = Samples.ToBuffer(gradient, PixelFormat.Rgb24);

        var secondFrame = Com.HResultOf(() => TestEncoder.Encode(jpeg, new SourceFrame(source), new SourceFrame(source)));
        var noFrame = Com.HResultOf(() => TestEncoder.Encode(jpeg));
        var errors = FrameStateErrors(jpeg, source);

        await Assert.That(secondFrame).IsEqualTo(HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION);
        await Assert.That(noFrame).IsEqualTo(HResults.WINCODEC_ERR_FRAMEMISSING);
        await Assert.That(errors.NotInitialized).IsEqualTo(HResults.WINCODEC_ERR_NOTINITIALIZED);
        await Assert.That(errors.FrameNotInitialized).IsEqualTo(HResults.WINCODEC_ERR_NOTINITIALIZED);
        await Assert.That(errors.PixelsBeforeSize).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
        await Assert.That(errors.TooManyLines).IsEqualTo(HResults.WINCODEC_ERR_CODECTOOMANYSCANLINES);
        await Assert.That(errors.MissingLines).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
        await Assert.That(errors.UncommittedFrame).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
    }

    [Test]
    [Arguments("Bmp", true)]
    [Arguments("Bmp", false)]
    [Arguments("Png", true)]
    [Arguments("Png", false)]
    public async Task Frame_is_described_before_its_pixels(string key, bool wholeFrame)
    {
        // The encoders of Windows refuse the same calls with the same result once the first pixels are written
        var format = Samples.Format(key);
        using var gradient = Samples.Gradient(16, 12);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);

        var (errors, data) = DescribeAfterPixels(format, source, wholeFrame ? source.Height : 1);

        await Assert.That(errors.Resolution).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
        await Assert.That(errors.Size).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
        await Assert.That(errors.PixelFormat).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
        await Assert.That(errors.ColorContexts).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);

        // What was set before the pixels is in the file
        using var stream = new MemoryStream(data);
        var metadata = Image.Identify(stream).Metadata;
        await Assert.That(Math.Abs(metadata.Resolution!.HorizontalDpi - 150)).IsLessThan(0.5);
        await Assert.That(Samples.ReferenceDecode(data, PixelFormat.Bgra32).Pixels.AsSpan().SequenceEqual(source.Pixels)).IsTrue();
    }

    [Test]
    [Arguments("Bmp")]
    [Arguments("Tga")]
    [Arguments("Qoi")]
    [Arguments("Jpeg")]
    [Arguments("Png")]
    [Arguments("Gif")]
    [Arguments("Tiff")]
    [Arguments("Dds")]
    public async Task Pixels_make_the_same_file_however_they_are_handed_over(string key)
    {
        var format = Samples.Format(key);
        var pixelFormat = format.EncoderPixelFormats[0];
        using var gradient = Samples.Gradient(61, 47, alpha: HasAlpha(format, pixelFormat));
        using var image = Samples.Convert(gradient, pixelFormat);
        var source = Samples.ToBuffer(image, pixelFormat);

        var whole = EncodeHandingOver(format, source, Handover.Whole).Data;
        var bands = EncodeHandingOver(format, source, Handover.Bands).Data;
        var widerStride = EncodeHandingOver(format, source, Handover.WiderStride).Data;
        var bitmap = EncodeHandingOver(format, source, Handover.WicBitmap).Data;

        await Assert.That(whole.Length).IsGreaterThan(0);
        await Assert.That(bands.AsSpan().SequenceEqual(whole)).IsTrue();
        await Assert.That(widerStride.AsSpan().SequenceEqual(whole)).IsTrue();
        await Assert.That(bitmap.AsSpan().SequenceEqual(whole)).IsTrue();
    }

    [Test]
    public async Task Whole_frame_is_encoded_while_it_is_handed_over_where_the_format_writes_frames_as_they_come()
    {
        // 256 KB of pixels, four times what the encoder buffers: what is encoded reaches the stream of the host. The
        // frame of a format that writes at once, given in one piece, is encoded from the memory of the caller, during
        // the call; given in bands, it is kept and encoded when it is committed, as every frame of a PNG, which may
        // turn out to be the first of an animation.
        using var gradient = Samples.Gradient(256, 256);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);
        var bmp = Samples.Format("Bmp");

        var whole = EncodeHandingOver(bmp, source, Handover.Whole).WrittenBeforeCommit;
        var bitmap = EncodeHandingOver(bmp, source, Handover.WicBitmap).WrittenBeforeCommit;
        var bands = EncodeHandingOver(bmp, source, Handover.Bands).WrittenBeforeCommit;
        var heldBack = EncodeHandingOver(Samples.Format("Png"), source, Handover.Whole).WrittenBeforeCommit;

        await Assert.That(whole).IsGreaterThan(source.Pixels.Length / 2);
        await Assert.That(bitmap).IsGreaterThan(source.Pixels.Length / 2);
        await Assert.That(bands).IsEqualTo(0L);
        await Assert.That(heldBack).IsEqualTo(0L);
    }

    [Test]
    public async Task Frame_written_but_released_without_commit_makes_no_file()
    {
        using var gradient = Samples.Gradient(16, 12);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);

        var (anotherFrame, commit) = AbandonWrittenFrame(Samples.Format("Bmp"), source);

        await Assert.That(anotherFrame).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
        await Assert.That(commit).IsEqualTo(HResults.WINCODEC_ERR_FRAMEMISSING);
    }

    [Test]
    [Arguments("Bmp", false)]
    [Arguments("Bmp", true)]
    [Arguments("Dds", true)]
    [Arguments("Qoi", false)]
    [Arguments("Qoi", true)]
    [Arguments("Png", true)]
    [Arguments("Tiff", true)]
    public async Task Large_file_leaves_the_stream_of_the_host_with_its_own_size(string key, bool onGlobalMemory)
    {
        // Noise does not compress: every file here is larger than the megabyte from which the encoder sizes the stream
        // of the host ahead of what it writes. BMP and DDS announce their size, the others outgrow what they are given.
        var format = Samples.Format(key);
        var pixelFormat = format.EncoderPixelFormats[0];
        using var noise = Noise(800, 600);
        using var image = Samples.Convert(noise, pixelFormat);
        var expected = Samples.Encode(format, image);
        var stream = onGlobalMemory ? Com.CreateGlobalMemoryStream() : ComRuntime.CreateMemoryStream([]);
        byte[] actual;
        try
        {
            TestEncoder.EncodeTo(stream, format, new SourceFrame(Samples.ToBuffer(image, pixelFormat)));
            actual = TestEncoder.ReadStream(stream);
        }
        finally
        {
            Marshal.Release(stream);
        }

        await Assert.That(expected.Length).IsGreaterThan(1024 * 1024);
        await Assert.That(actual.Length).IsEqualTo(expected.Length);
        await Assert.That(actual.AsSpan().SequenceEqual(expected)).IsTrue();
    }

    [Test]
    [Arguments(1000)]
    [Arguments(4_000_000)]
    public async Task Encoder_writes_from_the_position_of_the_stream_and_keeps_what_lies_around_its_file(int existing)
    {
        const int Start = 100;
        var format = Samples.Format("Bmp");
        using var noise = Noise(800, 600);
        var expected = Samples.Encode(format, noise);
        var content = new byte[existing];
        content.AsSpan().Fill(0xEE);
        var stream = ComRuntime.CreateMemoryStream(content);
        byte[] actual;
        try
        {
            using (var host = new ComStream(stream))
            {
                host.Position = Start;
            }

            TestEncoder.EncodeTo(stream, format, new SourceFrame(Samples.ToBuffer(noise, PixelFormat.Bgra32)));
            actual = TestEncoder.ReadStream(stream);
        }
        finally
        {
            Marshal.Release(stream);
        }

        var end = Start + expected.Length;
        await Assert.That(actual.Length).IsEqualTo(Math.Max(existing, end));
        await Assert.That(actual.AsSpan(0, Start).ContainsAnyExcept((byte)0xEE)).IsFalse();
        await Assert.That(actual.AsSpan(Start, expected.Length).SequenceEqual(expected)).IsTrue();
        await Assert.That(actual.AsSpan(end).ContainsAnyExcept((byte)0xEE)).IsFalse();
    }

    [Test]
    public async Task Stream_is_released_when_the_encoder_commits()
    {
        var format = Samples.Format("Qoi");
        using var gradient = Samples.Gradient(8, 8);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);

        var (duringEncoding, afterCommit) = StreamReferences(format, source);

        await Assert.That(duringEncoding).IsGreaterThan(1);
        await Assert.That(afterCommit).IsEqualTo(1);
    }

#if !NO_HEIC_SUPPORT
    // The sizes an HEIC grid of 512x512 tiles must cope with: even and odd sides, above a tile in one direction or both
    public static IEnumerable<(int Width, int Height, bool Lossless, byte Chroma, bool Grid)> HeicGridCases()
    {
        if (FormatRegistry.Find("Heic") is null)
        {
            yield break;
        }

        const byte Default = (byte)HeicChromaSubsampling.Auto;
        yield return (700, 600, false, Default, true);
        yield return (701, 600, false, Default, false);
        yield return (700, 601, false, Default, false);
        yield return (701, 601, false, Default, false);
        yield return (700, 601, false, (byte)HeicChromaSubsampling.Ratio422, true);
        yield return (701, 600, false, (byte)HeicChromaSubsampling.Ratio422, false);
        yield return (701, 601, false, (byte)HeicChromaSubsampling.Ratio444, true);
        yield return (701, 601, true, Default, true);
        yield return (1, 700, false, Default, false);
        yield return (512, 512, false, Default, false);
        yield return (514, 64, false, Default, true);
    }

    [Test]
    [MethodDataSource(nameof(HeicGridCases))]
    public async Task Heic_encoder_writes_a_grid_where_the_image_allows_one_and_a_whole_image_elsewhere(int width, int height, bool lossless, byte chroma, bool grid)
    {
        var format = Samples.Format("Heic");
        using var gradient = Samples.Gradient(width, height, alpha: false);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);
        var options = new Dictionary<string, object> { ["Lossless"] = lossless, ["ChromaSubsampling"] = chroma, ["Effort"] = 0 };

        var data = TestEncoder.Encode(format, new SourceFrame(source, options));

        var decoded = Samples.ReferenceDecode(data, PixelFormat.Bgra32);
        await Assert.That((decoded.Width, decoded.Height)).IsEqualTo((width, height));
        await Assert.That(data.AsSpan().IndexOf("grid"u8) >= 0).IsEqualTo(grid);
        if (lossless)
        {
            await Assert.That(decoded.Pixels.AsSpan().SequenceEqual(source.Pixels)).IsTrue();
        }
    }

    [Test]
    public async Task Heic_encoder_writes_a_whole_image_when_the_grid_is_turned_off()
    {
        if (FormatRegistry.Find("Heic") is not { } format)
        {
            return;
        }

        using var gradient = Samples.Gradient(700, 600, alpha: false);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);
        var options = new Dictionary<string, object> { ["GridTileWidth"] = 0, ["GridTileHeight"] = 0, ["Effort"] = 0 };

        var data = TestEncoder.Encode(format, new SourceFrame(source, options));

        await Assert.That(data.AsSpan().IndexOf("grid"u8) >= 0).IsFalse();
        await Assert.That(Samples.ReferenceDecode(data, PixelFormat.Bgra32).Width).IsEqualTo(700);
    }

    [Test]
    public async Task Heic_encoder_writes_an_image_sequence_of_odd_size()
    {
        if (FormatRegistry.Find("Heic") is not { } format)
        {
            return;
        }

        using var first = Samples.Gradient(701, 601, alpha: false);
        using var second = Samples.Gradient(701, 601, alpha: false, seed: 1);
        var options = new Dictionary<string, object> { ["Lossless"] = false, ["Effort"] = 0 };

        var data = TestEncoder.Encode(
            format,
            new SourceFrame(Samples.ToBuffer(first, PixelFormat.Bgra32), options),
            new SourceFrame(Samples.ToBuffer(second, PixelFormat.Bgra32), options));

        using var stream = new MemoryStream(data);
        var info = Image.Identify(stream);
        await Assert.That((info.Width, info.Height)).IsEqualTo((701, 601));
    }

#endif

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Avif_encoder_splits_a_large_image_into_tiles_and_keeps_its_pixels(bool lossless)
    {
        var format = Samples.Format("Avif");

        // Large enough for two tiles, with an odd width
        using var gradient = Samples.Gradient(1025, 520, alpha: false);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);
        var tiled = new Dictionary<string, object> { ["Lossless"] = lossless, ["Effort"] = 0 };
        var whole = new Dictionary<string, object>(tiled) { ["AutoTiling"] = false };

        var data = TestEncoder.Encode(format, new SourceFrame(source, tiled));
        var reference = TestEncoder.Encode(format, new SourceFrame(source, whole));

        var decoded = Samples.ReferenceDecode(data, PixelFormat.Bgra32);
        await Assert.That((decoded.Width, decoded.Height)).IsEqualTo((1025, 520));

        // The tiles are coded apart, so the file differs from the one without them
        await Assert.That(data.AsSpan().SequenceEqual(reference)).IsFalse();
        if (lossless)
        {
            await Assert.That(decoded.Pixels.AsSpan().SequenceEqual(source.Pixels)).IsTrue();
        }
        else
        {
            var other = Samples.ReferenceDecode(reference, PixelFormat.Bgra32);
            await Assert.That(Samples.MaxDifference(decoded.Pixels, source.Pixels) <= Samples.MaxDifference(other.Pixels, source.Pixels) + 8).IsTrue();
        }
    }

    // The efforts the encoders of AVIF and HEIC take when the caller sets none, which are not those of the library
    public static IEnumerable<(string Key, bool Lossless, int Effort)> DefaultEfforts()
    {
        yield return ("Avif", true, 5);
        yield return ("Avif", false, 4);
        if (FormatRegistry.Find("Heic") is not null)
        {
            yield return ("Heic", true, 3);
            yield return ("Heic", false, 3);
        }
    }

    [Test]
    [MethodDataSource(nameof(DefaultEfforts))]
    public async Task Encoder_takes_the_effort_of_the_codec_pack_when_none_is_set(string key, bool lossless, int effort)
    {
        var format = Samples.Format(key);
        using var gradient = Samples.Gradient(96, 80, alpha: false);
        var source = Samples.ToBuffer(gradient, PixelFormat.Bgra32);

        var data = TestEncoder.Encode(format, new SourceFrame(source, new() { ["Lossless"] = lossless }));
        var expected = TestEncoder.Encode(format, new SourceFrame(source, new() { ["Lossless"] = lossless, ["Effort"] = effort }));
        var other = TestEncoder.Encode(format, new SourceFrame(source, new() { ["Lossless"] = lossless, ["Effort"] = 0 }));

        await Assert.That(data.AsSpan().SequenceEqual(expected)).IsTrue();
        await Assert.That(data.AsSpan().SequenceEqual(other)).IsFalse();
    }

    private static bool HasAlpha(FormatDescriptor format, PixelFormat pixelFormat) =>
        PixelFormats.HasAlpha(pixelFormat) && format.EncodePixels.HasFlag(PixelCapabilities.Alpha);

    // How the pixels of a frame reach the encoder
    private enum Handover
    {
        Whole,
        Bands,
        WiderStride,
        WicBitmap,
    }

    private static Image<Rgba32> Noise(int width, int height)
    {
        var random = new Random(5);
        var image = new Image<Rgba32>(width, height);
        var frame = image.Frames[0];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var value = random.Next();
                frame[x, y] = new Rgba32((byte)value, (byte)(value >> 8), (byte)(value >> 16), 255);
            }
        }

        return image;
    }

    // Encodes one frame and tells how much of the file was in the stream of the host before the frame was committed
    private static unsafe (byte[] Data, long WrittenBeforeCommit) EncodeHandingOver(FormatDescriptor format, PixelBuffer source, Handover handover)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            long written;
            try
            {
                var pixelFormat = PixelFormatMap.ToWic(source.Format);
                frame.Initialize(bag);
                frame.SetSize((uint)source.Width, (uint)source.Height);
                frame.SetPixelFormat(&pixelFormat);
                switch (handover)
                {
                    case Handover.Whole:
                        Write(frame, source, source.Height);
                        break;

                    case Handover.Bands:
                        var band = (source.Height + 2) / 3;
                        for (var y = 0; y < source.Height; y += band)
                        {
                            var lines = Math.Min(band, source.Height - y);
                            fixed (byte* buffer = &source.Pixels[y * source.Stride])
                            {
                                frame.WritePixels((uint)lines, (uint)source.Stride, (uint)(lines * source.Stride), buffer);
                            }
                        }

                        break;

                    case Handover.WiderStride:
                        var stride = source.Stride + 13;
                        var padded = new byte[stride * source.Height];
                        padded.AsSpan().Fill(0xCD);
                        for (var y = 0; y < source.Height; y++)
                        {
                            source.Pixels.AsSpan(y * source.Stride, source.Stride).CopyTo(padded.AsSpan(y * stride));
                        }

                        fixed (byte* buffer = padded)
                        {
                            frame.WritePixels((uint)source.Height, (uint)stride, (uint)padded.Length, buffer);
                        }

                        break;

                    case Handover.WicBitmap:
                        var bitmap = Com.CreateWicBitmap(source.Width, source.Height, pixelFormat, source.Pixels, source.Stride);
                        try
                        {
                            frame.WriteSource(bitmap, null);
                        }
                        finally
                        {
                            Marshal.Release(bitmap);
                        }

                        break;
                }

                using (var host = new ComStream(stream))
                {
                    written = host.Length;
                }

                frame.Commit();
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }

            encoder.Commit();
            return (TestEncoder.ReadStream(stream), written);
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe ((int Resolution, int Size, int PixelFormat, int ColorContexts) Errors, byte[] Data) DescribeAfterPixels(FormatDescriptor format, PixelBuffer source, int firstLines)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            (int, int, int, int) errors;
            try
            {
                var pixelFormat = PixelFormatMap.ToWic(source.Format);
                frame.Initialize(bag);
                frame.SetSize((uint)source.Width, (uint)source.Height);
                frame.SetPixelFormat(&pixelFormat);
                frame.SetResolution(150, 150);
                Write(frame, source, firstLines);
                errors = (
                    Com.HResultOf(() => frame.SetResolution(300, 300)),
                    Com.HResultOf(() => frame.SetSize((uint)source.Width, (uint)source.Height)),
                    Com.HResultOf(() =>
                    {
                        var again = PixelFormatMap.ToWic(source.Format);
                        frame.SetPixelFormat(&again);
                    }),
                    Com.HResultOf(() => frame.SetColorContexts(0, null)));
                if (firstLines < source.Height)
                {
                    var rest = source.Height - firstLines;
                    fixed (byte* buffer = &source.Pixels[firstLines * source.Stride])
                    {
                        frame.WritePixels((uint)rest, (uint)source.Stride, (uint)(rest * source.Stride), buffer);
                    }
                }

                frame.Commit();
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }

            encoder.Commit();
            return (errors, TestEncoder.ReadStream(stream));
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe (int AnotherFrame, int Commit) AbandonWrittenFrame(FormatDescriptor format, PixelBuffer source)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            try
            {
                var pixelFormat = PixelFormatMap.ToWic(source.Format);
                frame.Initialize(bag);
                frame.SetSize((uint)source.Width, (uint)source.Height);
                frame.SetPixelFormat(&pixelFormat);
                Write(frame, source, source.Height);
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }

            var anotherFrame = Com.HResultOf(() =>
            {
                nint next;
                encoder.CreateNewFrame(&next, null);
            });
            return (anotherFrame, Com.HResultOf(encoder.Commit));
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe (int Count, float? Quality) ReadPropertyBag(FormatDescriptor format)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bagPointer) = TestEncoder.CreateFrame(encoder);
            var bag = ComRuntime.Attach<IPropertyBag2>(bagPointer);
            try
            {
                uint count;
                Marshal.ThrowExceptionForHR(bag.CountProperties(&count));
                float? quality = null;
                fixed (char* name = "ImageQuality")
                {
                    PROPBAG2 property = default;
                    property.pstrName = name;
                    VARIANT value = default;
                    var error = 0;
                    if (bag.Read(1, &property, 0, &value, &error) >= 0 && value.vt == VARIANT.VT_R4)
                    {
                        quality = value.value.r4;
                    }
                }

                return ((int)count, quality);
            }
            finally
            {
                ComRuntime.Release(bag);
                ComRuntime.Release(frame);
            }
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe void InitializeFrame(FormatDescriptor format, Dictionary<string, object> options)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            try
            {
                TestEncoder.SetOptions(format, bag, options);
                frame.Initialize(bag);
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe Guid NegotiatePixelFormat(FormatDescriptor format, Guid proposed)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            try
            {
                frame.Initialize(0);
                frame.SetPixelFormat(&proposed);
                return proposed;
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe byte[] EncodeFromSource(FormatDescriptor format, nint source, bool setSizeAndFormat)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            try
            {
                frame.Initialize(bag);
                if (setSizeAndFormat)
                {
                    var bitmap = ComRuntime.Wrap<IWICBitmapSource>(source);
                    uint width, height;
                    Guid pixelFormat;
                    bitmap.GetSize(&width, &height);
                    bitmap.GetPixelFormat(&pixelFormat);
                    ComRuntime.Release(bitmap);
                    frame.SetSize(width, height);
                    frame.SetPixelFormat(&pixelFormat);
                }

                frame.WriteSource(source, null);
                frame.Commit();
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }

            encoder.Commit();
            return TestEncoder.ReadStream(stream);
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe (int NotInitialized, int FrameNotInitialized, int PixelsBeforeSize, int TooManyLines, int MissingLines, int UncommittedFrame) FrameStateErrors(FormatDescriptor format, PixelBuffer source)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            var notInitialized = Com.HResultOf(() =>
            {
                nint frame;
                encoder.CreateNewFrame(&frame, null);
            });
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            try
            {
                var pixelFormat = PixelFormatMap.ToWic(source.Format);
                var frameNotInitialized = Com.HResultOf(() => frame.SetSize(8, 8));
                frame.Initialize(bag);
                var pixelsBeforeSize = Com.HResultOf(() => Write(frame, source, 1));
                frame.SetSize((uint)source.Width, (uint)source.Height);
                frame.SetPixelFormat(&pixelFormat);
                var tooManyLines = Com.HResultOf(() => Write(frame, source, source.Height + 1));
                Write(frame, source, source.Height - 1);
                var missingLines = Com.HResultOf(frame.Commit);
                var uncommittedFrame = Com.HResultOf(encoder.Commit);
                return (notInitialized, frameNotInitialized, pixelsBeforeSize, tooManyLines, missingLines, uncommittedFrame);
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }

    private static unsafe void Write(IWICBitmapFrameEncode frame, PixelBuffer source, int lines)
    {
        var pixels = new byte[source.Stride * lines];
        source.Pixels.AsSpan(0, Math.Min(pixels.Length, source.Pixels.Length)).CopyTo(pixels);
        fixed (byte* buffer = pixels)
        {
            frame.WritePixels((uint)lines, (uint)source.Stride, (uint)pixels.Length, buffer);
        }
    }

    private static unsafe (int DuringEncoding, int AfterCommit) StreamReferences(FormatDescriptor format, PixelBuffer source)
    {
        var stream = ComRuntime.CreateMemoryStream([]);
        var encoder = ComRuntime.Attach<IWICBitmapEncoder>(CodecHost.CreateInstance(format.EncoderClsid, WicGuids.IID_IWICBitmapEncoder));
        try
        {
            encoder.Initialize(stream, 2);
            var (frame, bag) = TestEncoder.CreateFrame(encoder);
            try
            {
                var pixelFormat = PixelFormatMap.ToWic(source.Format);
                frame.Initialize(bag);
                frame.SetSize((uint)source.Width, (uint)source.Height);
                frame.SetPixelFormat(&pixelFormat);
                Write(frame, source, source.Height);
                frame.Commit();
            }
            finally
            {
                ComRuntime.Release(frame);
                Marshal.Release(bag);
            }

            var during = Com.ReferenceCount(stream);
            encoder.Commit();
            return (during, Com.ReferenceCount(stream));
        }
        finally
        {
            ComRuntime.Release(encoder);
            Marshal.Release(stream);
        }
    }
}
