using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using Meziantou.Framework.Imaging.Metadata;
using WicCodecsSharp.Imaging;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>Animations, collections, metadata, error codes and lifetime of the decoders.</summary>
public class DecoderFeatureTests
{
    public static IEnumerable<string> AnimatedFormats()
    {
        foreach (var format in WicCodecsSharp.Formats.FormatRegistry.All)
        {
            if (format.SupportsAnimation && format.Format != ImageFormat.Ani)
            {
                yield return format.Key;
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(AnimatedFormats))]
    public async Task Animation_exposes_every_composited_frame(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeAnimation(format, frameCount: 3);

        using var decoder = TestDecoder.Open(format, data);
        var frames = decoder.ReadAllFrames();
        var expected = ReadFramesWithLibrary(data, frames[0].Format);

        await Assert.That(frames.Count).IsEqualTo(3);
        for (var i = 0; i < 3; i++)
        {
            await Assert.That(frames[i].Pixels.AsSpan().SequenceEqual(expected[i])).IsTrue().Because($"frame {i} differs");
        }
    }

    [Test]
    [MethodDataSource(nameof(AnimatedFormats))]
    public async Task Animation_frames_can_be_read_in_any_order(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeAnimation(format, frameCount: 4);
        using var decoder = TestDecoder.Open(format, data);
        var expected = ReadFramesWithLibrary(data, decoder.ReadAllFrames()[0].Format);

        foreach (var index in (int[])[3, 0, 2, 2, 1])
        {
            using var frame = decoder.GetFrame(index);
            var actual = frame.Read();

            await Assert.That(actual.Pixels.AsSpan().SequenceEqual(expected[index])).IsTrue().Because($"frame {index} differs");
        }
    }

    [Test]
    public async Task Animated_cursor_exposes_its_steps()
    {
        var format = Samples.Format("Ani");
        var data = Samples.EncodeAnimation(format, frameCount: 3, width: 32, height: 32);

        using var decoder = TestDecoder.Open(format, data);
        var frames = decoder.ReadAllFrames();
        using var stream = new MemoryStream(data);
        using var reference = Image.Load<Bgra32>(stream);

        await Assert.That(frames.Count).IsEqualTo(3);
        for (var i = 0; i < 3; i++)
        {
            var expected = Samples.ToBuffer(reference, PixelFormat.Bgra32, i);
            await Assert.That(frames[i].Pixels.AsSpan().SequenceEqual(expected.Pixels)).IsTrue();
        }
    }

    [Test]
    public async Task Tiff_pages_are_frames_with_their_own_size_and_pixel_format()
    {
        var format = Samples.Format("Tiff");
        using var first = Samples.Gradient(20, 10);
        using var gradient = Samples.Gradient(8, 12, alpha: false);
        using var second = gradient.CloneAs<Gray16>();
        byte[] data;
        using (var collection = ImageCollection.Create(ImageCollectionKind.Pages))
        {
            collection.Add(first);
            collection.Add(second);
            using var stream = new MemoryStream();
            collection.Save(stream, Samples.CreateEncoder(format));
            data = stream.ToArray();
        }

        using var decoder = TestDecoder.Open(format, data);
        var frames = decoder.ReadAllFrames();

        await Assert.That(frames.Count).IsEqualTo(2);
        await Assert.That((frames[0].Width, frames[0].Height, frames[0].Format)).IsEqualTo((20, 10, PixelFormat.Bgra32));
        await Assert.That((frames[1].Width, frames[1].Height, frames[1].Format)).IsEqualTo((8, 12, PixelFormat.Gray16));
        await Assert.That(frames[0].Pixels.AsSpan().SequenceEqual(Samples.ToBuffer(first, PixelFormat.Bgra32).Pixels)).IsTrue();
        await Assert.That(frames[1].Pixels.AsSpan().SequenceEqual(Samples.ToBuffer(second, PixelFormat.Gray16).Pixels)).IsTrue();
    }

    [Test]
    [Arguments("Ico")]
    [Arguments("Cur")]
    public async Task Icon_sizes_are_frames(string key)
    {
        var format = Samples.Format(key);
        using var small = Samples.Gradient(16, 16);
        using var large = Samples.Gradient(48, 48);
        byte[] data;
        using (var collection = ImageCollection.Create(ImageCollectionKind.Representations))
        {
            collection.Add(small);
            collection.Add(large);
            using var stream = new MemoryStream();
            collection.Save(stream, Samples.CreateEncoder(format));
            data = stream.ToArray();
        }

        using var decoder = TestDecoder.Open(format, data);
        var frames = decoder.ReadAllFrames();
        var sizes = frames.Select(f => f.Width).Order().ToArray();

        await Assert.That(sizes.SequenceEqual((int[])[16, 48])).IsTrue();
        var decodedLarge = frames.Single(f => f.Width == 48);
        await Assert.That(decodedLarge.Pixels.AsSpan().SequenceEqual(Samples.ToBuffer(large, PixelFormat.Bgra32).Pixels)).IsTrue();
    }

    [Test]
    public async Task Frame_reports_resolution_and_color_profile()
    {
        var format = Samples.Format("Png");
        using var source = Samples.Gradient(8, 8);
        source.Metadata.Resolution = new ImageResolution(300, 150);
        source.Metadata.IccProfile = IccProfile.Srgb;
        var data = Samples.Encode(format, source);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var (dpiX, dpiY) = frame.Resolution;
        var profile = frame.ReadColorProfile();

        await Assert.That(Math.Abs(dpiX - 300)).IsLessThan(0.1);
        await Assert.That(Math.Abs(dpiY - 150)).IsLessThan(0.1);
        await Assert.That(profile).IsNotNull();
        await Assert.That(profile!.AsSpan().SequenceEqual(IccProfile.Srgb.Data.Span)).IsTrue();
    }

    [Test]
    public async Task Frame_without_metadata_reports_96_dpi_and_no_profile()
    {
        var format = Samples.Format("Qoi");
        var data = Samples.EncodeSample(format);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);

        await Assert.That(frame.Resolution).IsEqualTo((96d, 96d));
        await Assert.That(frame.ReadColorProfile()).IsNull();
        await Assert.That(BlockCount(frame)).IsEqualTo(0);
    }

    [Test]
    [Arguments("Jpeg")]
    [Arguments("Qoi")]
    public async Task Frame_without_metadata_gives_a_query_reader_that_finds_nothing(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var hresult = Com.HResultOf(() => QueryUInt16(frame, "/app1/ifd/{ushort=274}"));

        await Assert.That(hresult).IsEqualTo(unchecked((int)0x88982F40));
    }

    [Test]
    [Arguments("Jpeg")]
    [Arguments("Png")]
    [Arguments("JpegXl")]
    public async Task Exif_and_xmp_are_readable_with_the_metadata_query_language_of_wic(string key)
    {
        var format = Samples.Format(key);
        using var source = Samples.Gradient(8, 8, alpha: false);

        // A TIFF structure with one directory entry: Orientation (274) = 6
        source.Metadata.ExifProfile = new ExifProfile(new MetadataBlob((byte[])[0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00, 0x01, 0x00, 0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]));
        source.Metadata.Orientation = ExifOrientation.RightTop;
        source.Metadata.XmpProfile = new XmpProfile(new MetadataBlob("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmp:Rating=\"4\"/></rdf:RDF></x:xmpmeta>"u8));
        var data = Samples.Encode(format, source);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var blocks = BlockCount(frame);
        var orientation = QueryUInt16(frame, "/ifd/{ushort=274}");
        var rating = QueryString(frame, "/xmp/xmp:Rating");

        await Assert.That(blocks).IsEqualTo(2);
        await Assert.That(orientation).IsEqualTo((ushort)6);
        await Assert.That(rating).IsEqualTo("4");
    }

    [Test]
    public async Task Decoder_rejects_the_files_of_other_formats()
    {
        var png = Samples.EncodeSample(Samples.Format("Png"));

        var wrongFormat = Com.HResultOf(() => TestDecoder.Open(Samples.Format("Jpeg"), png).Dispose());
        var noImage = Com.HResultOf(() => TestDecoder.Open(Samples.Format("Png"), "This is not an image at all."u8).Dispose());
        var empty = Com.HResultOf(() => TestDecoder.Open(Samples.Format("Png"), []).Dispose());

        await Assert.That(wrongFormat).IsEqualTo(HResults.WINCODEC_ERR_UNKNOWNIMAGEFORMAT);
        await Assert.That(noImage).IsEqualTo(HResults.WINCODEC_ERR_UNKNOWNIMAGEFORMAT);
        await Assert.That(empty < 0).IsTrue();
    }

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Truncated_file_fails_with_an_error_code_and_never_crashes(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format, 64, 64);

        foreach (var length in (int[])[data.Length / 2, data.Length / 4, 24, 3])
        {
            var truncated = data.AsSpan(0, Math.Min(length, data.Length)).ToArray();
            var hresult = Com.HResultOf(() =>
            {
                using var decoder = TestDecoder.Open(format, truncated);
                decoder.ReadAllFrames();
            });

            // Lenient decoding may salvage the rows that are present; what matters is a clean outcome
            await Assert.That(hresult <= 0).IsTrue();
            await Assert.That(hresult).IsNotEqualTo(HResults.WINCODEC_ERR_INTERNALERROR).Because($"{key} truncated to {truncated.Length} bytes");
        }
    }

    [Test]
    public async Task Decoder_reports_state_and_argument_errors()
    {
        var format = Samples.Format("Png");
        var data = Samples.EncodeSample(format, 10, 10);
        using var uninitialized = TestDecoder.Create(format, data);
        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);

        var notInitialized = Com.HResultOf(() => _ = uninitialized.FrameCount);
        var initializedTwice = Com.HResultOf(() => decoder.Decoder.Initialize(decoder.Stream, 0));
        var frameMissing = Com.HResultOf(() => decoder.GetFrame(1).Dispose());
        var smallBuffer = Com.HResultOf(() => CopyWithBufferSize(frame, 10 * 4 * 9));
        var smallStride = Com.HResultOf(() => frame.Read(new WICRect { Width = 10, Height = 10 }, 39));
        var outside = Com.HResultOf(() => frame.Read(new WICRect { X = 5, Y = 5, Width = 10, Height = 2 }, 40));

        await Assert.That(notInitialized).IsEqualTo(HResults.WINCODEC_ERR_NOTINITIALIZED);
        await Assert.That(initializedTwice).IsEqualTo(HResults.WINCODEC_ERR_WRONGSTATE);
        await Assert.That(frameMissing).IsEqualTo(HResults.WINCODEC_ERR_FRAMEMISSING);
        await Assert.That(smallBuffer).IsEqualTo(HResults.WINCODEC_ERR_INSUFFICIENTBUFFER);
        await Assert.That(smallStride).IsEqualTo(HResults.WINCODEC_ERR_INVALIDPARAMETER);
        await Assert.That(outside).IsEqualTo(HResults.WINCODEC_ERR_INVALIDPARAMETER);
    }

    [Test]
    public async Task QueryCapability_answers_for_its_own_format_and_restores_the_stream()
    {
        var png = Samples.EncodeSample(Samples.Format("Png"));
        using var pngDecoder = TestDecoder.Create(Samples.Format("Png"), png);
        using var jpegDecoder = TestDecoder.Create(Samples.Format("Jpeg"), png);

        var (own, ownPosition) = QueryCapability(pngDecoder, seekTo: 5);
        var (other, otherPosition) = QueryCapability(jpegDecoder, seekTo: 7);

        // CanDecodeAllImages | CanEnumerateMetadata | CanDecodeThumbnail: more than the decoders of Windows answer
        await Assert.That(own).IsEqualTo(0x1Au);
        await Assert.That(ownPosition).IsEqualTo(5L);
        await Assert.That(other).IsEqualTo(0u);
        await Assert.That(otherPosition).IsEqualTo(7L);
    }

    [Test]
    [MethodDataSource(typeof(DecoderRoundTripTests), nameof(DecoderRoundTripTests.PixelFormatCases))]
    public async Task Frame_of_every_pixel_format_gives_a_thumbnail(string key, PixelFormat stored, PixelFormat decoded)
    {
        var format = Samples.Format(key);
        using var gradient = Samples.Gradient(640, 400, alpha: PixelFormats.HasAlpha(stored));
        using var source = Samples.Convert(gradient, stored);
        var data = Samples.Encode(format, source);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var thumbnail = frame.ReadThumbnail();

        await Assert.That(frame.PixelFormat).IsEqualTo(decoded);
        await Assert.That((thumbnail.Width, thumbnail.Height)).IsEqualTo((256, 160));
        await Assert.That(thumbnail.Pixels.AsSpan().ContainsAnyExcept(thumbnail.Pixels[0])).IsTrue();
    }

    [Test]
    [Arguments("Png")]
    [Arguments("Jpeg")]
    [Arguments("Qoi")]
    public async Task Thumbnail_shows_the_whole_frame(string key)
    {
        // Red grows from left to right and green from top to bottom
        var format = Samples.Format(key);
        using var source = Samples.Gradient(1024, 512, alpha: false);
        var data = Samples.Encode(format, source);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var thumbnail = frame.ReadThumbnail();

        await Assert.That((thumbnail.Width, thumbnail.Height)).IsEqualTo((256, 128));
        foreach (var (x, y) in ((int, int)[])[(2, 2), (128, 64), (253, 125), (20, 110), (230, 15)])
        {
            var pixel = thumbnail.Pixels.AsSpan((y * thumbnail.Stride) + (x * 4), 4).ToArray();
            await Assert.That(Math.Abs(pixel[2] - x)).IsLessThanOrEqualTo(6);
            await Assert.That(Math.Abs(pixel[1] - (y * 255 / 127))).IsLessThanOrEqualTo(6);
        }
    }

    [Test]
    public async Task Thumbnail_of_a_lossy_jpeg_xl_photo_shows_the_whole_frame()
    {
        // Decoded at an eighth of the size; red grows from left to right and green from top to bottom
        var format = Samples.Format("JpegXl");
        using var gradient = Samples.Gradient(2400, 1200, alpha: false);
        using var source = gradient.CloneAs<Rgb24>();
        var data = Samples.Encode(format, source, new() { ["Lossless"] = false });

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var thumbnail = frame.ReadThumbnail();

        await Assert.That((thumbnail.Width, thumbnail.Height)).IsEqualTo((256, 128));
        foreach (var (x, y) in ((int, int)[])[(2, 2), (128, 64), (253, 125), (20, 110), (230, 15)])
        {
            var pixel = thumbnail.Pixels.AsSpan((y * thumbnail.Stride) + (x * 4), 4).ToArray();
            await Assert.That(Math.Abs(pixel[2] - x)).IsLessThanOrEqualTo(8);
            await Assert.That(Math.Abs(pixel[1] - (y * 255 / 127))).IsLessThanOrEqualTo(8);
        }
    }

    [Test]
    public async Task Frame_of_thumbnail_size_is_its_own_thumbnail()
    {
        var format = Samples.Format("Png");
        var data = Samples.EncodeSample(format, 256, 100);

        using var decoder = TestDecoder.Open(format, data);
        using var frame = decoder.GetFrame(0);
        var full = frame.Read();
        var thumbnail = frame.ReadThumbnail();

        await Assert.That((thumbnail.Width, thumbnail.Height)).IsEqualTo((256, 100));
        await Assert.That(thumbnail.Pixels.AsSpan().SequenceEqual(full.Pixels)).IsTrue();
    }

    [Test]
    public async Task Stream_is_released_with_the_last_of_the_decoder_and_its_frames()
    {
        var format = Samples.Format("Png");
        var data = Samples.EncodeSample(format);
        var decoder = TestDecoder.Open(format, data);
        var stream = decoder.Stream;
        Marshal.AddRef(stream);
        try
        {
            var frame = decoder.GetFrame(0);
            frame.Read();
            var whileOpen = Com.ReferenceCount(stream);

            // A caller may release the decoder first: the frame keeps the stream alive, and only the frame
            decoder.ReleaseDecoderOnly();
            var withFrameOnly = Com.ReferenceCount(stream);
            frame.Dispose();
            var afterFrame = Com.ReferenceCount(stream);
            decoder.Dispose();
            var afterAll = Com.ReferenceCount(stream);

            await Assert.That(whileOpen).IsGreaterThan(2);
            await Assert.That(withFrameOnly).IsGreaterThan(2);
            await Assert.That(afterFrame).IsEqualTo(2);
            await Assert.That(afterAll).IsEqualTo(1);
        }
        finally
        {
            Marshal.Release(stream);
        }
    }

    [Test]
    public async Task Class_factory_follows_the_rules_of_com()
    {
        var png = Samples.Format("Png");

        var unknownClass = CodecHost.TryGetClassFactory(Guid.NewGuid(), out _);
        var unknownInterface = Com.HResultOf(() => Marshal.Release(CodecHost.CreateInstance(png.DecoderClsid, Guid.NewGuid())));
        var decoderAsEncoder = Com.HResultOf(() => Marshal.Release(CodecHost.CreateInstance(png.DecoderClsid, WicGuids.IID_IWICBitmapEncoder)));
        var aggregation = CreateAggregated(png.DecoderClsid);

        await Assert.That(unknownClass).IsEqualTo(HResults.CLASS_E_CLASSNOTAVAILABLE);
        await Assert.That(unknownInterface).IsEqualTo(HResults.E_NOINTERFACE);
        await Assert.That(decoderAsEncoder).IsEqualTo(HResults.E_NOINTERFACE);
        await Assert.That(aggregation).IsEqualTo(HResults.CLASS_E_NOAGGREGATION);
    }

    private static List<byte[]> ReadFramesWithLibrary(byte[] data, PixelFormat format)
    {
        using var stream = new MemoryStream(data);
        using var reader = FrameReader.Open(format, stream, new ImageReaderOptions { Configuration = CodecConfiguration.Default });
        var frames = new List<byte[]>();
        using var canvas = NativeFramePixels.Allocate(format, reader.Info.Width, reader.Info.Height);
        while (reader.ReadInto(canvas.Image))
        {
            frames.Add(Samples.ToBuffer(canvas.Image, format).Pixels);
        }

        return frames;
    }

    private static unsafe void CopyWithBufferSize(TestFrame frame, int bufferSize)
    {
        var pixels = new byte[bufferSize];
        fixed (byte* buffer = pixels)
        {
            frame.Frame.CopyPixels(null, 40, (uint)bufferSize, buffer);
        }
    }

    private static unsafe (uint Capability, long Position) QueryCapability(TestDecoder decoder, long seekTo)
    {
        using var stream = new ComStream(decoder.Stream);
        stream.Position = seekTo;
        uint capability;
        decoder.Decoder.QueryCapability(decoder.Stream, &capability);
        return (capability, stream.Position);
    }

    private static unsafe int CreateAggregated(Guid clsid)
    {
        Marshal.ThrowExceptionForHR(CodecHost.TryGetClassFactory(clsid, out var pointer));
        var factory = ComRuntime.Attach<IClassFactory>(pointer);
        try
        {
            // Any object will do as the outer unknown: the codecs must refuse to be aggregated
            return Com.HResultOf(() =>
            {
                var iid = WicGuids.IID_IUnknown;
                nint result;
                factory.CreateInstance(pointer, &iid, &result);
            });
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    private static unsafe int BlockCount(TestFrame frame)
    {
        var iid = WicGuids.IID_IWICMetadataBlockReader;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(frame.Pointer, in iid, out var pointer));
        var blocks = ComRuntime.Attach<IWICMetadataBlockReader>(pointer);
        try
        {
            uint count;
            blocks.GetCount(&count);
            return (int)count;
        }
        finally
        {
            ComRuntime.Release(blocks);
        }
    }

    private static unsafe ushort QueryUInt16(TestFrame frame, string query)
    {
        VARIANT value = default;
        Query(frame, query, &value);
        var result = value.vt == VARIANT.VT_UI2 ? unchecked((ushort)value.value.i2) : throw new InvalidOperationException($"Unexpected type {value.vt}.");
        PropVariantClear(&value);
        return result;
    }

    private static unsafe string QueryString(TestFrame frame, string query)
    {
        const ushort VT_LPSTR = 30;
        const ushort VT_LPWSTR = 31;
        VARIANT value = default;
        Query(frame, query, &value);
        var result = value.vt switch
        {
            VT_LPWSTR => Marshal.PtrToStringUni(value.value.ptr)!,
            VT_LPSTR => Marshal.PtrToStringUTF8(value.value.ptr)!,
            VARIANT.VT_BSTR => Marshal.PtrToStringBSTR(value.value.ptr),
            _ => throw new InvalidOperationException($"Unexpected type {value.vt}."),
        };
        PropVariantClear(&value);
        return result;
    }

    private static unsafe void Query(TestFrame frame, string query, VARIANT* value)
    {
        nint pointer;
        frame.Frame.GetMetadataQueryReader(&pointer);
        var reader = ComRuntime.Attach<IWICMetadataQueryReader>(pointer);
        try
        {
            fixed (char* name = query)
            {
                reader.GetMetadataByName(name, value);
            }
        }
        finally
        {
            ComRuntime.Release(reader);
        }
    }

    [DllImport("ole32.dll")]
    private static extern unsafe int PropVariantClear(VARIANT* value);
}
