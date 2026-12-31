using System.Globalization;
using System.Text;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Registration;

namespace WicCodecsSharp.RegGen;

/// <summary>
/// Rewrites the sections of the README that repeat the format table of the codecs: identifiers, capabilities and
/// encoder options. A section lies between <c>&lt;!-- generated:name --&gt;</c> and <c>&lt;!-- /generated:name --&gt;</c>.
/// </summary>
internal static class ReadmeWriter
{
    public static string Update(string readme)
    {
        readme = Replace(readme, "identifiers", Identifiers());
        readme = Replace(readme, "formats", Formats());
        readme = Replace(readme, "options", Options());
        return readme;
    }

    private static string Replace(string readme, string section, string content)
    {
        var begin = $"<!-- generated:{section} -->";
        var end = $"<!-- /generated:{section} -->";
        var start = readme.IndexOf(begin, StringComparison.Ordinal);
        var stop = readme.IndexOf(end, StringComparison.Ordinal);
        if (start < 0 || stop < start)
        {
            throw new InvalidOperationException($"The README has no section '{section}'.");
        }

        var newLine = readme.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return string.Concat(readme.AsSpan(0, start + begin.Length), newLine, content.ReplaceLineEndings(newLine), readme.AsSpan(stop));
    }

    private static string Identifiers()
    {
        var text = new StringBuilder();
        text.AppendLine();
        text.AppendLine("| | GUID |");
        text.AppendLine("|---|---|");
        text.AppendLine(CultureInfo.InvariantCulture, $"| Vendor (`VendorGUID` of every codec) | `{RegistrationModel.Braces(FormatRegistry.VendorGuid)}` |");
        text.AppendLine(CultureInfo.InvariantCulture, $"| ETW provider of the log | `{RegistrationModel.Braces(CodecEventSource.ProviderId)}` |");
        text.AppendLine();
        text.AppendLine("| Format | Decoder CLSID | Encoder CLSID | Container format |");
        text.AppendLine("|---|---|---|---|");
        foreach (var format in FormatRegistry.All)
        {
            var container = format.ContainerFormat == FormatRegistry.MakeGuid(FormatRegistry.GuidKind.Container, format.Format) ? string.Empty : " (WIC)";
            text.AppendLine(CultureInfo.InvariantCulture, $"| {format.DisplayName} | `{RegistrationModel.Braces(format.DecoderClsid)}` | `{RegistrationModel.Braces(format.EncoderClsid)}` | `{RegistrationModel.Braces(format.ContainerFormat)}`{container} |");
        }

        text.AppendLine();
        return text.ToString();
    }

    private static string Formats()
    {
        var text = new StringBuilder();
        text.AppendLine();
        text.AppendLine("| Format | Key | Extensions | Frames | Decodes to | Encodes from | Installed by default |");
        text.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var format in FormatRegistry.All)
        {
            var frames = format switch
            {
                { SupportsAnimation: true } => "animation",
                { EncodeModel: EncodeModel.Collection, CollectionKind: ImageCollectionKind.Pages } => "pages",
                { EncodeModel: EncodeModel.Collection, CollectionKind: ImageCollectionKind.Representations } => "sizes",
                { EncodeModel: EncodeModel.Collection, CollectionKind: ImageCollectionKind.TextureSurfaces } => "surfaces",
                { DecodeModel: DecodeModel.Collection } => "pages (decode)",
                _ => "one",
            };
            var extensions = string.Join(' ', format.FileExtensions.Select(e => $"`{e}`"));
            var scaled = format.SupportsScaledDecode ? " (scaled decode)" : string.Empty;
            var installed = format.InboxOverlap ? "no (Windows has a codec)" : "yes";
            text.AppendLine(CultureInfo.InvariantCulture, $"| {format.DisplayName} | `{format.Key}` | {extensions} | {frames} | {PixelFormats(format.DecoderPixelFormats)}{scaled} | {PixelFormats(format.EncoderPixelFormats)} | {installed} |");
        }

        text.AppendLine();
        return text.ToString();
    }

    private static string Options()
    {
        var text = new StringBuilder();
        text.AppendLine();
        foreach (var format in FormatRegistry.All)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"#### {format.DisplayName}");
            text.AppendLine();
            text.AppendLine("| Option | Type | Default | Description |");
            text.AppendLine("|---|---|---|---|");
            foreach (var option in format.EncoderOptions)
            {
                var type = option.Type switch
                {
                    OptionType.Boolean => "`VT_BOOL`",
                    OptionType.Byte => "`VT_UI1`",
                    OptionType.Int32 => "`VT_I4`",
                    OptionType.UInt32 => "`VT_UI4`",
                    OptionType.Single => "`VT_R4`",
                    _ => "`VT_BSTR`",
                };
                var value = option.Default switch
                {
                    null or "" => "(none)",
                    bool b => b ? "true" : "false",
                    float f => f.ToString("0.###", CultureInfo.InvariantCulture),
                    uint u when option.Name.EndsWith("Color", StringComparison.Ordinal) => u == 0 ? "0" : $"0x{u:X8}",
                    IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                    var other => other.ToString(),
                };
                text.AppendLine(CultureInfo.InvariantCulture, $"| `{option.Name}` | {type} | {value} | {option.Description.Replace("|", "\\|", StringComparison.Ordinal)} |");
            }

            text.AppendLine();
        }

        return text.ToString();
    }

    private static string PixelFormats(PixelFormat[] formats)
    {
        var names = new List<string>();
        foreach (var format in formats)
        {
            names.Add(format switch
            {
                PixelFormat.Bgra32 => "32bppBGRA",
                PixelFormat.Rgba32 => "32bppRGBA",
                PixelFormat.Rgb24 => "24bppRGB",
                PixelFormat.Gray8 => "8bppGray",
                PixelFormat.Rgba64 => "64bppRGBA",
                PixelFormat.Rgb48 => "48bppRGB",
                PixelFormat.Gray16 => "16bppGray",
                PixelFormat.RgbaFloat => "128bppRGBAFloat",
                PixelFormat.RgbaHalf => "64bppRGBAHalf",
                PixelFormat.GrayFloat => "32bppGrayFloat",
                PixelFormat.Cmyk32 => "32bppCMYK",
                PixelFormat.Cmyk64 => "64bppCMYK",
                _ => format.ToString(),
            });
        }

        return string.Join(", ", names);
    }
}
