using Meziantou.Framework.Imaging;
using WicCodecsSharp.Interop;
using static WicCodecsSharp.Formats.PixelCapabilities;

namespace WicCodecsSharp.Formats;

/// <summary>
/// The table of the image formats: the single source of the COM classes, of the registration (self-registration and
/// installer) and of the documentation.
/// </summary>
internal static class FormatRegistry
{
    /// <summary>The name of the codec pack, which the names of the codecs end with.</summary>
    public const string ProductName = "WIC Codecs Sharp";

    /// <summary>The author of the codecs, as WIC reports it for each of them.</summary>
    public const string Author = "Pavel Fedarovich";

    private const PixelCapabilities Color8 = Depth8 | Alpha | Gray;
    private const PixelCapabilities Color16 = Depth8 | Depth16 | Alpha | Gray;

    private static FormatDescriptor[]? s_all;

    /// <summary>The kinds of GUIDs derived from the base GUID of the codec pack.</summary>
    public enum GuidKind : byte
    {
        /// <summary>The vendor GUID.</summary>
        Vendor = 0,

        /// <summary>The CLSID of a decoder.</summary>
        Decoder = 1,

        /// <summary>The CLSID of an encoder.</summary>
        Encoder = 2,

        /// <summary>The container format GUID of a format WIC does not define.</summary>
        Container = 3,
    }

    /// <summary>Gets the vendor GUID of the codecs.</summary>
    public static Guid VendorGuid { get; } = MakeGuid(GuidKind.Vendor, ImageFormat.Unknown);

    /// <summary>Gets every format, in the order of <see cref="ImageFormat"/>.</summary>
    public static IReadOnlyList<FormatDescriptor> All => s_all ??= Create();

    /// <summary>
    /// Derives a GUID of the codec pack: <c>5749KKFF-7C1E-4B5A-9D3F-5743A9C0D5E1</c>, where <c>KK</c> is the kind and
    /// <c>FF</c> the value of the <see cref="ImageFormat"/> member.
    /// </summary>
    /// <param name="kind">The kind of GUID.</param>
    /// <param name="format">The format.</param>
    /// <returns>The GUID.</returns>
    public static Guid MakeGuid(GuidKind kind, ImageFormat format) =>
        new(0x57490000u | ((uint)kind << 8) | (uint)format, 0x7C1E, 0x4B5A, 0x9D, 0x3F, 0x57, 0x43, 0xA9, 0xC0, 0xD5, 0xE1);

    /// <summary>Finds a format by its key, ignoring case.</summary>
    /// <param name="key">The name of an <see cref="ImageFormat"/> member.</param>
    /// <returns>The format, or <see langword="null"/>.</returns>
    public static FormatDescriptor? Find(string key)
    {
        foreach (var format in All)
        {
            if (string.Equals(format.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return format;
            }
        }

        return null;
    }

    /// <summary>Finds the format and the kind of codec of a CLSID.</summary>
    /// <param name="clsid">The CLSID asked of the class factory.</param>
    /// <param name="format">The format of the codec.</param>
    /// <param name="isEncoder">Whether the CLSID is the one of the encoder.</param>
    /// <returns><see langword="true"/> when the CLSID is one of the codecs.</returns>
    public static bool TryFindClass(in Guid clsid, out FormatDescriptor format, out bool isEncoder)
    {
        foreach (var candidate in All)
        {
            if (candidate.DecoderClsid == clsid)
            {
                (format, isEncoder) = (candidate, false);
                return true;
            }

            if (candidate.EncoderClsid == clsid)
            {
                (format, isEncoder) = (candidate, true);
                return true;
            }
        }

        (format, isEncoder) = (null!, false);
        return false;
    }

    private static Guid Container(ImageFormat format) => MakeGuid(GuidKind.Container, format);

    private static FormatDescriptor[] Create() =>
    [
        new()
        {
            Key = "Png", Format = ImageFormat.Png, DisplayName = "PNG", ContainerFormat = WicGuids.ContainerFormatPng, InboxOverlap = true,
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.AnimationBuffered, DecodePixels = Color16, EncodePixels = Color16,
            SupportsAnimation = true, SupportsMultiframe = true, SupportsLossless = true,
            Patterns = [SignaturePattern.Bytes(0, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)],
            EncoderFactory = EncoderFactories.Png,
        },
        new()
        {
            Key = "Gif", Format = ImageFormat.Gif, DisplayName = "GIF", ContainerFormat = WicGuids.ContainerFormatGif, InboxOverlap = true,
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.AnimationStreamed, DecodePixels = Depth8 | Alpha, EncodePixels = Color8,
            SupportsAnimation = true, SupportsMultiframe = true, SupportsLossless = true,
            Patterns = [SignaturePattern.Ascii(0, "GIF87a"), SignaturePattern.Ascii(0, "GIF89a")],
            EncoderFactory = EncoderFactories.Gif,
        },
        new()
        {
            Key = "Jpeg", Format = ImageFormat.Jpeg, DisplayName = "JPEG", ContainerFormat = WicGuids.ContainerFormatJpeg, InboxOverlap = true,
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single,
            DecodePixels = Depth8 | Depth16 | Gray | PixelCapabilities.Cmyk, EncodePixels = Depth8 | Gray | PixelCapabilities.Cmyk,
            SupportsLossless = true, SupportsScaledDecode = true,
            Patterns = [SignaturePattern.Bytes(0, 0xFF, 0xD8, 0xFF)],
            EncoderFactory = EncoderFactories.Jpeg,
        },
        new()
        {
            Key = "WebP", Format = ImageFormat.WebP, DisplayName = "WebP", ContainerFormat = WicGuids.ContainerFormatWebp,
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.AnimationStreamed, DecodePixels = Depth8 | Alpha, EncodePixels = Color8,
            SupportsAnimation = true, SupportsMultiframe = true, SupportsLossless = true,
            Patterns = [SignaturePattern.Masked(0, (byte)'R', (byte)'I', (byte)'F', (byte)'F', null, null, null, null, (byte)'W', (byte)'E', (byte)'B', (byte)'P')],
            EncoderFactory = EncoderFactories.WebP,
        },
        new()
        {
            Key = "Qoi", Format = ImageFormat.Qoi, DisplayName = "QOI", ContainerFormat = Container(ImageFormat.Qoi),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single, DecodePixels = Depth8 | Alpha, EncodePixels = Depth8 | Alpha,
            SupportsLossless = true,
            Patterns = [SignaturePattern.Ascii(0, "qoif")],
            EncoderFactory = EncoderFactories.Qoi,
        },
        new()
        {
            Key = "Bmp", Format = ImageFormat.Bmp, DisplayName = "BMP", ContainerFormat = WicGuids.ContainerFormatBmp, InboxOverlap = true,
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single, DecodePixels = Depth8 | Alpha, EncodePixels = Color8,
            SupportsLossless = true, StoresPixelsUncompressed = true,
            Patterns = [SignaturePattern.Ascii(0, "BM")],
            EncoderFactory = EncoderFactories.Bmp,
        },
        new()
        {
            Key = "Tga", Format = ImageFormat.Tga, DisplayName = "TGA", ContainerFormat = Container(ImageFormat.Tga),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single, DecodePixels = Color8, EncodePixels = Color8,
            SupportsLossless = true, StoresPixelsUncompressed = true,
            Patterns = CreateTgaPatterns(),
            EncoderFactory = EncoderFactories.Tga,
        },
        new()
        {
            Key = "Pnm", Format = ImageFormat.Pnm, DisplayName = "Netpbm", ContainerFormat = Container(ImageFormat.Pnm),
            DecodeModel = DecodeModel.Collection, CollectionKind = ImageCollectionKind.Pages, EncodeModel = EncodeModel.Single,
            DecodePixels = Color16, EncodePixels = Color16,
            SupportsMultiframe = true, SupportsLossless = true, StoresPixelsUncompressed = true,
            Patterns = CreatePnmPatterns(),
            EncoderFactory = EncoderFactories.Pnm,
        },
        new()
        {
            Key = "Tiff", Format = ImageFormat.Tiff, DisplayName = "TIFF", ContainerFormat = WicGuids.ContainerFormatTiff, InboxOverlap = true,
            DecodeModel = DecodeModel.Collection, CollectionKind = ImageCollectionKind.Pages, EncodeModel = EncodeModel.Collection,
            DecodePixels = Color16 | Float | PixelCapabilities.Cmyk, EncodePixels = Color16 | Float | PixelCapabilities.Cmyk,
            SupportsMultiframe = true, SupportsLossless = true,
            Patterns = CreateTiffPatterns(),
            EncoderFactory = EncoderFactories.Tiff,
        },
        new()
        {
            Key = "Ico", Format = ImageFormat.Ico, DisplayName = "ICO", ContainerFormat = WicGuids.ContainerFormatIco, InboxOverlap = true,
            DecodeModel = DecodeModel.Collection, CollectionKind = ImageCollectionKind.Representations, EncodeModel = EncodeModel.Collection,
            DecodePixels = Depth8 | Alpha, EncodePixels = Depth8 | Alpha,
            SupportsMultiframe = true, SupportsLossless = true,
            Patterns = [SignaturePattern.Bytes(0, 0x00, 0x00, 0x01, 0x00)],
            EncoderFactory = EncoderFactories.Ico,
        },
        new()
        {
            Key = "Cur", Format = ImageFormat.Cur, DisplayName = "CUR", ContainerFormat = Container(ImageFormat.Cur), InboxOverlap = true,
            DecodeModel = DecodeModel.Collection, CollectionKind = ImageCollectionKind.Representations, EncodeModel = EncodeModel.Collection,
            DecodePixels = Depth8 | Alpha, EncodePixels = Depth8 | Alpha,
            SupportsMultiframe = true, SupportsLossless = true,
            Patterns = CreateCursorPatterns(),
            EncoderFactory = EncoderFactories.Cur,
        },
        new()
        {
            Key = "Ani", Format = ImageFormat.Ani, DisplayName = "ANI", ContainerFormat = Container(ImageFormat.Ani),
            DecodeModel = DecodeModel.Whole, EncodeModel = EncodeModel.AnimationStreamed, DecodePixels = Depth8 | Alpha, EncodePixels = Depth8 | Alpha,
            SupportsAnimation = true, SupportsMultiframe = true, SupportsLossless = true,
            Patterns = [SignaturePattern.Masked(0, (byte)'R', (byte)'I', (byte)'F', (byte)'F', null, null, null, null, (byte)'A', (byte)'C', (byte)'O', (byte)'N')],
            EncoderFactory = EncoderFactories.Ani,
        },
        new()
        {
            Key = "Avif", Format = ImageFormat.Avif, DisplayName = "AVIF", ContainerFormat = Container(ImageFormat.Avif),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.AnimationBuffered, DecodePixels = Color16, EncodePixels = Color16,
            SupportsAnimation = true, SupportsMultiframe = true, SupportsLossless = true,
            Patterns = CreateBrandPatterns("avif", "avis", "mif1", "msf1"),
            EncoderFactory = EncoderFactories.Avif,
        },
        new()
        {
            Key = "JpegXl", Format = ImageFormat.JpegXl, DisplayName = "JPEG XL", ContainerFormat = WicGuids.ContainerFormatJpegXL,
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.AnimationStreamed,
            DecodePixels = Color16 | Float, EncodePixels = Color16,
            SupportsAnimation = true, SupportsMultiframe = true, SupportsLossless = true,
            SupportsScaledDecode = true, ScalesOnlyWhenLoaded = true,
            Patterns =
            [
                SignaturePattern.Bytes(0, 0xFF, 0x0A),
                SignaturePattern.Bytes(0, 0x00, 0x00, 0x00, 0x0C, 0x4A, 0x58, 0x4C, 0x20, 0x0D, 0x0A, 0x87, 0x0A),
            ],
            EncoderFactory = EncoderFactories.JpegXl,
        },
#if !NO_HEIC_SUPPORT
        new()
        {
            Key = "Heic", Format = ImageFormat.Heic, DisplayName = "HEIC", ContainerFormat = WicGuids.ContainerFormatHeif,
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.AnimationBuffered, DecodePixels = Color16, EncodePixels = Color16,
            SupportsAnimation = true, SupportsMultiframe = true, SupportsLossless = true,
            Patterns = CreateBrandPatterns("heic", "heix", "heim", "heis", "hevc", "hevx", "hevm", "hevs", "mif1", "msf1"),
            EncoderFactory = EncoderFactories.Heic,
        },
#endif
        new()
        {
            Key = "Jpeg2000", Format = ImageFormat.Jpeg2000, DisplayName = "JPEG 2000", ContainerFormat = Container(ImageFormat.Jpeg2000),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single, DecodePixels = Color16, EncodePixels = Color16,
            SupportsLossless = true, SupportsScaledDecode = true,
            Patterns =
            [
                SignaturePattern.Bytes(0, 0x00, 0x00, 0x00, 0x0C, 0x6A, 0x50, 0x20, 0x20, 0x0D, 0x0A, 0x87, 0x0A),
                SignaturePattern.Bytes(0, 0xFF, 0x4F, 0xFF, 0x51),
            ],
            EncoderFactory = EncoderFactories.Jpeg2000,
        },
        new()
        {
            Key = "OpenExr", Format = ImageFormat.OpenExr, DisplayName = "OpenEXR", ContainerFormat = Container(ImageFormat.OpenExr),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single, DecodePixels = Float | Gray | Alpha, EncodePixels = Float | Gray | Alpha,
            SupportsLossless = true,
            Patterns = [SignaturePattern.Bytes(0, 0x76, 0x2F, 0x31, 0x01)],
            EncoderFactory = EncoderFactories.OpenExr,
        },
        new()
        {
            Key = "Radiance", Format = ImageFormat.Radiance, DisplayName = "Radiance HDR", ContainerFormat = Container(ImageFormat.Radiance),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single, DecodePixels = Float, EncodePixels = Float,
            Patterns = [SignaturePattern.Ascii(0, "#?RADIANCE"), SignaturePattern.Ascii(0, "#?RGBE")],
            EncoderFactory = EncoderFactories.Radiance,
        },
        new()
        {
            Key = "Psd", Format = ImageFormat.Psd, DisplayName = "PSD", ContainerFormat = Container(ImageFormat.Psd),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single,
            DecodePixels = Color16 | Float | PixelCapabilities.Cmyk, EncodePixels = Color16 | Float | PixelCapabilities.Cmyk,
            SupportsLossless = true,
            Patterns = [SignaturePattern.Bytes(0, (byte)'8', (byte)'B', (byte)'P', (byte)'S', 0x00, 0x01), SignaturePattern.Bytes(0, (byte)'8', (byte)'B', (byte)'P', (byte)'S', 0x00, 0x02)],
            EncoderFactory = EncoderFactories.Psd,
        },
        new()
        {
            Key = "Dng", Format = ImageFormat.Dng, DisplayName = "DNG", ContainerFormat = WicGuids.ContainerFormatAdng,
            DecodeModel = DecodeModel.Whole, EncodeModel = EncodeModel.Single,
            DecodePixels = Color16 | Float, EncodePixels = Depth8 | Depth16 | Float | Gray,
            SupportsLossless = true,
            Patterns = CreateTiffPatterns(),
            EncoderFactory = EncoderFactories.Dng,
        },
        new()
        {
            Key = "Dds", Format = ImageFormat.Dds, DisplayName = "DDS", ContainerFormat = WicGuids.ContainerFormatDds, InboxOverlap = true,
            DecodeModel = DecodeModel.Collection, CollectionKind = ImageCollectionKind.TextureSurfaces, EncodeModel = EncodeModel.Collection,
            DecodePixels = Color16 | Float, EncodePixels = Color16 | Float,
            SupportsMultiframe = true, SupportsLossless = true, StoresPixelsUncompressed = true,
            Patterns = [SignaturePattern.Ascii(0, "DDS ")],
            EncoderFactory = EncoderFactories.Dds,
        },
        new()
        {
            Key = "Dpx", Format = ImageFormat.Dpx, DisplayName = "DPX", ContainerFormat = Container(ImageFormat.Dpx),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single,
            DecodePixels = Color16 | Float, EncodePixels = Color16 | Float,
            SupportsLossless = true,
            Patterns = [SignaturePattern.Ascii(0, "SDPX"), SignaturePattern.Ascii(0, "XPDS")],
            EncoderFactory = EncoderFactories.Dpx,
        },
        new()
        {
            Key = "Cineon", Format = ImageFormat.Cineon, DisplayName = "Cineon", ContainerFormat = Container(ImageFormat.Cineon),
            DecodeModel = DecodeModel.Sequential, EncodeModel = EncodeModel.Single,
            DecodePixels = Depth8 | Depth16 | Gray, EncodePixels = Depth8 | Depth16 | Gray,
            SupportsLossless = true,
            Patterns = [SignaturePattern.Bytes(0, 0x80, 0x2A, 0x5F, 0xD7), SignaturePattern.Bytes(0, 0xD7, 0x5F, 0x2A, 0x80)],
            EncoderFactory = EncoderFactories.Cineon,
        },
        new()
        {
            Key = "Ktx2", Format = ImageFormat.Ktx2, DisplayName = "KTX 2.0", ContainerFormat = Container(ImageFormat.Ktx2),
            DecodeModel = DecodeModel.Collection, CollectionKind = ImageCollectionKind.TextureSurfaces, EncodeModel = EncodeModel.Collection,
            DecodePixels = Color16 | Float, EncodePixels = Color16 | Float,
            SupportsMultiframe = true, SupportsLossless = true, StoresPixelsUncompressed = true,
            Patterns = [SignaturePattern.Bytes(0, 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x32, 0x30, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A)],
            EncoderFactory = EncoderFactories.Ktx2,
        },
    ];

    // TIFF and BigTIFF, both byte orders. DNG files are TIFF files: the TIFF and DNG decoders both match, and each one
    // only claims the files the library identifies as its own format.
    private static SignaturePattern[] CreateTiffPatterns() =>
    [
        SignaturePattern.Bytes(0, (byte)'I', (byte)'I', 0x2A, 0x00),
        SignaturePattern.Bytes(0, (byte)'M', (byte)'M', 0x00, 0x2A),
        SignaturePattern.Bytes(0, (byte)'I', (byte)'I', 0x2B, 0x00, 0x08, 0x00, 0x00, 0x00),
        SignaturePattern.Bytes(0, (byte)'M', (byte)'M', 0x00, 0x2B, 0x00, 0x08, 0x00, 0x00),
    ];

    // The "ftyp" box of an ISO base media file with one of the major brands. AVIF and HEIC share the generic brands
    // mif1 and msf1: both decoders match them, and each one only claims the files the library identifies as its own.
    private static SignaturePattern[] CreateBrandPatterns(params ReadOnlySpan<string> brands)
    {
        var patterns = new SignaturePattern[brands.Length];
        for (var i = 0; i < brands.Length; i++)
        {
            patterns[i] = SignaturePattern.Ascii(4, "ftyp" + brands[i]);
        }

        return patterns;
    }

    // "P1" to "P7" followed by white space
    private static SignaturePattern[] CreatePnmPatterns()
    {
        ReadOnlySpan<byte> whiteSpace = [0x0A, 0x0D, 0x20, 0x09];
        var patterns = new List<SignaturePattern>(28);
        for (var digit = (byte)'1'; digit <= (byte)'7'; digit++)
        {
            foreach (var space in whiteSpace)
            {
                patterns.Add(SignaturePattern.Bytes(0, (byte)'P', digit, space));
            }
        }

        return [.. patterns];
    }

    // A cursor file starts with (0, 0, 2, 0), and so does an uncompressed true-color TGA file. The next two bytes are the
    // number of images, which is never zero, where the TGA file has zeros: one pattern per bit of the low byte of the
    // count tells the two apart.
    private static SignaturePattern[] CreateCursorPatterns()
    {
        var patterns = new SignaturePattern[8];
        for (var bit = 0; bit < patterns.Length; bit++)
        {
            var flag = (byte)(1 << bit);
            patterns[bit] = new SignaturePattern(0, [0x00, 0x00, 0x02, 0x00, flag, 0x00], [0xFF, 0xFF, 0xFF, 0xFF, flag, 0xFF]);
        }

        return patterns;
    }

    // TGA has no signature. Version 2 files end with a footer; version 1 files are matched by the plausible combinations
    // of their header: color map type, image type, the color map specification and the pixel depth.
    private static SignaturePattern[] CreateTgaPatterns()
    {
        var patterns = new List<SignaturePattern>
        {
            new(18, [.. "TRUEVISION-XFILE."u8, 0], [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF], EndOfStream: true),
        };

        // No color map: bytes 1 to 7 are (0, type, 0, 0, 0, 0, 0), byte 16 is the pixel depth
        void AddTrueColor(byte imageType, byte depth) =>
            patterns.Add(SignaturePattern.Masked(1, 0, imageType, 0, 0, 0, 0, 0, null, null, null, null, null, null, null, null, depth));

        foreach (var depth in (ReadOnlySpan<byte>)[15, 16, 24, 32])
        {
            AddTrueColor(2, depth);
            AddTrueColor(10, depth);
        }

        foreach (var depth in (ReadOnlySpan<byte>)[8, 16])
        {
            AddTrueColor(3, depth);
            AddTrueColor(11, depth);
        }

        // Color map: bytes 1 and 2 are (1, type), byte 7 is the size of a color map entry, byte 16 the pixel depth
        foreach (var entrySize in (ReadOnlySpan<byte>)[15, 16, 24, 32])
        {
            patterns.Add(SignaturePattern.Masked(1, 1, 1, null, null, null, null, entrySize, null, null, null, null, null, null, null, null, 8));
            patterns.Add(SignaturePattern.Masked(1, 1, 9, null, null, null, null, entrySize, null, null, null, null, null, null, null, null, 8));
        }

        return [.. patterns];
    }
}
