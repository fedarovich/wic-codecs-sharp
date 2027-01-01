using System.Diagnostics;
using System.Globalization;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// Runs the benchmarks. Examples:
/// <code>
/// dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter *Decode*
/// dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter * --job short
/// </code>
/// <c>--job</c> replaces the job below by one of BenchmarkDotNet: <c>dry</c>, <c>short</c> (three warmup and three measured
/// iterations), <c>medium</c>, <c>long</c> or <c>default</c>.
/// Set <c>WICCODECSSHARP_NATIVE_DLL</c> to the path of a published codec DLL to measure the native AOT build instead of
/// the JIT-compiled one, and <c>WICCODECSSHARP_BENCH_AFFINITY</c> to a hexadecimal mask of the logical processors to run on.
/// </summary>
public static class Program
{
    /// <summary>The entry point.</summary>
    /// <param name="args">The arguments of BenchmarkDotNet.</param>
    /// <returns>0 when the benchmarks ran.</returns>
    public static int Main(string[] args)
    {
        // Encoding a 16-megapixel image takes seconds with some formats: a few iterations are enough to compare.
        // The benchmarks run in this process: BenchmarkDotNet 0.15 cannot generate its child project for .NET 11 yet,
        // and an operation here takes milliseconds, not nanoseconds, so the isolation of a child process matters little.
        // The slowest encoders need more than half a minute for 16 megapixels, and the in-process toolchain gives a
        // benchmark, with all its iterations, five minutes by default.
        RestrictProcessors();
        var toolchain = new InProcessEmitToolchain(TimeSpan.FromHours(2), logOutput: true);
        var job = TakeJob(ref args) ?? Job.Default.WithWarmupCount(2).WithIterationCount(6).WithLaunchCount(1);
        // A case names its format, size and way of writing ("Jpeg2000 4096 lossless"): the summary shortens a parameter
        // of more than 20 characters by default, and two sizes would get the same name.
        // One summary for all classes, in which each class keeps its own baselines (see ClassOrderer).
        var config = DefaultConfig.Instance.AddJob(job.WithToolchain(toolchain)).AddColumn(new FileSizeColumn())
            .WithSummaryStyle(SummaryStyle.Default.WithMaxParameterColumnWidth(40))
            .WithOrderer(new ClassOrderer())
            .WithOptions(ConfigOptions.JoinSummary);
        var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        return summaries.Any() ? 0 : 1;
    }

    // WICCODECSSHARP_BENCH_AFFINITY keeps the benchmarks to some logical processors: a hexadecimal mask, "5555" for
    // the first of each core of eight cores with two threads each. Windows at times runs the worker threads of a codec
    // on the second logical processor of the core that runs the calling thread, and a codec that works on several
    // threads then takes up to 40 percent longer, in one run and not in the next. With one logical processor per core
    // that cannot happen.
    private static void RestrictProcessors()
    {
        var mask = Environment.GetEnvironmentVariable("WICCODECSSHARP_BENCH_AFFINITY");
        if (!string.IsNullOrWhiteSpace(mask))
        {
            using var process = Process.GetCurrentProcess();
            process.ProcessorAffinity = (nint)long.Parse(mask.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
    }

    // Reads "--job <name>" and removes it from the arguments: BenchmarkDotNet would add its job to the one of this
    // program, with a toolchain that does not work here.
    private static Job? TakeJob(ref string[] args)
    {
        var index = Array.FindIndex(args, arg => arg is "--job" or "-j");
        if (index < 0)
        {
            return null;
        }

        var name = index + 1 < args.Length ? args[index + 1] : "";
        args = [.. args[..index], .. args[Math.Min(index + 2, args.Length)..]];
        return name.ToUpperInvariant() switch
        {
            "DRY" => Job.Dry,
            "SHORT" => Job.ShortRun,
            "MEDIUM" => Job.MediumRun,
            "LONG" => Job.LongRun,
            "DEFAULT" => Job.Default,
            _ => throw new ArgumentException($"Unknown job '{name}'. Use dry, short, medium, long or default."),
        };
    }
}
