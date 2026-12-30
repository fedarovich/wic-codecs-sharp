using Meziantou.Framework.Imaging;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>The format table: identifiers, signatures and encoder options.</summary>
public class FormatRegistryTests
{
    [Test]
    public async Task Heic_is_present_unless_the_build_opts_out()
    {
#if NO_HEIC_SUPPORT
        await Assert.That(FormatRegistry.Find("Heic")).IsNull();
        await Assert.That(FormatRegistry.All.Count).IsEqualTo(23);
#else
        await Assert.That(FormatRegistry.Find("Heic")).IsNotNull();
        await Assert.That(FormatRegistry.All.Count).IsEqualTo(24);
#endif
    }

    [Test]
    public async Task Identifiers_follow_the_documented_scheme()
    {
        var png = Samples.Format("Png");

        await Assert.That(png.DecoderClsid).IsEqualTo(new Guid("57490101-7C1E-4B5A-9D3F-5743A9C0D5E1"));
        await Assert.That(png.EncoderClsid).IsEqualTo(new Guid("57490201-7C1E-4B5A-9D3F-5743A9C0D5E1"));
        await Assert.That(Samples.Format("Qoi").ContainerFormat).IsEqualTo(new Guid("57490305-7C1E-4B5A-9D3F-5743A9C0D5E1"));
        await Assert.That(FormatRegistry.VendorGuid).IsEqualTo(new Guid("57490000-7C1E-4B5A-9D3F-5743A9C0D5E1"));
    }

    [Test]
    public async Task Identifiers_are_unique()
    {
        var all = new HashSet<Guid> { FormatRegistry.VendorGuid };
        var containers = new HashSet<Guid>();
        foreach (var format in FormatRegistry.All)
        {
            await Assert.That(all.Add(format.DecoderClsid)).IsTrue();
            await Assert.That(all.Add(format.EncoderClsid)).IsTrue();
            await Assert.That(containers.Add(format.ContainerFormat)).IsTrue();
        }
    }

    [Test]
    public async Task Classes_are_found_by_clsid()
    {
        foreach (var format in FormatRegistry.All)
        {
            await Assert.That(FormatRegistry.TryFindClass(format.DecoderClsid, out var decoder, out var decoderIsEncoder)).IsTrue();
            await Assert.That(ReferenceEquals(decoder, format) && !decoderIsEncoder).IsTrue();
            await Assert.That(FormatRegistry.TryFindClass(format.EncoderClsid, out var encoder, out var encoderIsEncoder)).IsTrue();
            await Assert.That(ReferenceEquals(encoder, format) && encoderIsEncoder).IsTrue();
        }

        await Assert.That(FormatRegistry.TryFindClass(Guid.NewGuid(), out _, out _)).IsFalse();
    }

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Format_has_extensions_media_types_and_pixel_formats(string key)
    {
        var format = Samples.Format(key);

        await Assert.That(format.FileExtensions.Count).IsGreaterThan(0);
        await Assert.That(format.FileExtensions[0].StartsWith('.')).IsTrue();
        await Assert.That(format.MimeTypes.Count).IsGreaterThan(0);
        await Assert.That(format.DecoderPixelFormats.Length).IsGreaterThan(0);
        await Assert.That(format.EncoderPixelFormats.Length).IsGreaterThan(0);
        await Assert.That(format.Patterns.Length).IsGreaterThan(0);
    }

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Signature_matches_a_file_of_the_format(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format);

        var matches = false;
        foreach (var pattern in format.Patterns)
        {
            matches |= pattern.Matches(data);
        }

        await Assert.That(matches).IsTrue();
    }

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Signature_does_not_claim_the_files_of_other_formats(string key)
    {
        var format = Samples.Format(key);
        var data = Samples.EncodeSample(format);

        foreach (var other in FormatRegistry.All)
        {
            // DNG files are TIFF files: both decoders match, and each one only opens its own
            if (ReferenceEquals(other, format) || (other.Format is ImageFormat.Tiff or ImageFormat.Dng && format.Format is ImageFormat.Tiff or ImageFormat.Dng))
            {
                continue;
            }

            foreach (var pattern in other.Patterns)
            {
                await Assert.That(pattern.Matches(data)).IsFalse().Because($"a pattern of {other.Key} matches a {key} file");
            }
        }
    }

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Encoder_options_are_listed_and_build_the_encoder_of_the_format(string key)
    {
        var format = Samples.Format(key);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var option in format.EncoderOptions)
        {
            await Assert.That(names.Add(option.Name)).IsTrue().Because($"option {option.Name} is listed twice");
            await Assert.That(string.IsNullOrWhiteSpace(option.Description)).IsFalse();
        }

        var encoder = format.EncoderFactory(new OptionValues());

        await Assert.That(encoder.Format).IsEqualTo(format.Format);
        await Assert.That(names.Contains("MetadataHandling")).IsTrue();
        await Assert.That(names.Contains("FrameDuration")).IsEqualTo(format.SupportsAnimation);
    }

    [Test]
    public async Task Signature_pattern_honors_mask_and_end_of_stream()
    {
        var masked = SignaturePattern.Masked(1, 0xAA, null, 0xCC);
        var footer = new SignaturePattern(2, [0x01, 0x02], [0xFF, 0xFF], EndOfStream: true);

        await Assert.That(masked.Matches([0x00, 0xAA, 0x55, 0xCC])).IsTrue();
        await Assert.That(masked.Matches([0x00, 0xAA, 0x55, 0xCD])).IsFalse();
        await Assert.That(masked.Matches([0x00, 0xAA])).IsFalse();
        await Assert.That(footer.Matches([0x09, 0x09, 0x01, 0x02])).IsTrue();
        await Assert.That(footer.Matches([0x01, 0x02, 0x09, 0x09])).IsFalse();
    }
}
