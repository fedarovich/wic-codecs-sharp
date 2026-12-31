using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// Runs the benchmarks. Examples:
/// <code>
/// dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter *Decode*
/// dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter *Encode* --anyCategories Png Jpeg
/// </code>
/// Set <c>WICCODECSSHARP_NATIVE_DLL</c> to the path of a published codec DLL to measure the native AOT build instead of
/// the JIT-compiled one.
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
        var job = Job.Default.WithWarmupCount(2).WithIterationCount(6).WithLaunchCount(1).WithToolchain(InProcessEmitToolchain.Instance);
        var config = DefaultConfig.Instance.AddJob(job).WithOptions(ConfigOptions.JoinSummary);
        var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        return summaries.Any() ? 0 : 1;
    }
}
