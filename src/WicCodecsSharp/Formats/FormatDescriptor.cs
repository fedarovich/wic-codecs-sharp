using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;

namespace WicCodecsSharp.Formats;

/// <summary>How a decoder reads the images of a file.</summary>
internal enum DecodeModel
{
    /// <summary>A still image or an animation, read frame by frame with a sequential reader.</summary>
    Sequential,

    /// <summary>Pages, representations or texture surfaces, read one entry at a time.</summary>
    Collection,

    /// <summary>A file the library only reads whole (animated cursors, raw photos).</summary>
    Whole,
}

/// <summary>How an encoder writes the frames it is given.</summary>
internal enum EncodeModel
{
    /// <summary>One image per file.</summary>
    Single,

    /// <summary>An animation whose frames are written as they arrive.</summary>
    AnimationStreamed,

    /// <summary>An animation whose frame count precedes its data: the frames are held until the encoder commits.</summary>
    AnimationBuffered,

    /// <summary>Pages, representations or texture surfaces.</summary>
    Collection,
}

/// <summary>Describes one image format: its COM classes, how WIC recognizes it and what its codecs can do.</summary>
internal sealed class FormatDescriptor
{
    private IReadOnlyList<OptionDefinition>? _options;
    private PixelFormat[]? _encoderPixelFormats;
    private PixelFormat[]? _decoderPixelFormats;

    /// <summary>Gets the identifier of the format: the name of its <see cref="ImageFormat"/> member.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the format of the imaging library.</summary>
    public required ImageFormat Format { get; init; }

    /// <summary>Gets the name shown to users, for example "JPEG XL".</summary>
    public required string DisplayName { get; init; }

    /// <summary>Gets the WIC container format GUID.</summary>
    public required Guid ContainerFormat { get; init; }

    /// <summary>Gets the CLSID of the decoder.</summary>
    public Guid DecoderClsid => FormatRegistry.MakeGuid(FormatRegistry.GuidKind.Decoder, Format);

    /// <summary>Gets the CLSID of the encoder.</summary>
    public Guid EncoderClsid => FormatRegistry.MakeGuid(FormatRegistry.GuidKind.Encoder, Format);

    /// <summary>Gets a value indicating whether Windows ships its own codec for the format (the installer leaves such formats unselected).</summary>
    public bool InboxOverlap { get; init; }

    /// <summary>Gets how the decoder reads the file.</summary>
    public DecodeModel DecodeModel { get; init; }

    /// <summary>Gets how the encoder writes the file.</summary>
    public EncodeModel EncodeModel { get; init; }

    /// <summary>Gets the kind of collection of a format whose files hold pages, representations or texture surfaces.</summary>
    public ImageCollectionKind CollectionKind { get; init; }

    /// <summary>Gets the pixels the decoder can produce.</summary>
    public required PixelCapabilities DecodePixels { get; init; }

    /// <summary>Gets the pixels the encoder accepts.</summary>
    public required PixelCapabilities EncodePixels { get; init; }

    /// <summary>Gets a value indicating whether the format stores animations.</summary>
    public bool SupportsAnimation { get; init; }

    /// <summary>Gets a value indicating whether an animation of the format stores how many times it plays.</summary>
    public bool SupportsLoopCount => SupportsAnimation && Format != ImageFormat.Ani;

    /// <summary>Gets a value indicating whether the images of the format are cursors, which have a hotspot.</summary>
    public bool SupportsHotspot => Format is ImageFormat.Cur or ImageFormat.Ani;

    /// <summary>
    /// Gets a value indicating whether Explorer thumbnails are registered for the files of the format: not for formats
    /// Windows decodes itself, and not for animated cursors, which Explorer shows with their own image.
    /// </summary>
    public bool ShellIntegration => !InboxOverlap && Format != ImageFormat.Ani;

    /// <summary>Gets a value indicating whether a file can hold several images.</summary>
    public bool SupportsMultiframe { get; init; }

    /// <summary>Gets a value indicating whether the format has a lossless mode.</summary>
    public bool SupportsLossless { get; init; }

    /// <summary>
    /// Gets a value indicating whether a file written with the default options is about as large as its pixels. The
    /// encoder then knows how much it is going to write and gives the stream of the host that size at once.
    /// </summary>
    public bool StoresPixelsUncompressed { get; init; }

    /// <summary>Gets a value indicating whether the decoder can decode at a reduced size.</summary>
    public bool SupportsScaledDecode { get; init; }

    /// <summary>
    /// Gets a value indicating whether the reduced size comes from decoding the file at once, not from a reader of
    /// frames, and only for some files: the size a file reduces to is known once it is decoded.
    /// </summary>
    public bool ScalesOnlyWhenLoaded { get; init; }

    /// <summary>Gets the signatures WIC matches to pick the decoder.</summary>
    public required SignaturePattern[] Patterns { get; init; }

    /// <summary>Gets the function that builds the encoder of the library from encoder options.</summary>
    public required Func<OptionSource, ImageEncoder> EncoderFactory { get; init; }

    /// <summary>Gets the file extensions of the format, with their leading dot, the preferred one first.</summary>
    public IReadOnlyList<string> FileExtensions => ImageFormatInfo.Get(Format).FileExtensions;

    /// <summary>Gets the media types of the format, the preferred one first.</summary>
    public IReadOnlyList<string> MimeTypes => ImageFormatInfo.Get(Format).MimeTypes;

    /// <summary>Gets the pixel formats the encoder accepts, the preferred one first.</summary>
    public PixelFormat[] EncoderPixelFormats => _encoderPixelFormats ??= PixelFormatMap.Enumerate(EncodePixels);

    /// <summary>Gets the pixel formats the decoder can produce.</summary>
    public PixelFormat[] DecoderPixelFormats => _decoderPixelFormats ??= PixelFormatMap.Enumerate(DecodePixels);

    /// <summary>Gets the options of the frame encoder, with their defaults.</summary>
    public IReadOnlyList<OptionDefinition> EncoderOptions
    {
        get
        {
            if (_options is null)
            {
                var collector = new OptionCollector();
                EncoderFactory(collector);
                if (SupportsAnimation)
                {
                    AnimationOptions.Read(collector, SupportsLoopCount);
                }

                if (SupportsHotspot)
                {
                    HotspotOptions.Read(collector);
                }

                _options = collector.Options;
            }

            return _options;
        }
    }

    /// <inheritdoc />
    public override string ToString() => Key;
}

/// <summary>The options of the frames of an animation, common to every format that stores one.</summary>
/// <param name="DurationMilliseconds">The time the frame is shown.</param>
/// <param name="TotalPlays">The number of times the animation plays; 0 = forever. Read from the first frame.</param>
internal readonly record struct AnimationOptions(uint DurationMilliseconds, uint TotalPlays)
{
    /// <summary>Reads the animation options of a frame.</summary>
    /// <param name="o">The options of the frame.</param>
    /// <param name="loopCount">Whether the format stores the number of plays; an animated cursor always loops.</param>
    /// <returns>The animation options.</returns>
    public static AnimationOptions Read(OptionSource o, bool loopCount) => new(
        o.UInt32("FrameDuration", 100, "Time the frame is shown in an animation, in milliseconds."),
        loopCount ? o.UInt32("TotalPlays", 0, "Number of times an animation plays, read from the first frame; 0 = forever.") : 0);
}

/// <summary>The options of the frames of a cursor.</summary>
/// <param name="X">The horizontal position of the hotspot, in pixels from the left.</param>
/// <param name="Y">The vertical position of the hotspot, in pixels from the top.</param>
internal readonly record struct HotspotOptions(int X, int Y)
{
    /// <summary>Reads the hotspot of a frame.</summary>
    /// <param name="o">The options of the frame.</param>
    /// <returns>The hotspot.</returns>
    public static HotspotOptions Read(OptionSource o) => new(
        o.Int32("HotspotX", 0, "Horizontal position of the hotspot of a cursor, in pixels from the left."),
        o.Int32("HotspotY", 0, "Vertical position of the hotspot of a cursor, in pixels from the top."));
}
