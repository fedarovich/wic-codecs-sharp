using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;

namespace WicCodecsSharp.Benchmarks;

/// <summary>One format at one image size.</summary>
/// <param name="Key">The key of the format.</param>
/// <param name="Size">The width and height of the image, in pixels.</param>
public sealed record BenchmarkCase(string Key, int Size)
{
    private static readonly int[] s_sizes = ReadList("WICCODECSSHARP_BENCH_SIZES")?.Select(int.Parse).ToArray() ?? [256, 1024, 4096];

    private static readonly string[]? s_formats = ReadList("WICCODECSSHARP_BENCH_FORMATS");

    internal FormatDescriptor Format => FormatRegistry.Find(Key) ?? throw new InvalidOperationException($"Unknown format {Key}.");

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

    /// <summary>
    /// Lists the formats that can be written both ways, lossy and lossless, at every size and in both ways.
    /// </summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<CompressionCase> Compressions()
    {
        foreach (var key in CompressionCase.Formats)
        {
            // HEIC is not in a build without it
            if (!IsSelected(key) || FormatRegistry.Find(key) is null)
            {
                continue;
            }

            foreach (var size in s_sizes)
            {
                yield return new CompressionCase(key, size, Lossless: true);
                yield return new CompressionCase(key, size, Lossless: false);
            }
        }
    }

    /// <inheritdoc />
    public override string ToString() => $"{Key} {Size}";

    private static bool IsSelected(string key) => s_formats is null || s_formats.Contains(key, StringComparer.OrdinalIgnoreCase);

    // The environment variables WICCODECSSHARP_BENCH_FORMATS and WICCODECSSHARP_BENCH_SIZES narrow a run: "Png,Jpeg", "256,1024"
    private static string[]? ReadList(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrWhiteSpace(value) ? null : value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}

/// <summary>One format at one image size, written lossy or lossless.</summary>
/// <param name="Key">The key of the format.</param>
/// <param name="Size">The width and height of the image, in pixels.</param>
/// <param name="Lossless">Whether the file keeps every pixel as it is.</param>
public sealed record CompressionCase(string Key, int Size, bool Lossless)
{
    /// <summary>
    /// Gets the formats with a lossy and a lossless way of writing. Five have the option <c>Lossless</c>; JPEG has a
    /// lossless coding process, TIFF stores JPEG strips beside its lossless compressions, and OpenEXR has lossy
    /// compressions, of which DWAA stands here. The texture formats (DDS, KTX 2.0) are left out: their lossy way is a
    /// block compression for graphics hardware, chosen with the texture format.
    /// </summary>
    internal static readonly string[] Formats = ["Avif", "Heic", "Jpeg", "Jpeg2000", "JpegXl", "OpenExr", "Tiff", "WebP"];

    internal FormatDescriptor Format => FormatRegistry.Find(Key) ?? throw new InvalidOperationException($"Unknown format {Key}.");

    /// <summary>
    /// Gets the encoder options that choose the way of writing, as numbers and booleans; every other option keeps its
    /// default. Both ways are set, so that a new default of an encoder does not change what a case measures. The
    /// lossless TIFF is the one exception: it takes the compression the encoder chooses, as the other benchmarks do.
    /// </summary>
    internal Dictionary<string, object> Options => Key switch
    {
        "Jpeg" => new() { ["Process"] = Lossless ? 2d : 0d },
        "Tiff" => new() { ["TiffCompressionMethod"] = Lossless ? 0d : 9d },
        "OpenExr" => new() { ["Compression"] = Lossless ? 3d : 8d },
        _ => new() { ["Lossless"] = Lossless },
    };

    /// <inheritdoc />
    public override string ToString() => $"{Key} {Size} {(Lossless ? "lossless" : "lossy")}";
}
