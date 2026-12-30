using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using Meziantou.Framework.Imaging.Metadata;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Imaging;

namespace WicCodecsSharp.Tests.Infrastructure;

/// <summary>Test images, and the imaging library used directly as the reference the codecs are compared with.</summary>
internal static class Samples
{
    /// <summary>Gets every format of the build under test.</summary>
    public static IEnumerable<string> FormatKeys()
    {
        foreach (var format in FormatRegistry.All)
        {
            yield return format.Key;
        }
    }

    public static FormatDescriptor Format(string key) => FormatRegistry.Find(key) ?? throw new ArgumentException($"Unknown format {key}.");

    /// <summary>Creates an image whose every pixel differs from its neighbors, with varying transparency.</summary>
    public static Image<Rgba32> Gradient(int width, int height, bool alpha = true, int seed = 0)
    {
        var image = new Image<Rgba32>(width, height);
        image.Frames[0].ProcessPixelRows((rows) =>
        {
            for (var y = 0; y < rows.Height; y++)
            {
                var row = rows.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    row[x] = new Rgba32(
                        (byte)((x * 255 / Math.Max(1, width - 1)) + seed),
                        (byte)((y * 255 / Math.Max(1, height - 1)) + (seed * 3)),
                        (byte)(((x + y) * 7) + (seed * 5)),
                        alpha ? (byte)(255 - ((x * 3 + y * 5) % 200)) : (byte)255);
                }
            }
        });
        return image;
    }

    /// <summary>Returns the pixels of the first frame of an image, converted to a pixel format.</summary>
    public static PixelBuffer ToBuffer(Image image, PixelFormat format, int frameIndex = 0)
    {
        using var converted = Convert(image, format);
        var frame = converted.Frames[frameIndex];
        var pixels = new byte[frame.Width * frame.Height * PixelFormats.GetBytesPerPixel(format)];
        frame.CopyPixelBytesTo(pixels);
        return new PixelBuffer(frame.Width, frame.Height, format, pixels);
    }

    /// <summary>Converts an image to a pixel format chosen at run time.</summary>
    public static Image Convert(Image image, PixelFormat format) => format switch
    {
        PixelFormat.Bgra32 => image.CloneAs<Bgra32>(),
        PixelFormat.Rgba32 => image.CloneAs<Rgba32>(),
        PixelFormat.Rgb24 => image.CloneAs<Rgb24>(),
        PixelFormat.Gray8 => image.CloneAs<Gray8>(),
        PixelFormat.Rgba64 => image.CloneAs<Rgba64>(),
        PixelFormat.Rgb48 => image.CloneAs<Rgb48>(),
        PixelFormat.Gray16 => image.CloneAs<Gray16>(),
        PixelFormat.RgbaFloat => image.CloneAs<RgbaFloat>(),
        PixelFormat.RgbaHalf => image.CloneAs<RgbaHalf>(),
        PixelFormat.GrayFloat => image.CloneAs<GrayFloat>(),
        PixelFormat.Cmyk32 => image.CloneAs<Cmyk32>(new PixelConversionOptions { CmykConversion = CmykPixelConversionOptions.Default }),
        PixelFormat.Cmyk64 => image.CloneAs<Cmyk64>(new PixelConversionOptions { CmykConversion = CmykPixelConversionOptions.Default }),
        PixelFormat.La16 => image.CloneAs<La16>(),
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>Encodes an image with the library, with the default options of the codec pack for the format.</summary>
    public static byte[] Encode(FormatDescriptor format, Image image, Dictionary<string, object>? options = null)
    {
        using var stream = new MemoryStream();
        image.Save(stream, CreateEncoder(format, options));
        return stream.ToArray();
    }

    /// <summary>Returns the encoder the codec pack builds for a set of option values.</summary>
    public static ImageEncoder CreateEncoder(FormatDescriptor format, Dictionary<string, object>? options = null)
    {
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (name, value) in options ?? [])
        {
            values[name] = value switch
            {
                bool or string => value,
                _ => System.Convert.ToDouble(value),
            };
        }

        return format.EncoderFactory(new OptionValues(values));
    }

    /// <summary>Encodes a small sample of a format: a still image every format can store.</summary>
    public static byte[] EncodeSample(FormatDescriptor format, int width = 48, int height = 32)
    {
        using var image = Gradient(width, height, alpha: format.EncodePixels.HasFlag(PixelCapabilities.Alpha));
        return Encode(format, image);
    }

    /// <summary>Decodes the first frame with the library, as the reference result.</summary>
    public static PixelBuffer ReferenceDecode(byte[] data, PixelFormat format)
    {
        using var stream = new MemoryStream(data);
        using var image = PixelDispatch.Load(format, stream, new ImageDecodeOptions { Configuration = CodecConfiguration.Default, CmykConversion = PixelFormats.IsCmyk(format) ? null : CmykConversionOptions.Default });
        var frame = image.Frames[0];
        var pixels = new byte[frame.Width * frame.Height * PixelFormats.GetBytesPerPixel(format)];
        frame.CopyPixelBytesTo(pixels);
        return new PixelBuffer(frame.Width, frame.Height, format, pixels);
    }

    /// <summary>Encodes an animation of full-canvas frames with the library.</summary>
    public static byte[] EncodeAnimation(FormatDescriptor format, int frameCount, int width = 24, int height = 16, int? totalPlays = null)
    {
        using var stream = new MemoryStream();
        var options = new ImageWriterOptions(width, height)
        {
            Encoder = CreateEncoder(format),
            LeaveOpen = true,
            ExpectedFrameCount = frameCount,
            Animation = new AnimationMetadata { TotalPlays = totalPlays },
        };
        using (var writer = Image.CreateWriter<Rgba32>(stream, options))
        {
            for (var i = 0; i < frameCount; i++)
            {
                using var frame = Gradient(width, height, alpha: false, seed: i * 20);
                frame.Frames[0].Metadata.Duration = FrameDuration.FromMilliseconds(40 * (i + 1));
                writer.WriteFrame(frame.Frames[0]);
            }

            writer.Complete();
        }

        return stream.ToArray();
    }

    /// <summary>Largest difference between two buffers of 8-bit samples.</summary>
    public static int MaxDifference(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        if (left.Length != right.Length)
        {
            return int.MaxValue;
        }

        var max = 0;
        for (var i = 0; i < left.Length; i++)
        {
            max = Math.Max(max, Math.Abs(left[i] - right[i]));
        }

        return max;
    }
}
