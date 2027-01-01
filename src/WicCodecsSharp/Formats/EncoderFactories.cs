using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Formats;

/// <summary>
/// Builds the encoders of the imaging library from WIC encoder options. Every setting of an encoder is an option of
/// the property bag: under the name the Windows codecs use when they have the same option (<c>ImageQuality</c>,
/// <c>Lossless</c>, <c>InterlaceOption</c>, <c>FilterOption</c>, <c>TiffCompressionMethod</c>,
/// <c>JpegYCrCbSubsampling</c>), otherwise under the name of the property of the encoder. The defaults are the ones of
/// the library, except where noted.
/// </summary>
internal static class EncoderFactories
{
    private const string LosslessDescription = "Lossless compression.";
    private const string QualityDescription = "Quality of lossy compression.";
    private const string EffortDescription = "Compression effort: higher is slower and smaller.";
    private const string BitDepthReductionDescription = "Allows samples to be reduced to the bit depth the format stores.";
    private const string DurationRoundingDescription = "What happens to a frame duration the format cannot store.";

    // The effort of an encoder whose default depends on its other options
    private const int AutomaticEffort = -1;

#if !NO_HEIC_SUPPORT
    // The tiles of the photos of cameras
    private static readonly Size HeicGridTile = new(512, 512);
#endif

    /// <summary>PNG and APNG.</summary>
    public static ImageEncoder Png(OptionSource o)
    {
        var d = new PngEncoder();
        var interlaced = o.Boolean("InterlaceOption", d.Interlaced, "Adam7 interlacing.");
        var filter = o.Byte("FilterOption", 0, "Row filter (0 = chosen by the encoder, 1 = None, 2 = Sub, 3 = Up, 4 = Average, 5 = Paeth, 6 = Adaptive).");
        return new PngEncoder
        {
            Interlaced = interlaced,
            Filter = filter switch
            {
                0 => d.Filter,
                1 => PngFilter.None,
                2 => PngFilter.Sub,
                3 => PngFilter.Up,
                4 => PngFilter.Average,
                5 => PngFilter.Paeth,
                6 => PngFilter.Adaptive,
                _ => throw InvalidOption("FilterOption"),
            },
            AnimationMode = o.Enum("AnimationMode", d.AnimationMode, "Static PNG or animated PNG."),
            PixelLayout = o.Enum("PixelLayout", d.PixelLayout, "Layout of the stored pixels."),
            AllowColorReduction = o.Boolean("AllowColorReduction", d.AllowColorReduction, "Allows colors to be reduced to a palette."),
            Quantization = Quantization(o, d.Quantization),
            Effort = o.Int32("Effort", d.Effort, EffortDescription),
            WriteUnsafeToCopyChunks = o.Boolean("WriteUnsafeToCopyChunks", d.WriteUnsafeToCopyChunks, "Writes the unknown chunks that are unsafe to copy."),
            OptimizeFrames = o.Boolean("OptimizeFrames", d.OptimizeFrames, "Stores the regions of an animation that change."),
            DurationRounding = o.Enum("DurationRounding", d.DurationRounding, DurationRoundingDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>GIF.</summary>
    public static ImageEncoder Gif(OptionSource o)
    {
        var d = new GifEncoder();
        return new GifEncoder
        {
            Interlaced = o.Boolean("InterlaceOption", d.Interlaced, "Interlaced rows."),
            AlphaMode = o.Enum("AlphaMode", d.AlphaMode, "How partial transparency is stored."),
            AlphaThreshold = o.Byte("AlphaThreshold", d.AlphaThreshold, "Alpha below which a pixel is transparent."),
            BackgroundColor = o.Color("BackgroundColor", d.BackgroundColor, "Color behind flattened transparency."),
            Quantization = Quantization(o, d.Quantization),
            LossyTolerance = o.Int32("LossyTolerance", d.LossyTolerance, "Color error accepted for a smaller file; 0 = lossless."),
            OptimizeFrames = o.Boolean("OptimizeFrames", d.OptimizeFrames, "Stores the regions of an animation that change."),
            DurationRounding = o.Enum("DurationRounding", d.DurationRounding, DurationRoundingDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>JPEG.</summary>
    public static ImageEncoder Jpeg(OptionSource o)
    {
        var d = new JpegEncoder();
        return new JpegEncoder
        {
            Quality = o.Quality("ImageQuality", d.Quality, QualityDescription),
            ChromaSubsampling = JpegSubsampling(o, d.ChromaSubsampling),
            Process = o.Enum("Process", d.Process, "Coding process."),
            OptimizeHuffmanTables = o.Boolean("OptimizeHuffmanTables", d.OptimizeHuffmanTables, "Computes Huffman tables for the image."),
            RestartInterval = o.Int32("RestartInterval", d.RestartInterval, "MCUs between restart markers; 0 = none."),
            BackgroundColor = o.Color("BackgroundColor", d.BackgroundColor, "Color behind flattened transparency."),
            EntropyCoding = o.Enum("EntropyCoding", d.EntropyCoding, "Entropy coder."),
            BitDepth = o.Optional("BitDepth", d.BitDepth, "Sample precision."),
            LosslessPredictor = o.Int32("LosslessPredictor", d.LosslessPredictor, "Predictor of the lossless process."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>WebP.</summary>
    public static ImageEncoder WebP(OptionSource o)
    {
        var d = new WebPEncoder();
        return new WebPEncoder
        {
            Compression = o.Boolean("Lossless", d.Compression == WebPCompression.Lossless, LosslessDescription) ? WebPCompression.Lossless : WebPCompression.Lossy,
            Quality = o.Quality("ImageQuality", d.Quality, QualityDescription),
            AlphaQuality = o.Int32("AlphaQuality", d.AlphaQuality, "Quality of the alpha plane of a lossy image, 0 to 100."),
            NearLossless = o.Int32("NearLossless", d.NearLossless, "Near-lossless preprocessing, 0 to 100; 100 = off."),
            Effort = o.Int32("Effort", d.Effort, EffortDescription),
            ClearTransparentColors = o.Boolean("ClearTransparentColors", d.ClearTransparentColors, "Clears the color of fully transparent pixels."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            DitherBitDepthReduction = o.Boolean("DitherBitDepthReduction", d.DitherBitDepthReduction, "Dithers a bit depth reduction."),
            SharpYuv = o.Boolean("SharpYuv", d.SharpYuv, "Sharp Y'CbCr conversion."),
            OptimizeFrames = o.Boolean("OptimizeFrames", d.OptimizeFrames, "Stores the regions of an animation that change."),
            DurationRounding = o.Enum("DurationRounding", d.DurationRounding, DurationRoundingDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>QOI.</summary>
    public static ImageEncoder Qoi(OptionSource o)
    {
        var d = new QoiEncoder();
        return new QoiEncoder
        {
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>BMP.</summary>
    public static ImageEncoder Bmp(OptionSource o)
    {
        var d = new BmpEncoder();
        return new BmpEncoder
        {
            PixelLayout = o.Enum("PixelLayout", d.PixelLayout, "Layout of the stored pixels."),
            Compression = o.Enum("Compression", d.Compression, "Compression of indexed pixels."),
            RowOrder = o.Enum("RowOrder", d.RowOrder, "Order of the rows."),
            BackgroundColor = o.Color("BackgroundColor", d.BackgroundColor, "Color behind flattened transparency."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            AllowColorReduction = o.Boolean("AllowColorReduction", d.AllowColorReduction, "Allows colors to be reduced to a palette."),
            Quantization = Quantization(o, d.Quantization),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>TGA.</summary>
    public static ImageEncoder Tga(OptionSource o)
    {
        var d = new TgaEncoder();
        return new TgaEncoder
        {
            Compression = o.Enum("Compression", d.Compression, "Compression."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>Netpbm (PBM, PGM, PPM, PAM).</summary>
    public static ImageEncoder Pnm(OptionSource o)
    {
        var d = new PnmEncoder();
        return new PnmEncoder
        {
            Encoding = o.Enum("Encoding", d.Encoding, "Binary or plain text raster."),
            PixelLayout = o.Enum("PixelLayout", d.PixelLayout, "Layout of the stored pixels."),
            ColorInterpretation = o.Enum("ColorInterpretation", d.ColorInterpretation, "Meaning of the samples."),
            BackgroundColor = o.Color("BackgroundColor", d.BackgroundColor, "Color behind flattened transparency."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>TIFF and BigTIFF.</summary>
    public static ImageEncoder Tiff(OptionSource o)
    {
        var d = new TiffEncoder();
        var method = o.Byte(
            "TiffCompressionMethod",
            0,
            "Compression (0 = chosen by the encoder, 1 = None, 2 = CCITT Group 3, 3 = CCITT Group 4, 4 = LZW, 5 = PackBits, 6 = Deflate, 7 = LZW with horizontal differencing, 8 = CCITT modified Huffman, 9 = JPEG).");
        var predictor = o.Enum("Predictor", d.Predictor, "Predictor of the Deflate and LZW compressions.");
        return new TiffEncoder
        {
            Compression = method switch
            {
                0 => d.Compression,
                1 => TiffCompression.None,
                2 => TiffCompression.CcittGroup3,
                3 => TiffCompression.CcittGroup4,
                4 or 7 => TiffCompression.Lzw,
                5 => TiffCompression.PackBits,
                6 => TiffCompression.Deflate,
                8 => TiffCompression.CcittModifiedHuffman,
                9 => TiffCompression.Jpeg,
                _ => throw InvalidOption("TiffCompressionMethod"),
            },
            Predictor = method == 7 ? TiffPredictor.HorizontalDifferencing : predictor,
            PixelLayout = o.Enum("PixelLayout", d.PixelLayout, "Layout of the stored pixels."),
            JpegQuality = o.Quality("ImageQuality", d.JpegQuality, "Quality of the JPEG compression."),
            JpegChromaSubsampling = JpegSubsampling(o, d.JpegChromaSubsampling),
            BigTiff = o.Boolean("BigTiff", d.BigTiff, "Writes a BigTIFF file (64-bit offsets)."),
            BigEndian = o.Boolean("BigEndian", d.BigEndian, "Writes big-endian values."),
            RowsPerStrip = o.Int32("RowsPerStrip", d.RowsPerStrip, "Rows per strip; 0 = chosen by the encoder."),
            TileWidth = o.Int32("TileWidth", d.TileWidth, "Tile width; 0 = strips."),
            TileHeight = o.Int32("TileHeight", d.TileHeight, "Tile height; 0 = strips."),
            SeparatePlanes = o.Boolean("SeparatePlanes", d.SeparatePlanes, "Stores each sample in its own plane."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>ICO.</summary>
    public static ImageEncoder Ico(OptionSource o) => Icon(o, IconKind.Icon);

    /// <summary>CUR.</summary>
    public static ImageEncoder Cur(OptionSource o) => Icon(o, IconKind.Cursor);

    /// <summary>ANI.</summary>
    public static ImageEncoder Ani(OptionSource o)
    {
        var d = new AniEncoder();
        return new AniEncoder
        {
            PayloadFormat = o.Enum("PayloadFormat", d.PayloadFormat, "Format of the stored frames."),
            DurationRounding = o.Enum("DurationRounding", d.DurationRounding, DurationRoundingDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>AVIF.</summary>
    public static ImageEncoder Avif(OptionSource o)
    {
        var d = new AvifEncoder();
        var compression = o.Boolean("Lossless", d.Compression == AvifCompression.Lossless, LosslessDescription) ? AvifCompression.Lossless : AvifCompression.Lossy;
        var quality = o.Quality("ImageQuality", d.Quality, QualityDescription);

        // Not the default of the library, which is 5 for both ways of writing. Lossy output at 4 takes about half the
        // time, for a file at most 3 percent larger. Lossless output stays at 5: at 4 it takes longer and its files are
        // half as large again.
        var effort = o.Int32("Effort", AutomaticEffort, "Compression effort, 0 to 9: higher is slower and smaller; -1 = 5 for lossless and 4 for lossy output.");
        return new AvifEncoder
        {
            Compression = compression,
            Quality = quality,
            Effort = effort == AutomaticEffort ? (compression == AvifCompression.Lossless ? 5 : 4) : effort,
            ChromaSubsampling = o.Enum("ChromaSubsampling", d.ChromaSubsampling, "Chroma subsampling."),
            BitDepth = o.Optional("BitDepth", d.BitDepth, "Sample precision: 8, 10 or 12."),

            // Not the default of the library: WIC callers hand over 16-bit pixels, which AVIF stores with 12 bits at most
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", true, BitDepthReductionDescription),
            ClearTransparentColors = o.Boolean("ClearTransparentColors", d.ClearTransparentColors, "Clears the color of fully transparent pixels."),
            GridTileSize = OptionalSize(o, "GridTile", d.GridTileSize, "of the tiles of a grid image"),

            // Not the default of the library: the encoder only works on several threads across the tiles of a frame, and
            // without this a frame of up to 4096 pixels of width is one tile. Every AV1 decoder reads tiles.
            AutoTiling = o.Boolean("AutoTiling", true, "Splits large images into AV1 tiles, which are encoded and decoded on several threads."),
            PremultiplyAlpha = o.Boolean("PremultiplyAlpha", d.PremultiplyAlpha, "Stores premultiplied alpha."),
            CleanAperture = OptionalRectangle(o, "CleanAperture", d.CleanAperture),
            KeyFrameInterval = o.Int32("KeyFrameInterval", d.KeyFrameInterval, "Frames between key frames of an image sequence."),
            DurationRounding = o.Enum("DurationRounding", d.DurationRounding, DurationRoundingDescription),
            MetadataHandling = Metadata(o),
        };
    }

#if !NO_HEIC_SUPPORT
    /// <summary>HEIC.</summary>
    public static ImageEncoder Heic(OptionSource o)
    {
        var d = new HeicEncoder();
        var compression = o.Boolean("Lossless", d.Compression == HeicCompression.Lossless, LosslessDescription) ? HeicCompression.Lossless : HeicCompression.Lossy;
        var quality = o.Quality("ImageQuality", d.Quality, QualityDescription);
        var optimizeQuantization = o.Boolean("OptimizeQuantization", d.OptimizeQuantization, "Rate-distortion optimized quantization.");

        // Not the default of the library, which is 5: at 3 the encoder takes less than half the time, its files are
        // within 4 percent, and lossy output is 0.2 to 0.4 dB further from the image.
        var effort = o.Int32("Effort", 3, EffortDescription);
        var chroma = o.Enum("ChromaSubsampling", d.ChromaSubsampling, "Chroma subsampling.");
        var bitDepth = o.Optional("BitDepth", d.BitDepth, "Sample precision: 8, 10 or 12.");
        var allowBitDepthReduction = o.Boolean("AllowBitDepthReduction", true, BitDepthReductionDescription);
        var clearTransparentColors = o.Boolean("ClearTransparentColors", d.ClearTransparentColors, "Clears the color of fully transparent pixels.");

        // Not the default of the library: the encoder works on one thread, except across the tiles of a grid, which is
        // also how cameras store their photos. An image that one tile holds is coded whole.
        var grid = OptionalSize(o, "GridTile", HeicGridTile, "of the tiles of a grid image, which are encoded and decoded on several threads");
        return new HeicEncoder
        {
            Compression = compression,
            Quality = quality,
            OptimizeQuantization = optimizeQuantization,
            Effort = effort,
            ChromaSubsampling = chroma,
            BitDepth = bitDepth,

            // Not the default of the library: see AVIF
            AllowBitDepthReduction = allowBitDepthReduction,
            ClearTransparentColors = clearTransparentColors,
            GridTileSize = grid is not null && CanBeHeicGrid(compression, chroma, o.ImageSize) ? grid : null,
            KeyFrameInterval = o.Int32("KeyFrameInterval", d.KeyFrameInterval, "Frames between key frames of an image sequence."),
            DurationRounding = o.Enum("DurationRounding", d.DurationRounding, DurationRoundingDescription),
            MetadataHandling = Metadata(o),
        };
    }

    // A grid with subsampled chroma needs an image of even width, and of even height too unless the chroma is only
    // halved horizontally: the library refuses any other. Such an image is coded whole, on one thread, rather than not
    // at all. Lossless output has its chroma at the full resolution.
    private static bool CanBeHeicGrid(HeicCompression compression, HeicChromaSubsampling chroma, Size? image)
    {
        if (image is not { } size || compression == HeicCompression.Lossless || chroma == HeicChromaSubsampling.Ratio444)
        {
            return true;
        }

        return (size.Width & 1) == 0 && ((size.Height & 1) == 0 || chroma == HeicChromaSubsampling.Ratio422);
    }
#endif

    /// <summary>JPEG XL.</summary>
    public static ImageEncoder JpegXl(OptionSource o)
    {
        var d = new JpegXlEncoder();
        return new JpegXlEncoder
        {
            Compression = o.Boolean("Lossless", d.Compression == JpegXlCompression.Lossless, LosslessDescription) ? JpegXlCompression.Lossless : JpegXlCompression.Lossy,
            Quality = o.Quality("ImageQuality", d.Quality, QualityDescription),
            Progressive = o.Boolean("Progressive", d.Progressive, "Progressive output."),
            Effort = o.Int32("Effort", d.Effort, EffortDescription),
            OptimizeFrames = o.Boolean("OptimizeFrames", d.OptimizeFrames, "Stores the regions of an animation that change."),
            DurationRounding = o.Enum("DurationRounding", d.DurationRounding, DurationRoundingDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>JPEG 2000.</summary>
    public static ImageEncoder Jpeg2000(OptionSource o)
    {
        var d = new Jpeg2000Encoder();
        var layers = o.String("QualityLayers", null, "Quality layers as bits per pixel, separated by commas (for example \"0.25,0.5,1\"); empty = one layer.");
        var precincts = o.String("PrecinctSizes", null, "Precinct sizes from the highest resolution, as WxH separated by commas (for example \"256x256,128x128\"); empty = the default of the encoder.");
        return new Jpeg2000Encoder
        {
            Compression = o.Boolean("Lossless", d.Compression == Jpeg2000Compression.Lossless, LosslessDescription) ? Jpeg2000Compression.Lossless : Jpeg2000Compression.Lossy,
            Quality = o.Quality("ImageQuality", d.Quality, QualityDescription),
            QualityLayers = string.IsNullOrWhiteSpace(layers) ? d.QualityLayers : ParseQualityLayers(layers),
            ProgressionOrder = o.Enum("ProgressionOrder", d.ProgressionOrder, "Progression order."),
            TileWidth = o.Int32("TileWidth", d.TileWidth, "Tile width; 0 = one tile."),
            TileHeight = o.Int32("TileHeight", d.TileHeight, "Tile height; 0 = one tile."),
            DecompositionLevels = o.Int32("DecompositionLevels", d.DecompositionLevels, "Wavelet decomposition levels."),
            PrecinctSizes = string.IsNullOrWhiteSpace(precincts) ? d.PrecinctSizes : ParseSizes(precincts),
            TilePartDivision = o.Enum("TilePartDivision", d.TilePartDivision, "How tiles are divided into tile-parts."),
            WriteTilePartLengths = o.Boolean("WriteTilePartLengths", d.WriteTilePartLengths, "Writes TLM markers."),
            WritePacketLengths = o.Boolean("WritePacketLengths", d.WritePacketLengths, "Writes PLT markers."),
            BlockCoder = o.Enum("BlockCoder", d.BlockCoder, "Block coder."),
            Container = o.Enum("Container", d.Container, "JP2 file or bare codestream."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>OpenEXR.</summary>
    public static ImageEncoder OpenExr(OptionSource o)
    {
        var d = new OpenExrEncoder();
        var pixelType = o.Byte("PixelType", (byte)(d.PixelType is { } t ? (int)t + 1 : 0), "Sample type (0 = the one of the pixels, 1 = Half, 2 = Float).");
        var tiling = d.Tiling ?? new OpenExrTiling();
        var tileWidth = o.Int32("TileWidth", d.Tiling is null ? 0 : tiling.TileWidth, "Tile width; 0 = scan lines.");
        var tileHeight = o.Int32("TileHeight", d.Tiling is null ? 0 : tiling.TileHeight, "Tile height; 0 = scan lines.");
        var levelMode = o.Enum("LevelMode", tiling.LevelMode, "Levels of a tiled file.");
        var levelRounding = o.Enum("LevelRounding", tiling.LevelRounding, "Rounding of the level sizes.");
        return new OpenExrEncoder
        {
            Compression = o.Enum("Compression", d.Compression, "Compression."),
            PixelType = pixelType switch
            {
                0 => null,
                1 => OpenExrPixelType.Half,
                2 => OpenExrPixelType.Float,
                _ => throw InvalidOption("PixelType"),
            },
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            Tiling = tileWidth > 0 && tileHeight > 0
                ? new OpenExrTiling { TileWidth = tileWidth, TileHeight = tileHeight, LevelMode = levelMode, LevelRounding = levelRounding }
                : null,
            LineOrder = o.Enum("LineOrder", d.LineOrder, "Order of the scan lines."),
            DwaCompressionLevel = o.Single("DwaCompressionLevel", d.DwaCompressionLevel, "Level of the DWAA and DWAB compressions."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>Radiance HDR.</summary>
    public static ImageEncoder Radiance(OptionSource o)
    {
        var d = new RadianceEncoder();
        return new RadianceEncoder
        {
            Compression = o.Enum("Compression", d.Compression, "Compression."),
            BackgroundColor = o.Color("BackgroundColor", d.BackgroundColor, "Color behind flattened transparency."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>PSD and PSB.</summary>
    public static ImageEncoder Psd(OptionSource o)
    {
        var d = new PsdEncoder();
        return new PsdEncoder
        {
            Compression = o.Enum("Compression", d.Compression, "Compression."),
            LargeDocument = o.Boolean("LargeDocument", d.LargeDocument, "Writes a PSB file."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>DNG.</summary>
    public static ImageEncoder Dng(OptionSource o)
    {
        var d = new DngEncoder();
        var compression = o.Byte("Compression", (byte)(d.Compression is { } c ? (int)c + 1 : 0), "Compression (0 = chosen by the encoder, 1 = None, 2 = LosslessJpeg, 3 = Deflate).");
        return new DngEncoder
        {
            Compression = compression switch
            {
                0 => null,
                1 => DngCompression.None,
                2 => DngCompression.LosslessJpeg,
                3 => DngCompression.Deflate,
                _ => throw InvalidOption("Compression"),
            },
            TileSize = o.Optional("TileSize", d.TileSize, "Tile size; strips when not set."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>DDS.</summary>
    public static ImageEncoder Dds(OptionSource o)
    {
        var d = new DdsEncoder();
        var format = o.Int32("TextureFormat", d.TextureFormat is { } f ? (int)f : -1, "DdsTextureFormat value; -1 = the format that keeps the pixels.");
        return new DdsEncoder
        {
            TextureFormat = format < 0 ? null : Enum.IsDefined((DdsTextureFormat)format) ? (DdsTextureFormat)format : throw InvalidOption("TextureFormat"),
            Quality = o.Enum("TextureQuality", d.Quality, "Effort of the block compressors."),
            HeaderVersion = o.Enum("HeaderVersion", d.HeaderVersion, "Header version."),
            GenerateMipmaps = o.Boolean("GenerateMipmaps", d.GenerateMipmaps, "Generates the mipmap chain."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            AllowChannelReduction = o.Boolean("AllowChannelReduction", d.AllowChannelReduction, "Allows channels to be dropped."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>DPX.</summary>
    public static ImageEncoder Dpx(OptionSource o)
    {
        var d = new DpxEncoder();
        return new DpxEncoder
        {
            BitDepth = o.Optional("BitDepth", d.BitDepth, "Component size: 8, 10, 12, 16 or 32."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            ByteOrder = o.Enum("ByteOrder", d.ByteOrder, "Byte order."),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>Kodak Cineon.</summary>
    public static ImageEncoder Cineon(OptionSource o)
    {
        var d = new CineonEncoder();
        return new CineonEncoder
        {
            BitDepth = o.Optional("BitDepth", d.BitDepth, "Sample size: 8, 10 or 16."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            MetadataHandling = Metadata(o),
        };
    }

    /// <summary>KTX 2.0.</summary>
    public static ImageEncoder Ktx2(OptionSource o)
    {
        var d = new Ktx2Encoder();
        var format = o.Int32("TextureFormat", d.TextureFormat is { } f ? (int)f : -1, "Ktx2TextureFormat value; -1 = the format that keeps the pixels.");
        return new Ktx2Encoder
        {
            TextureFormat = format < 0 ? null : Enum.IsDefined((Ktx2TextureFormat)format) ? (Ktx2TextureFormat)format : throw InvalidOption("TextureFormat"),
            Quality = o.Enum("TextureQuality", d.Quality, "Effort of the block compressors."),
            Supercompression = o.Enum("Supercompression", d.Supercompression, "Supercompression."),
            GenerateMipmaps = o.Boolean("GenerateMipmaps", d.GenerateMipmaps, "Generates the mip levels."),
            AllowBitDepthReduction = o.Boolean("AllowBitDepthReduction", d.AllowBitDepthReduction, BitDepthReductionDescription),
            AllowChannelReduction = o.Boolean("AllowChannelReduction", d.AllowChannelReduction, "Allows channels to be dropped."),
            MetadataHandling = Metadata(o),
        };
    }

    private static ImageEncoder Icon(OptionSource o, IconKind kind)
    {
        var d = new IcoEncoder();
        return new IcoEncoder
        {
            Kind = kind,
            PayloadFormat = o.Enum("PayloadFormat", d.PayloadFormat, "Format of the stored images."),
            MetadataHandling = Metadata(o),
        };
    }

    // Not the default of the library (Strict): a WIC caller cannot know which metadata a format stores, so metadata the
    // format has no place for is dropped instead of failing the save.
    private static MetadataHandling Metadata(OptionSource o) =>
        o.Enum("MetadataHandling", MetadataHandling.DiscardUnsupported, "What happens to metadata the format cannot store.");

    private static JpegChromaSubsampling JpegSubsampling(OptionSource o, JpegChromaSubsampling defaultValue)
    {
        var standard = defaultValue switch
        {
            JpegChromaSubsampling.Ratio420 => 1,
            JpegChromaSubsampling.Ratio422 => 2,
            JpegChromaSubsampling.Ratio444 => 3,
            _ => 0,
        };
        return o.Byte("JpegYCrCbSubsampling", (byte)standard, "Chroma subsampling (0 = chosen by the encoder, 1 = 4:2:0, 2 = 4:2:2, 3 = 4:4:4).") switch
        {
            0 => JpegChromaSubsampling.Auto,
            1 => JpegChromaSubsampling.Ratio420,
            2 => JpegChromaSubsampling.Ratio422,
            3 => JpegChromaSubsampling.Ratio444,
            _ => throw InvalidOption("JpegYCrCbSubsampling"),
        };
    }

    private static QuantizeOptions Quantization(OptionSource o, QuantizeOptions? defaultValue)
    {
        var d = defaultValue ?? QuantizeOptions.Default;
        var maxColors = o.Int32("QuantizationMaxColors", d.MaxColors, "Largest palette of a color reduction.");
        var dithering = o.Enum("QuantizationDithering", d.Dithering, "Dithering of a color reduction.");
        var strength = o.Single("QuantizationDitherStrength", (float)d.DitherStrength, "Strength of the dithering, 0 to 1.");
        if (maxColors == d.MaxColors && dithering == d.Dithering && strength == (float)d.DitherStrength)
        {
            return d;
        }

        return new QuantizeOptions { MaxColors = maxColors, Dithering = dithering, DitherStrength = strength, Palette = d.Palette };
    }

    private static Size? OptionalSize(OptionSource o, string prefix, Size? defaultValue, string what)
    {
        var width = o.Int32(prefix + "Width", defaultValue?.Width ?? 0, $"Width {what}; 0 = none.");
        var height = o.Int32(prefix + "Height", defaultValue?.Height ?? 0, $"Height {what}; 0 = none.");
        return width > 0 && height > 0 ? new Size(width, height) : null;
    }

    private static Rectangle? OptionalRectangle(OptionSource o, string prefix, Rectangle? defaultValue)
    {
        var x = o.Int32(prefix + "X", defaultValue?.X ?? 0, "Left of the displayed area.");
        var y = o.Int32(prefix + "Y", defaultValue?.Y ?? 0, "Top of the displayed area.");
        var width = o.Int32(prefix + "Width", defaultValue?.Width ?? 0, "Width of the displayed area; 0 = the whole image.");
        var height = o.Int32(prefix + "Height", defaultValue?.Height ?? 0, "Height of the displayed area; 0 = the whole image.");
        return width > 0 && height > 0 ? new Rectangle(x, y, width, height) : null;
    }

    private static Jpeg2000QualityLayer[] ParseQualityLayers(string text)
    {
        var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var layers = new Jpeg2000QualityLayer[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            layers[i] = double.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var bitsPerPixel)
                ? Jpeg2000QualityLayer.FromBitsPerPixel(bitsPerPixel)
                : throw InvalidOption("QualityLayers");
        }

        return layers;
    }

    private static Size[] ParseSizes(string text)
    {
        var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var sizes = new Size[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var separator = parts[i].IndexOf('x', StringComparison.OrdinalIgnoreCase);
            if (separator <= 0
                || !int.TryParse(parts[i].AsSpan(0, separator), out var width)
                || !int.TryParse(parts[i].AsSpan(separator + 1), out var height))
            {
                throw InvalidOption("PrecinctSizes");
            }

            sizes[i] = new Size(width, height);
        }

        return sizes;
    }

    private static WicException InvalidOption(string name) => new(HResults.WINCODEC_ERR_INVALIDPARAMETER, $"Invalid value of the option {name}.");
}
