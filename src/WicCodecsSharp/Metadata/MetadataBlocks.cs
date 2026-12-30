using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging.Metadata;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Metadata;

/// <summary>
/// Turns the metadata blobs of the imaging library into WIC metadata readers, so that WIC callers query them the usual
/// way: <c>/ifd/...</c> for EXIF (with <c>/ifd/exif/...</c> and <c>/ifd/gps/...</c> below it) and <c>/xmp/...</c> for XMP.
/// </summary>
internal static unsafe class MetadataBlocks
{
    private const uint PersistOptionLittleEndian = 0;
    private const uint PersistOptionBigEndian = 1;

    /// <summary>Gets a value indicating whether an image has metadata WIC readers exist for.</summary>
    /// <param name="metadata">The metadata of a frame.</param>
    /// <returns><see langword="true"/> when the frame has an EXIF or an XMP block.</returns>
    public static bool HasBlocks(ImageMetadata? metadata) => metadata is { ExifProfile: not null } or { XmpProfile: not null };

    /// <summary>Creates the WIC metadata readers of the metadata of a frame.</summary>
    /// <param name="metadata">The metadata of the frame.</param>
    /// <returns>Owned IWICMetadataReader pointers. A block WIC cannot read is left out: metadata never fails a decode.</returns>
    public static nint[] CreateReaders(ImageMetadata? metadata)
    {
        if (!HasBlocks(metadata))
        {
            return [];
        }

        var readers = new List<nint>(2);
        var factory = ComRuntime.CreateFactory();
        try
        {
            if (metadata!.ExifProfile is { } exif)
            {
                Add(readers, () => CreateIfdReader(factory, exif.Data.Span));
            }

            if (metadata.XmpProfile is { } xmp)
            {
                Add(readers, () => CreateReader(factory, WicGuids.MetadataFormatXmp, xmp.Data.Span, 0, PersistOptionLittleEndian));
            }
        }
        finally
        {
            ComRuntime.Release(factory);
        }

        return [.. readers];
    }

    /// <summary>Releases readers created by <see cref="CreateReaders"/>.</summary>
    /// <param name="readers">The readers.</param>
    public static void Release(nint[]? readers)
    {
        if (readers is null)
        {
            return;
        }

        foreach (var reader in readers)
        {
            Marshal.Release(reader);
        }
    }

    private static void Add(List<nint> readers, Func<nint> create)
    {
        try
        {
            var reader = create();
            if (reader != 0)
            {
                readers.Add(reader);
            }
        }
        catch (Exception e)
        {
            CodecEventSource.Log.Failure(ErrorMapper.ToHResult(e), e.GetType().Name, "A metadata block was skipped: " + e.Message);
        }
    }

    // The EXIF blob is a TIFF structure: a header that gives the byte order and the offset of the first directory, whose
    // offsets count from the start of the blob. The IFD reader of WIC wants the stream positioned on the directory.
    private static nint CreateIfdReader(IWICComponentFactory factory, ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8)
        {
            return 0;
        }

        bool littleEndian;
        if (tiff[0] == (byte)'I' && tiff[1] == (byte)'I')
        {
            littleEndian = true;
        }
        else if (tiff[0] == (byte)'M' && tiff[1] == (byte)'M')
        {
            littleEndian = false;
        }
        else
        {
            return 0;
        }

        var offset = littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(tiff[4..]) : BinaryPrimitives.ReadUInt32BigEndian(tiff[4..]);
        if (offset < 8 || offset > tiff.Length - 2)
        {
            return 0;
        }

        return CreateReader(factory, WicGuids.MetadataFormatIfd, tiff, offset, littleEndian ? PersistOptionLittleEndian : PersistOptionBigEndian);
    }

    private static nint CreateReader(IWICComponentFactory factory, Guid metadataFormat, ReadOnlySpan<byte> data, uint position, uint options)
    {
        var stream = ComRuntime.CreateMemoryStream(data);
        try
        {
            if (position != 0)
            {
                var wrapper = ComRuntime.Wrap<IStream>(stream);
                try
                {
                    ulong newPosition;
                    WicException.ThrowIfFailed(wrapper.Seek(position, 0, &newPosition));
                }
                finally
                {
                    ComRuntime.Release(wrapper);
                }
            }

            nint reader;
            factory.CreateMetadataReader(&metadataFormat, null, options, stream, &reader);
            return reader;
        }
        finally
        {
            Marshal.Release(stream);
        }
    }
}
