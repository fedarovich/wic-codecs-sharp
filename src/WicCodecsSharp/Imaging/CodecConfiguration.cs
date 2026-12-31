using Meziantou.Framework.Imaging;
using WicCodecsSharp.Diagnostics;

namespace WicCodecsSharp.Imaging;

/// <summary>The configuration of the imaging library shared by every codec object of the process.</summary>
internal static class CodecConfiguration
{
    private const long RetainedPoolBytes = 16L * 1024 * 1024;

    private static readonly TimeSpan IdleTrimDelay = TimeSpan.FromSeconds(10);

    private static readonly Timer s_trimTimer = new(static _ => TrimWhenIdle(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    private static int s_liveObjects;

    /// <summary>Gets the configuration of decoders and encoders.</summary>
    public static ImageConfiguration Default { get; } = Create();

    /// <summary>Counts a codec object that holds resources of the library.</summary>
    public static void AddObject() => Interlocked.Increment(ref s_liveObjects);

    /// <summary>
    /// Counts the release of a codec object. Some time after the last one went away, the buffers the library pooled are
    /// given back, so an idle host process does not keep the working memory of the last image it opened. Not at once:
    /// a host that opens one image after another (a folder of thumbnails) reuses the buffers.
    /// </summary>
    public static void RemoveObject()
    {
        if (Interlocked.Decrement(ref s_liveObjects) == 0)
        {
            try
            {
                s_trimTimer.Change(IdleTrimDelay, Timeout.InfiniteTimeSpan);
            }
            catch (ObjectDisposedException)
            {
                // The process is shutting down
            }
        }
    }

    private static void TrimWhenIdle()
    {
        if (Volatile.Read(ref s_liveObjects) == 0)
        {
            ImageBufferPool.Trim();
        }
    }

    private static ImageConfiguration Create()
    {
        // The codecs live in other people's processes: keep little memory between images
        ImageBufferPool.MaxRetainedBytes = RetainedPoolBytes;

        // Large images must decode, but an input must not be able to ask for more memory than the machine has. The frame
        // buffers of the codecs are native memory and are not counted by these limits: they bound the working memory of
        // the library.
        var defaults = ImageResourceLimits.Default;
        var physical = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        var budget = physical > 0 ? physical / 2 : defaults.MaxLiveAllocationBytes;
        CodecEventSource.Log.Configured(CodecSettings.Threads);
        return new ImageConfiguration
        {
            // The formats that split their work give the same pixels and the same bytes whatever the number of threads.
            // The streams of the caller are only used on the thread that called the codec
            MaxDegreeOfParallelism = CodecSettings.Threads,

            // What browsers and the reference decoders accept, a system codec accepts
            DecodingStrictness = DecodingStrictness.Lenient,
            Limits = new ImageResourceLimits
            {
                MaxLiveAllocationBytes = Math.Max(defaults.MaxLiveAllocationBytes, budget),
                MaxEncodedBytes = Math.Max(defaults.MaxEncodedBytes, budget),
                MaxFramePixels = Math.Max(defaults.MaxFramePixels, budget / 4),
                MaxTotalPixels = Math.Max(defaults.MaxTotalPixels, budget),
            },
        };
    }
}
