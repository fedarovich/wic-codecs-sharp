using Meziantou.Framework.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Formats;

/// <summary>The kinds of pixels a format stores, used to derive the WIC pixel formats of its codecs.</summary>
[Flags]
internal enum PixelCapabilities
{
    /// <summary>No pixel format.</summary>
    None = 0,

    /// <summary>8-bit integer samples.</summary>
    Depth8 = 1,

    /// <summary>16-bit integer samples.</summary>
    Depth16 = 2,

    /// <summary>Floating-point samples.</summary>
    Float = 4,

    /// <summary>CMYK pixels.</summary>
    Cmyk = 8,

    /// <summary>An alpha channel.</summary>
    Alpha = 16,

    /// <summary>Grayscale pixels.</summary>
    Gray = 32,
}

/// <summary>
/// Maps the pixel formats of the imaging library to WIC pixel format GUIDs. The codecs exchange pixels with WIC in the
/// memory layout of the library, so no conversion pass is needed on either side.
/// </summary>
internal static class PixelFormatMap
{
    private const int DepthClass8 = 0;
    private const int DepthClass16 = 1;
    private const int DepthClassFloat = 2;

    private static readonly (PixelFormat Format, Guid Wic)[] s_formats =
    [
        (PixelFormat.Bgra32, WicGuids.PixelFormat32bppBGRA),
        (PixelFormat.Rgba32, WicGuids.PixelFormat32bppRGBA),
        (PixelFormat.Rgb24, WicGuids.PixelFormat24bppRGB),
        (PixelFormat.Gray8, WicGuids.PixelFormat8bppGray),
        (PixelFormat.Rgba64, WicGuids.PixelFormat64bppRGBA),
        (PixelFormat.Rgb48, WicGuids.PixelFormat48bppRGB),
        (PixelFormat.Gray16, WicGuids.PixelFormat16bppGray),
        (PixelFormat.RgbaFloat, WicGuids.PixelFormat128bppRGBAFloat),
        (PixelFormat.RgbaHalf, WicGuids.PixelFormat64bppRGBAHalf),
        (PixelFormat.GrayFloat, WicGuids.PixelFormat32bppGrayFloat),
        (PixelFormat.Cmyk32, WicGuids.PixelFormat32bppCMYK),
        (PixelFormat.Cmyk64, WicGuids.PixelFormat64bppCMYK),
    ];

    // WIC formats the codecs do not store, described so that an encoder can answer with its closest format
    private static readonly (Guid Wic, int Depth, bool Alpha, bool Gray, bool Cmyk)[] s_foreign =
    [
        (WicGuids.PixelFormat1bppIndexed, DepthClass8, true, false, false),
        (WicGuids.PixelFormat2bppIndexed, DepthClass8, true, false, false),
        (WicGuids.PixelFormat4bppIndexed, DepthClass8, true, false, false),
        (WicGuids.PixelFormat8bppIndexed, DepthClass8, true, false, false),
        (WicGuids.PixelFormatBlackWhite, DepthClass8, false, true, false),
        (WicGuids.PixelFormat24bppBGR, DepthClass8, false, false, false),
        (WicGuids.PixelFormat32bppBGR, DepthClass8, false, false, false),
        (WicGuids.PixelFormat32bppPBGRA, DepthClass8, true, false, false),
        (WicGuids.PixelFormat32bppPRGBA, DepthClass8, true, false, false),
        (WicGuids.PixelFormat48bppBGR, DepthClass16, false, false, false),
        (WicGuids.PixelFormat64bppBGRA, DepthClass16, true, false, false),
        (WicGuids.PixelFormat64bppPRGBA, DepthClass16, true, false, false),
        (WicGuids.PixelFormat128bppPRGBAFloat, DepthClassFloat, true, false, false),
        (WicGuids.PixelFormat128bppRGBFloat, DepthClassFloat, false, false, false),
        (WicGuids.PixelFormat48bppRGBHalf, DepthClassFloat, false, false, false),
    ];

    /// <summary>Returns the WIC pixel format of a pixel format the codecs exchange.</summary>
    /// <param name="format">A pixel format returned by <see cref="GetDecodeTarget"/> or <see cref="Enumerate"/>.</param>
    /// <returns>The WIC pixel format GUID.</returns>
    public static Guid ToWic(PixelFormat format)
    {
        foreach (var (candidate, wic) in s_formats)
        {
            if (candidate == format)
            {
                return wic;
            }
        }

        throw new WicException(HResults.WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT, $"No WIC pixel format for {format}.");
    }

    /// <summary>Finds the pixel format of a WIC pixel format GUID.</summary>
    /// <param name="wic">The WIC pixel format GUID.</param>
    /// <param name="format">The pixel format of the library.</param>
    /// <returns><see langword="true"/> when the codecs exchange this format.</returns>
    public static bool TryFromWic(in Guid wic, out PixelFormat format)
    {
        foreach (var (candidate, guid) in s_formats)
        {
            if (guid == wic)
            {
                format = candidate;
                return true;
            }
        }

        format = PixelFormat.Unknown;
        return false;
    }

    /// <summary>
    /// Returns the pixel format a decoder produces for an image stored in <paramref name="source"/>: the same samples
    /// when WIC has the layout, otherwise the smallest format that keeps them (gray with alpha widens to color with
    /// alpha, packed formats to their working format).
    /// </summary>
    /// <param name="source">The pixel format reported by the library for the file.</param>
    /// <returns>The pixel format of the decoded frames.</returns>
    public static PixelFormat GetDecodeTarget(PixelFormat source) => source switch
    {
        PixelFormat.Rgb24 or PixelFormat.Bgr565 => PixelFormat.Rgb24,
        PixelFormat.Gray8 => PixelFormat.Gray8,
        PixelFormat.Gray16 => PixelFormat.Gray16,
        PixelFormat.Rgb48 => PixelFormat.Rgb48,
        PixelFormat.Rgba64 or PixelFormat.La32 or PixelFormat.Rgba1010102 => PixelFormat.Rgba64,
        PixelFormat.RgbaFloat or PixelFormat.LaFloat => PixelFormat.RgbaFloat,
        PixelFormat.RgbaHalf or PixelFormat.LaHalf => PixelFormat.RgbaHalf,
        PixelFormat.GrayFloat or PixelFormat.GrayHalf => PixelFormat.GrayFloat,
        PixelFormat.Cmyk32 => PixelFormat.Cmyk32,
        PixelFormat.Cmyk64 => PixelFormat.Cmyk64,

        // Rgba32, Bgra32, Argb32, Abgr32, La16, A8: 32bppBGRA is what most WIC consumers ask for
        _ => PixelFormat.Bgra32,
    };

    /// <summary>Lists the pixel formats of a set of capabilities, the preferred format first.</summary>
    /// <param name="capabilities">The capabilities of a format.</param>
    /// <returns>The pixel formats.</returns>
    public static PixelFormat[] Enumerate(PixelCapabilities capabilities)
    {
        var alpha = capabilities.HasFlag(PixelCapabilities.Alpha);
        var gray = capabilities.HasFlag(PixelCapabilities.Gray);
        var result = new List<PixelFormat>(12);
        if (capabilities.HasFlag(PixelCapabilities.Depth8))
        {
            if (alpha)
            {
                result.Add(PixelFormat.Bgra32);
                result.Add(PixelFormat.Rgba32);
            }

            result.Add(PixelFormat.Rgb24);
            if (gray)
            {
                result.Add(PixelFormat.Gray8);
            }
        }

        if (capabilities.HasFlag(PixelCapabilities.Depth16))
        {
            if (alpha)
            {
                result.Add(PixelFormat.Rgba64);
            }

            result.Add(PixelFormat.Rgb48);
            if (gray)
            {
                result.Add(PixelFormat.Gray16);
            }
        }

        if (capabilities.HasFlag(PixelCapabilities.Float))
        {
            result.Add(PixelFormat.RgbaFloat);
            result.Add(PixelFormat.RgbaHalf);
            if (gray)
            {
                result.Add(PixelFormat.GrayFloat);
            }
        }

        if (capabilities.HasFlag(PixelCapabilities.Cmyk))
        {
            result.Add(PixelFormat.Cmyk32);
            if (capabilities.HasFlag(PixelCapabilities.Depth16))
            {
                result.Add(PixelFormat.Cmyk64);
            }
        }

        return [.. result];
    }

    /// <summary>
    /// Chooses the pixel format an encoder uses when a caller asks for <paramref name="requested"/>: that format when
    /// the encoder stores it, otherwise the supported format that loses the least (precision first, then alpha).
    /// </summary>
    /// <param name="requested">The WIC pixel format the caller proposes.</param>
    /// <param name="supported">The pixel formats of the encoder, the preferred format first.</param>
    /// <returns>The pixel format to use.</returns>
    public static PixelFormat ChooseClosest(in Guid requested, ReadOnlySpan<PixelFormat> supported)
    {
        if (TryFromWic(requested, out var exact) && supported.Contains(exact))
        {
            return exact;
        }

        if (!TryDescribe(requested, out var depth, out var alpha, out var gray, out var cmyk))
        {
            return supported[0];
        }

        var best = supported[0];
        var bestCost = int.MaxValue;
        foreach (var candidate in supported)
        {
            Describe(candidate, out var candidateDepth, out var candidateAlpha, out var candidateGray, out var candidateCmyk);
            var cost = 0;
            if (candidateCmyk != cmyk)
            {
                cost += 1000;
            }

            cost += candidateDepth < depth ? 100 * (depth - candidateDepth) : 5 * (candidateDepth - depth);
            if (gray != candidateGray)
            {
                cost += candidateGray ? 500 : 3;
            }

            if (alpha != candidateAlpha)
            {
                cost += candidateAlpha ? 2 : 50;
            }

            if (cost < bestCost)
            {
                best = candidate;
                bestCost = cost;
            }
        }

        return best;
    }

    private static bool TryDescribe(in Guid wic, out int depth, out bool alpha, out bool gray, out bool cmyk)
    {
        if (TryFromWic(wic, out var format))
        {
            Describe(format, out depth, out alpha, out gray, out cmyk);
            return true;
        }

        foreach (var foreign in s_foreign)
        {
            if (foreign.Wic == wic)
            {
                (depth, alpha, gray, cmyk) = (foreign.Depth, foreign.Alpha, foreign.Gray, foreign.Cmyk);
                return true;
            }
        }

        (depth, alpha, gray, cmyk) = (DepthClass8, false, false, false);
        return false;
    }

    private static void Describe(PixelFormat format, out int depth, out bool alpha, out bool gray, out bool cmyk)
    {
        depth = PixelFormats.IsFloatingPoint(format) ? DepthClassFloat : PixelFormats.GetBitsPerComponent(format) > 8 ? DepthClass16 : DepthClass8;
        alpha = PixelFormats.HasAlpha(format);
        gray = PixelFormats.IsGrayscale(format);
        cmyk = PixelFormats.IsCmyk(format);
    }
}
