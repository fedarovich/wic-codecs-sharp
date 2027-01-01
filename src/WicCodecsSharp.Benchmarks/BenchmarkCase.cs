using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;

namespace WicCodecsSharp.Benchmarks;

/// <summary>One format at one image size, and for a format that can be written both ways, lossy or lossless.</summary>
/// <param name="Key">The key of the format.</param>
/// <param name="Size">The width and height of the image, in pixels.</param>
/// <param name="Lossless">
/// Whether the file keeps every pixel as it is; <see langword="null"/> for the way the encoder writes when no option is
/// set, which is the only way of most formats.
/// </param>
public sealed record BenchmarkCase(string Key, int Size, bool? Lossless = null)
{
    /// <summary>
    /// The formats with a lossy and a lossless way of writing. Five have the option <c>Lossless</c>; JPEG has a
    /// lossless coding process, TIFF stores JPEG strips beside its lossless compressions, and OpenEXR has lossy
    /// compressions, of which DWAA stands here. The texture formats (DDS, KTX 2.0) are left out: their lossy way is a
    /// block compression for graphics hardware, chosen with the texture format.
    /// </summary>
    private static readonly string[] s_twoWays = ["Avif", "Heic", "Jpeg", "Jpeg2000", "JpegXl", "OpenExr", "Tiff", "WebP"];

    private static readonly int[] s_sizes = ReadList("WICCODECSSHARP_BENCH_SIZES")?.Select(int.Parse).ToArray() ?? [256, 1024, 4096];

    private static readonly string[]? s_formats = ReadList("WICCODECSSHARP_BENCH_FORMATS");

    private static readonly string s_ways = ReadWays();

    internal FormatDescriptor Format => FormatRegistry.Find(Key) ?? throw new InvalidOperationException($"Unknown format {Key}.");

    /// <summary>
    /// Gets the encoder options that choose the way of writing, as numbers and booleans; every other option keeps its
    /// default, and a case without a way sets none. Both ways are set, so that a new default of an encoder does not
    /// change what a case measures. The lossless TIFF is the one exception: it takes the compression the encoder
    /// chooses.
    /// </summary>
    internal Dictionary<string, object> Options => Lossless is not { } lossless ? [] : Key switch
    {
        "Jpeg" => new() { ["Process"] = lossless ? 2d : 0d },
        "Tiff" => new() { ["TiffCompressionMethod"] = lossless ? 0d : 9d },
        "OpenExr" => new() { ["Compression"] = lossless ? 3d : 8d },
        _ => new() { ["Lossless"] = lossless },
    };

    /// <summary>Lists every format at every size it can store.</summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<BenchmarkCase> All()
    {
        foreach (var format in FormatRegistry.All)
        {
            if (!IsSelected(format.Key))
            {
                continue;
            }

            foreach (var size in s_sizes)
            {
                // Icons and cursors are at most 256 pixels wide
                if (size <= 256 || format.Format is not (ImageFormat.Ico or ImageFormat.Cur or ImageFormat.Ani))
                {
                    yield return new BenchmarkCase(format.Key, size);
                }
            }
        }
    }

    /// <summary>
    /// Lists every format at every size it can store, and the formats that can be written both ways once lossless and
    /// once lossy. The environment variable WICCODECSSHARP_BENCH_WAYS narrows that: "Lossless", "Lossy", or "Default"
    /// for one case per format that sets no option, as an application that leaves the choice to the encoder.
    /// </summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<BenchmarkCase> Ways()
    {
        foreach (var one in All())
        {
            if (s_ways == "DEFAULT" || !s_twoWays.Contains(one.Key))
            {
                yield return one;
                continue;
            }

            if (s_ways != "LOSSY")
            {
                yield return one with { Lossless = true };
            }

            if (s_ways != "LOSSLESS")
            {
                yield return one with { Lossless = false };
            }
        }
    }

    /// <summary>Lists the formats Windows has its own codec for, at every size.</summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<BenchmarkCase> Inbox()
    {
        foreach (var key in (string[])["Png", "Jpeg", "Bmp", "Tiff", "Gif"])
        {
            if (!IsSelected(key))
            {
                continue;
            }

            foreach (var size in s_sizes)
            {
                yield return new BenchmarkCase(key, size);
            }
        }
    }

    /// <summary>
    /// Lists the formats Windows has an encoder for that takes color pixels, at every size. GIF is left out: the encoder
    /// of Windows only takes indexed pixels, with a palette the application builds, so it does not do the color reduction
    /// that is most of the work of the GIF encoder of this project.
    /// </summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<BenchmarkCase> InboxEncoders() => Inbox().Where(c => c.Key != "Gif");

    /// <summary>Lists BMP at the sizes whose file is a megabyte or more: the files that are mostly written, hardly computed.</summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<BenchmarkCase> LargeFiles() => Inbox().Where(c => c.Key == "Bmp" && c.Size >= 1024);

    /// <summary>Lists every format at the sizes that are larger than a thumbnail.</summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<BenchmarkCase> Thumbnails() => All().Where(c => c.Size > 256);

    /// <summary>Lists the formats Windows has its own codec for, at the sizes that are larger than a thumbnail.</summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<BenchmarkCase> InboxThumbnails() => Inbox().Where(c => c.Size > 256);

    /// <inheritdoc />
    public override string ToString() => Lossless is not { } lossless ? $"{Key} {Size}" : $"{Key} {Size} {(lossless ? "lossless" : "lossy")}";

    private static bool IsSelected(string key) => s_formats is null || s_formats.Contains(key, StringComparer.OrdinalIgnoreCase);

    private static string ReadWays()
    {
        var value = Environment.GetEnvironmentVariable("WICCODECSSHARP_BENCH_WAYS");
        var ways = string.IsNullOrWhiteSpace(value) ? "BOTH" : value.Trim().ToUpperInvariant();
        return ways is "BOTH" or "DEFAULT" or "LOSSLESS" or "LOSSY"
            ? ways
            : throw new ArgumentException($"Unknown WICCODECSSHARP_BENCH_WAYS '{value}'. Use Both, Default, Lossless or Lossy.");
    }

    // The environment variables WICCODECSSHARP_BENCH_FORMATS and WICCODECSSHARP_BENCH_SIZES narrow a run: "Png,Jpeg", "256,1024"
    private static string[]? ReadList(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrWhiteSpace(value) ? null : value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
