using Microsoft.Win32;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Registration;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>
/// The registry content that makes WIC find the codecs. The tests write it under a scratch key of the current user,
/// never under <c>Software\Classes</c>.
/// </summary>
public class RegistrationTests
{
    private const string ModulePath = @"C:\Codecs\WicCodecsSharp.dll";

    /// <summary>The vendor GUID of the codecs of Microsoft.</summary>
    private static readonly Guid Microsoft = new("F0E749CA-EDEF-4589-A73A-EE0E626A2A2B");

    [Test]
    public async Task Default_selection_leaves_the_formats_of_windows_alone()
    {
        var selected = Registrar.SelectFormats(null).Select(f => f.Key).ToHashSet();

        foreach (var key in (string[])["Png", "Jpeg", "Gif", "Bmp", "Tiff", "Ico", "Cur", "Dds"])
        {
            await Assert.That(selected.Contains(key)).IsFalse().Because(key);
        }

        foreach (var key in (string[])["Qoi", "Tga", "Avif", "JpegXl", "Jpeg2000", "OpenExr", "Psd", "WebP"])
        {
            await Assert.That(selected.Contains(key)).IsTrue().Because(key);
        }
    }

    [Test]
    public async Task Selection_takes_a_list_of_formats_or_all()
    {
        var list = Registrar.SelectFormats("png; QOI ,tga").Select(f => f.Key).ToArray();
        var all = Registrar.SelectFormats(" ALL ");
        var unknown = Com.HResultOf(() => Registrar.SelectFormats("Png;Nope"));

        await Assert.That(list.SequenceEqual((string[])["Png", "Qoi", "Tga"])).IsTrue();
        await Assert.That(all.Count).IsEqualTo(FormatRegistry.All.Count);
        await Assert.That(unknown).IsEqualTo(HResults.E_INVALIDARG);
    }

    [Test]
    public async Task Register_writes_what_wic_reads_and_unregister_removes_it()
    {
        var qoi = Samples.Format("Qoi");
        var png = Samples.Format("Png");
        var path = $@"Software\WicCodecsSharp.Tests\{Guid.NewGuid():N}";
        using var classes = Registry.CurrentUser.CreateSubKey(path, writable: true);
        try
        {
            Registrar.Register(classes, ModulePath, [qoi, png], shellIntegration: true);

            var decoder = $@"CLSID\{RegistrationModel.Braces(qoi.DecoderClsid)}";
            var encoder = $@"CLSID\{RegistrationModel.Braces(qoi.EncoderClsid)}";
            var decoderInstance = $@"CLSID\{{7ED96837-96F0-4812-B211-F13C24117ED3}}\Instance\{RegistrationModel.Braces(qoi.DecoderClsid)}";
            var encoderInstance = $@"CLSID\{{AC757296-3522-4E11-9862-C17BE5A1767E}}\Instance\{RegistrationModel.Braces(qoi.EncoderClsid)}";

            await Assert.That(Read(classes, $@"{decoder}\InprocServer32", null)).IsEqualTo(ModulePath);
            await Assert.That(Read(classes, $@"{decoder}\InprocServer32", "ThreadingModel")).IsEqualTo("Both");
            await Assert.That(Read(classes, decoder, "ContainerFormat")).IsEqualTo(RegistrationModel.Braces(qoi.ContainerFormat));
            await Assert.That(Read(classes, decoder, "Vendor")).IsEqualTo("{57490000-7C1E-4B5A-9D3F-5743A9C0D5E1}");
            await Assert.That(Read(classes, encoder, "Vendor")).IsEqualTo("{57490000-7C1E-4B5A-9D3F-5743A9C0D5E1}");

            // The version of the codec is the one of the build, not a number written into the source
            var version = typeof(RegistrationModel).Assembly.GetName().Version!.ToString(4);
            await Assert.That(Read(classes, decoder, "Version")).IsEqualTo(version);
            await Assert.That(Read(classes, encoder, "Version")).IsEqualTo(version);
            await Assert.That(Read(classes, decoder, "SpecVersion")).IsEqualTo("1.0.0.0");
            await Assert.That(Read(classes, decoder, "FileExtensions")).IsEqualTo(".qoi");
            await Assert.That(Read(classes, decoder, "MimeTypes")).IsNotNull();
            await Assert.That(Read(classes, $@"{decoder}\Patterns\0", "Position")).IsEqualTo(0);
            await Assert.That(Read(classes, $@"{decoder}\Patterns\0", "Length")).IsEqualTo(4);
            await Assert.That(((byte[])Read(classes, $@"{decoder}\Patterns\0", "Pattern")!).SequenceEqual("qoif"u8.ToArray())).IsTrue();
            await Assert.That(((byte[])Read(classes, $@"{decoder}\Patterns\0", "Mask")!).SequenceEqual((byte[])[255, 255, 255, 255])).IsTrue();
            await Assert.That(Exists(classes, $@"{decoder}\Formats\{RegistrationModel.Braces(WicGuids.PixelFormat32bppBGRA)}")).IsTrue();
            await Assert.That(Exists(classes, $@"{encoder}\Formats\{RegistrationModel.Braces(WicGuids.PixelFormat32bppBGRA)}")).IsTrue();
            await Assert.That(Read(classes, decoderInstance, "CLSID")).IsEqualTo(RegistrationModel.Braces(qoi.DecoderClsid));
            await Assert.That(Read(classes, encoderInstance, "CLSID")).IsEqualTo(RegistrationModel.Braces(qoi.EncoderClsid));

            // Thumbnails are only claimed for formats Windows does not handle itself
            await Assert.That(Read(classes, $@".qoi\ShellEx\{RegistrationModel.ThumbnailProviderSlot}", null)).IsEqualTo(RegistrationModel.PhotoThumbnailProvider);
            await Assert.That(Read(classes, $@"SystemFileAssociations\.qoi\ShellEx\{RegistrationModel.ThumbnailProviderSlot}", null)).IsEqualTo(RegistrationModel.PhotoThumbnailProvider);
            await Assert.That(Exists(classes, ".png")).IsFalse();
            await Assert.That(Exists(classes, $@"CLSID\{RegistrationModel.Braces(png.DecoderClsid)}")).IsTrue();

            Registrar.Unregister(classes, FormatRegistry.All);

            await Assert.That(Exists(classes, decoder)).IsFalse();
            await Assert.That(Exists(classes, encoder)).IsFalse();
            await Assert.That(Exists(classes, decoderInstance)).IsFalse();
            await Assert.That(Exists(classes, encoderInstance)).IsFalse();
            await Assert.That(Exists(classes, ".qoi")).IsFalse();
            await Assert.That(Exists(classes, @"SystemFileAssociations\.qoi")).IsFalse();
            await Assert.That(Exists(classes, $@"CLSID\{RegistrationModel.Braces(png.DecoderClsid)}")).IsFalse();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        }
    }

    [Test]
    public async Task Thumbnail_handler_of_windows_or_of_another_application_is_never_touched()
    {
        var qoi = Samples.Format("Qoi");
        var path = $@"Software\WicCodecsSharp.Tests\{Guid.NewGuid():N}";
        var foreign = $@".qoi\ShellEx\{RegistrationModel.ThumbnailProviderSlot}";
        var own = $@"SystemFileAssociations\.qoi\ShellEx\{RegistrationModel.ThumbnailProviderSlot}";
        using var classes = Registry.CurrentUser.CreateSubKey(path, writable: true);
        try
        {
            // Someone registered the same provider before: that key is theirs, even though the value is the same
            using (var key = classes.CreateSubKey(foreign, writable: true))
            {
                key.SetValue(null, RegistrationModel.PhotoThumbnailProvider);
            }

            Registrar.Register(classes, ModulePath, [qoi], shellIntegration: true);
            var markedForeign = Read(classes, foreign, RegistrationModel.ShellOwnerValue);
            var markedOwn = Read(classes, own, RegistrationModel.ShellOwnerValue);
            Registrar.Unregister(classes, [qoi]);

            await Assert.That(markedForeign).IsNull();
            await Assert.That(markedOwn).IsNotNull();
            await Assert.That(Read(classes, foreign, null)).IsEqualTo(RegistrationModel.PhotoThumbnailProvider);
            await Assert.That(Exists(classes, own)).IsFalse();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        }
    }

    [Test]
    public async Task Formats_windows_shows_itself_get_no_thumbnail_handler()
    {
        await Assert.That(RegistrationModel.GetShellHandlerKeys(Samples.Format("Png")).Count).IsEqualTo(0);
        await Assert.That(RegistrationModel.GetShellHandlerKeys(Samples.Format("Cur")).Count).IsEqualTo(0);
        await Assert.That(RegistrationModel.GetShellHandlerKeys(Samples.Format("Ani")).Count).IsEqualTo(0);
        await Assert.That(RegistrationModel.GetShellHandlerKeys(Samples.Format("Qoi")).Count).IsEqualTo(2);
    }

    [Test]
    [MethodDataSource(typeof(Samples), nameof(Samples.FormatKeys))]
    public async Task Registered_patterns_are_the_patterns_of_the_format(string key)
    {
        var format = Samples.Format(key);

        var entries = RegistrationModel.GetDecoderEntries(format, ModulePath);
        var patterns = entries.Count(e => e.Name == "Pattern");
        var masks = entries.Where(e => e.Name == "Mask").ToList();
        var lengths = entries.Where(e => e.Name == "Length").ToList();

        await Assert.That(patterns).IsEqualTo(format.Patterns.Length);
        for (var i = 0; i < format.Patterns.Length; i++)
        {
            await Assert.That(((byte[])masks[i].Value!).Length).IsEqualTo(format.Patterns[i].Pattern.Length);
            await Assert.That((int)lengths[i].Value!).IsEqualTo(format.Patterns[i].Pattern.Length);
        }
    }

    [Test]
    public async Task Codec_values_have_the_names_the_codecs_registered_by_windows_use()
    {
        // WIC ignores a value it does not know, silently: a codec once registered its vendor as "VendorGUID" and WIC
        // reported no vendor for it. The codecs Windows itself registers (camera raw, JPEG XL) show the names it reads.
        var qoi = Samples.Format("Qoi");
        var ours = RegistrationModel.GetDecoderEntries(qoi, ModulePath)
            .Concat(RegistrationModel.GetEncoderEntries(qoi, ModulePath))
            .Where(e => e.Name is not null && e.Key.StartsWith(@"CLSID\{5749", StringComparison.OrdinalIgnoreCase) && e.Key.Count(c => c == '\\') == 1)
            .Select(e => e.Name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var clsid = Registry.LocalMachine.OpenSubKey(@"Software\Classes\CLSID"))
        {
            foreach (var category in (string[])["{7ED96837-96F0-4812-B211-F13C24117ED3}", "{AC757296-3522-4E11-9862-C17BE5A1767E}"])
            {
                using var instances = clsid?.OpenSubKey($@"{category}\Instance");
                foreach (var name in instances?.GetSubKeyNames() ?? [])
                {
                    using var codec = clsid!.OpenSubKey(name);
                    if (codec?.GetValue("Vendor") as string is { } vendor && Guid.TryParse(vendor, out var guid) && guid == Microsoft)
                    {
                        known.UnionWith(codec.GetValueNames());
                    }
                }
            }
        }

        await Assert.That(ours.Contains("Vendor")).IsTrue();
        await Assert.That(ours.Contains("ContainerFormat")).IsTrue();

        // A Windows without a registered codec of its own has nothing to compare with
        if (known.Count > 0)
        {
            var unknown = ours.Where(name => !known.Contains(name)).ToArray();
            await Assert.That(unknown.Length).IsEqualTo(0).Because(string.Join(", ", unknown));
        }
    }

    private static object? Read(RegistryKey classes, string key, string? name)
    {
        using var opened = classes.OpenSubKey(key);
        return opened?.GetValue(name);
    }

    private static bool Exists(RegistryKey classes, string key)
    {
        using var opened = classes.OpenSubKey(key);
        return opened is not null;
    }
}
