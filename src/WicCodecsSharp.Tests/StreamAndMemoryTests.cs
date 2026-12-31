using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>The stream the codecs work on, and what the codecs keep off the managed heap.</summary>
public class StreamAndMemoryTests
{
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    public async Task Buffered_stream_behaves_like_a_memory_stream(int seed)
    {
        // Random reads, writes and seeks, mirrored on a MemoryStream; the buffer is small so every path is taken
        var random = new Random(seed);
        var pointer = ComRuntime.CreateMemoryStream([]);
        try
        {
            using var model = new MemoryStream();
            using var stream = new BufferedComStream(pointer, 64, fromStart: false);
            var mismatch = string.Empty;
            for (var step = 0; step < 4000 && mismatch.Length == 0; step++)
            {
                switch (random.Next(10))
                {
                    case < 4:
                        var written = new byte[random.Next(1, random.Next(4) == 0 ? 200 : 20)];
                        random.NextBytes(written);
                        stream.Write(written);
                        model.Write(written);
                        break;

                    case < 7:
                        var expected = new byte[random.Next(1, random.Next(4) == 0 ? 200 : 20)];
                        var actual = new byte[expected.Length];
                        var expectedCount = model.ReadAtLeast(expected, expected.Length, throwOnEndOfStream: false);
                        var actualCount = stream.ReadAtLeast(actual, actual.Length, throwOnEndOfStream: false);
                        if (expectedCount != actualCount || !expected.AsSpan().SequenceEqual(actual))
                        {
                            mismatch = $"read of {expected.Length} bytes at step {step}";
                        }

                        break;

                    case < 9:
                        var target = random.Next(0, (int)model.Length + 10);
                        stream.Position = target;
                        model.Position = target;
                        break;

                    default:
                        if (random.Next(8) == 0)
                        {
                            var length = random.Next(0, (int)model.Length + 50);
                            stream.SetLength(length);
                            model.SetLength(length);
                            stream.Position = model.Position;
                        }
                        else
                        {
                            stream.Flush();
                        }

                        break;
                }

                if (mismatch.Length == 0 && (stream.Position != model.Position || stream.Length != model.Length))
                {
                    mismatch = $"position {stream.Position}/{model.Position} or length {stream.Length}/{model.Length} at step {step}";
                }
            }

            stream.Flush();
            var content = TestEncoder.ReadStream(pointer);

            await Assert.That(mismatch).IsEqualTo(string.Empty);
            await Assert.That(content.AsSpan().SequenceEqual(model.ToArray())).IsTrue();
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    [Test]
    public async Task Buffered_stream_starts_where_asked_and_follows_a_host_that_moves_its_stream()
    {
        var data = new byte[1000];
        new Random(7).NextBytes(data);
        var pointer = ComRuntime.CreateMemoryStream(data);
        try
        {
            using var host = new ComStream(pointer);
            host.Position = 300;
            using var fromCurrent = new BufferedComStream(pointer, 128, fromStart: false);
            using var fromStart = new BufferedComStream(pointer, 128, fromStart: true);
            var first = new byte[10];
            var second = new byte[10];
            var third = new byte[10];

            fromCurrent.ReadExactly(first);
            host.Position = 900;
            fromStart.ReadExactly(second);
            host.Position = 5;
            fromCurrent.Position = 640;
            fromCurrent.ReadExactly(third);

            await Assert.That(first.AsSpan().SequenceEqual(data.AsSpan(300, 10))).IsTrue();
            await Assert.That(second.AsSpan().SequenceEqual(data.AsSpan(0, 10))).IsTrue();
            await Assert.That(third.AsSpan().SequenceEqual(data.AsSpan(640, 10))).IsTrue();
            await Assert.That(fromCurrent.Length).IsEqualTo(1000L);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    [Test]
    [NotInParallel]
    public async Task Codecs_keep_the_pixels_and_their_buffers_off_the_managed_heap()
    {
        if (CodecHost.IsNative)
        {
            // The heap of a native AOT DLL is its own: it cannot be measured from the test process
            return;
        }

        const int Size = 1024;
        const long Budget = 256 * 1024;
        var format = Samples.Format("Jpeg");
        using var gradient = Samples.Gradient(Size, Size, alpha: false);
        var source = Samples.ToBuffer(gradient, PixelFormat.Rgb24);
        var data = Samples.Encode(format, gradient);
        var row = new WICRect { Width = Size, Height = 1 };

        void Decode()
        {
            using var decoder = TestDecoder.Open(format, data);
            using var frame = decoder.GetFrame(0);
            frame.Read(row, Size * 3);
        }

        // The first images fill the buffer pool of the library and the following ones reuse it. Other tests rent from
        // the same pool while this one runs, so the best of several attempts is what the codec needs.
        static long Measure(Func<long> action)
        {
            var best = long.MaxValue;
            for (var attempt = 0; attempt < 25 && best >= Budget; attempt++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                var excluded = action();
                best = Math.Min(best, GC.GetAllocatedBytesForCurrentThread() - before - excluded);
                Thread.Sleep(attempt * 4);
            }

            return best;
        }

        var decodeBytes = Measure(() =>
        {
            Decode();
            return 0;
        });
        var encodeBytes = Measure(() => TestEncoder.Encode(format, new SourceFrame(source)).Length);

        // The image is 3 MB of pixels: a decode or an encode allocates a small fraction of that
        await Assert.That(decodeBytes).IsLessThan(Budget);
        await Assert.That(encodeBytes).IsLessThan(Budget);
    }
}
