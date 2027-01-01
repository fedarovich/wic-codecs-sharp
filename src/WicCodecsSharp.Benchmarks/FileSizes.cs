using System.Collections.Concurrent;
using System.Globalization;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Reports;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// The sizes of the files the encode benchmarks wrote and the decode benchmarks of every format read. A benchmark
/// stores the size of its file when it is done, and the column <see cref="FileSizeColumn"/> shows it next to the time:
/// the benchmarks run in this process, so the summary can read what they stored.
/// </summary>
internal static class FileSizes
{
    private static readonly ConcurrentDictionary<(string Type, string Method, string Parameters), long> s_sizes = new();

    /// <summary>Stores the size of the file a benchmark wrote or read.</summary>
    /// <param name="benchmark">The benchmark class. BenchmarkDotNet runs a subclass it generates, so the class names itself.</param>
    /// <param name="method">The name of the benchmark method.</param>
    /// <param name="size">The size in bytes; nothing is stored for 0, the size of a method that did not run.</param>
    /// <param name="parameters">The values of the parameters of the benchmark, in the order of their names.</param>
    public static void Record(Type benchmark, string method, long size, params object[] parameters)
    {
        if (size > 0)
        {
            s_sizes[(benchmark.Name, method, Join(parameters))] = size;
        }
    }

    /// <summary>Gets the size of the file a benchmark wrote.</summary>
    /// <param name="benchmark">The benchmark.</param>
    /// <param name="size">The size in bytes.</param>
    /// <returns><see langword="true"/> when the benchmark stored a size.</returns>
    public static bool TryGet(BenchmarkDotNet.Running.BenchmarkCase benchmark, out long size)
    {
        var parameters = benchmark.Parameters.Items.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Value);
        return s_sizes.TryGetValue((benchmark.Descriptor.Type.Name, benchmark.Descriptor.WorkloadMethod.Name, Join(parameters)), out size);
    }

    /// <summary>Formats a size with three significant digits, as the times of the summary are.</summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>The text, for example <c>1.23 MB</c>.</returns>
    public static string Format(long bytes)
    {
        if (bytes < 1000)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        // The next unit from 1000 on, so that a number never has four digits: 0.98 MB, not 1006 KB
        var (value, unit) = bytes < 1000 * 1024 ? (bytes / 1024d, "KB") : bytes < 1000L * 1024 * 1024 ? (bytes / (1024d * 1024), "MB") : (bytes / (1024d * 1024 * 1024), "GB");
        var format = value < 10 ? "0.00" : value < 100 ? "0.0" : "0";
        return string.Create(CultureInfo.InvariantCulture, $"{value.ToString(format, CultureInfo.InvariantCulture)} {unit}");
    }

    private static string Join(IEnumerable<object?> parameters) => string.Join('|', parameters.Select(p => Convert.ToString(p, CultureInfo.InvariantCulture)));
}

/// <summary>The column "File": the size of the file an encode benchmark wrote or a decode benchmark read.</summary>
internal sealed class FileSizeColumn : IColumn
{
    /// <inheritdoc />
    public string Id => nameof(FileSizeColumn);

    /// <inheritdoc />
    public string ColumnName => "File";

    /// <inheritdoc />
    public bool AlwaysShow => false;

    /// <inheritdoc />
    public ColumnCategory Category => ColumnCategory.Custom;

    /// <inheritdoc />
    public int PriorityInCategory => 0;

    /// <inheritdoc />
    public bool IsNumeric => true;

    /// <inheritdoc />
    public UnitType UnitType => UnitType.Dimensionless;

    /// <inheritdoc />
    public string Legend => "Size of the file written or read (1 KB = 1024 B)";

    /// <inheritdoc />
    public string GetValue(Summary summary, BenchmarkDotNet.Running.BenchmarkCase benchmarkCase) =>
        FileSizes.TryGet(benchmarkCase, out var size) ? FileSizes.Format(size) : "-";

    /// <inheritdoc />
    public string GetValue(Summary summary, BenchmarkDotNet.Running.BenchmarkCase benchmarkCase, SummaryStyle style) => GetValue(summary, benchmarkCase);

    /// <inheritdoc />
    public bool IsDefault(Summary summary, BenchmarkDotNet.Running.BenchmarkCase benchmarkCase) => false;

    /// <inheritdoc />
    public bool IsAvailable(Summary summary) => summary.BenchmarksCases.Any(c => FileSizes.TryGet(c, out _));
}
