using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Registration;

/// <summary>The type of a registry value written by the registration.</summary>
internal enum RegistryValueType
{
    /// <summary>The key is created without a value.</summary>
    KeyOnly,

    /// <summary>REG_SZ.</summary>
    String,

    /// <summary>REG_DWORD.</summary>
    DWord,

    /// <summary>REG_BINARY.</summary>
    Binary,
}

/// <summary>One registry value of the registration of a codec.</summary>
/// <param name="Key">The key, relative to <c>Software\Classes</c> of HKEY_LOCAL_MACHINE or HKEY_CURRENT_USER.</param>
/// <param name="Name">The name of the value; <see langword="null"/> for the default value of the key.</param>
/// <param name="Type">The type of the value.</param>
/// <param name="Value">A <see cref="string"/>, an <see cref="int"/> or a byte array.</param>
internal sealed record RegistryEntry(string Key, string? Name, RegistryValueType Type, object? Value);

/// <summary>
/// The registry content that makes WIC find the codecs. Self-registration (<c>DllRegisterServer</c>) and the generator of
/// the installer both take it from here, so the two cannot drift apart.
/// </summary>
internal static class RegistrationModel
{
    /// <summary>The CLSID of the Windows photo thumbnail provider, which renders thumbnails through WIC.</summary>
    public const string PhotoThumbnailProvider = "{C7657C4A-9F68-40fa-A4DF-96BC08EB3551}";

    /// <summary>The shell extension slot of a thumbnail provider.</summary>
    public const string ThumbnailProviderSlot = "{e357fccd-a995-4576-b01f-234630154e96}";

    /// <summary>The name of the value that marks a thumbnail provider key written by this product.</summary>
    public const string ShellOwnerValue = "WicCodecsSharp";

    // The version of the format specification and of the color management of a codec, as the codecs of Windows
    // register them. They do not change with the version of this product.
    private const string SpecVersion = "1.0.0.0";

    /// <summary>Formats a GUID the way the registry stores CLSIDs.</summary>
    /// <param name="guid">The GUID.</param>
    /// <returns>The GUID in braces, upper case.</returns>
    public static string Braces(Guid guid) => guid.ToString("B").ToUpperInvariant();

    /// <summary>Returns the registry values of the decoder of a format.</summary>
    /// <param name="format">The format.</param>
    /// <param name="modulePath">The path of the codec DLL.</param>
    /// <returns>The registry values.</returns>
    public static List<RegistryEntry> GetDecoderEntries(FormatDescriptor format, string modulePath)
    {
        var entries = new List<RegistryEntry>();
        var clsid = Braces(format.DecoderClsid);
        AddCodec(entries, format, clsid, $"{format.DisplayName} Decoder ({FormatRegistry.ProductName})", modulePath, WicGuids.CATID_WICBitmapDecoders);
        foreach (var pixelFormat in format.DecoderPixelFormats)
        {
            entries.Add(new RegistryEntry($@"CLSID\{clsid}\Formats\{Braces(PixelFormatMap.ToWic(pixelFormat))}", null, RegistryValueType.KeyOnly, null));
        }

        for (var i = 0; i < format.Patterns.Length; i++)
        {
            var pattern = format.Patterns[i];
            var key = $@"CLSID\{clsid}\Patterns\{i}";
            entries.Add(new RegistryEntry(key, "Position", RegistryValueType.DWord, pattern.Position));
            entries.Add(new RegistryEntry(key, "Length", RegistryValueType.DWord, pattern.Pattern.Length));
            entries.Add(new RegistryEntry(key, "Pattern", RegistryValueType.Binary, pattern.Pattern));
            entries.Add(new RegistryEntry(key, "Mask", RegistryValueType.Binary, pattern.Mask));
            if (pattern.EndOfStream)
            {
                entries.Add(new RegistryEntry(key, "EndOfStream", RegistryValueType.DWord, 1));
            }
        }

        return entries;
    }

    /// <summary>Returns the registry values of the encoder of a format.</summary>
    /// <param name="format">The format.</param>
    /// <param name="modulePath">The path of the codec DLL.</param>
    /// <returns>The registry values.</returns>
    public static List<RegistryEntry> GetEncoderEntries(FormatDescriptor format, string modulePath)
    {
        var entries = new List<RegistryEntry>();
        var clsid = Braces(format.EncoderClsid);
        AddCodec(entries, format, clsid, $"{format.DisplayName} Encoder ({FormatRegistry.ProductName})", modulePath, WicGuids.CATID_WICBitmapEncoders);
        foreach (var pixelFormat in format.EncoderPixelFormats)
        {
            entries.Add(new RegistryEntry($@"CLSID\{clsid}\Formats\{Braces(PixelFormatMap.ToWic(pixelFormat))}", null, RegistryValueType.KeyOnly, null));
        }

        return entries;
    }

    /// <summary>
    /// Returns the keys under which Explorer looks for the thumbnail provider of the files of a format. Their default
    /// value is <see cref="PhotoThumbnailProvider"/>, which renders thumbnails through WIC.
    /// </summary>
    /// <remarks>
    /// Windows, or another application, may already own such a key. A registration only writes a key that does not
    /// exist, marks it with the value <see cref="ShellOwnerValue"/>, and only ever removes keys that carry the mark.
    /// </remarks>
    /// <param name="format">The format.</param>
    /// <returns>The keys, relative to <c>Software\Classes</c>; none when the format takes no part in the shell.</returns>
    public static List<string> GetShellHandlerKeys(FormatDescriptor format)
    {
        var keys = new List<string>();
        if (format.ShellIntegration)
        {
            foreach (var extension in format.FileExtensions)
            {
                keys.Add($@"{extension}\ShellEx\{ThumbnailProviderSlot}");
                keys.Add($@"SystemFileAssociations\{extension}\ShellEx\{ThumbnailProviderSlot}");
            }
        }

        return keys;
    }

    /// <summary>Returns the keys the registration of the codecs of a format owns entirely; unregistering deletes them.</summary>
    /// <param name="format">The format.</param>
    /// <returns>The keys, relative to <c>Software\Classes</c>.</returns>
    public static string[] GetOwnedKeys(FormatDescriptor format) =>
    [
        $@"CLSID\{Braces(format.DecoderClsid)}",
        $@"CLSID\{Braces(format.EncoderClsid)}",
        $@"CLSID\{Braces(WicGuids.CATID_WICBitmapDecoders)}\Instance\{Braces(format.DecoderClsid)}",
        $@"CLSID\{Braces(WicGuids.CATID_WICBitmapEncoders)}\Instance\{Braces(format.EncoderClsid)}",
    ];

    private static void AddCodec(List<RegistryEntry> entries, FormatDescriptor format, string clsid, string friendlyName, string modulePath, Guid category)
    {
        var key = $@"CLSID\{clsid}";
        entries.Add(new RegistryEntry(key, null, RegistryValueType.String, friendlyName));
        entries.Add(new RegistryEntry(key, "Author", RegistryValueType.String, FormatRegistry.Author));
        entries.Add(new RegistryEntry(key, "Description", RegistryValueType.String, friendlyName));
        entries.Add(new RegistryEntry(key, "FriendlyName", RegistryValueType.String, friendlyName));
        entries.Add(new RegistryEntry(key, "ContainerFormat", RegistryValueType.String, Braces(format.ContainerFormat)));
        // WIC reads the vendor from the value "Vendor"; IWICComponentInfo::GetVendorGUID only names the method
        entries.Add(new RegistryEntry(key, "Vendor", RegistryValueType.String, Braces(FormatRegistry.VendorGuid)));
        entries.Add(new RegistryEntry(key, "FileExtensions", RegistryValueType.String, string.Join(',', format.FileExtensions)));
        entries.Add(new RegistryEntry(key, "MimeTypes", RegistryValueType.String, string.Join(',', format.MimeTypes)));
        entries.Add(new RegistryEntry(key, "Version", RegistryValueType.String, BuildVersion.Codec));
        entries.Add(new RegistryEntry(key, "SpecVersion", RegistryValueType.String, SpecVersion));
        entries.Add(new RegistryEntry(key, "ColorManagementVersion", RegistryValueType.String, SpecVersion));
        entries.Add(new RegistryEntry(key, "SupportAnimation", RegistryValueType.DWord, format.SupportsAnimation ? 1 : 0));
        entries.Add(new RegistryEntry(key, "SupportChromakey", RegistryValueType.DWord, format.DecodePixels.HasFlag(PixelCapabilities.Alpha) ? 1 : 0));
        entries.Add(new RegistryEntry(key, "SupportLossless", RegistryValueType.DWord, format.SupportsLossless ? 1 : 0));
        entries.Add(new RegistryEntry(key, "SupportMultiframe", RegistryValueType.DWord, format.SupportsMultiframe ? 1 : 0));
        entries.Add(new RegistryEntry($@"{key}\InprocServer32", null, RegistryValueType.String, modulePath));
        entries.Add(new RegistryEntry($@"{key}\InprocServer32", "ThreadingModel", RegistryValueType.String, "Both"));

        var instance = $@"CLSID\{Braces(category)}\Instance\{clsid}";
        entries.Add(new RegistryEntry(instance, "CLSID", RegistryValueType.String, clsid));
        entries.Add(new RegistryEntry(instance, "FriendlyName", RegistryValueType.String, friendlyName));
    }
}
