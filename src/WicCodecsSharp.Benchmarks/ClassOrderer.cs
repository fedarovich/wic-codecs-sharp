using System.Collections.Immutable;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Order;
using BenchmarkDotNet.Reports;

namespace WicCodecsSharp.Benchmarks;

/// <summary>
/// Keeps the benchmarks of a class together in the summary all classes share. BenchmarkDotNet compares a benchmark
/// with the baseline of its group, and forms the groups from the parameters and the job alone: the encode and the
/// decode benchmarks have the same cases, so without this the columns "Ratio" and "Alloc Ratio" would divide the time
/// of an encode by the time of a decode. Within a class the order and the groups are those of BenchmarkDotNet.
/// </summary>
internal sealed class ClassOrderer : IOrderer
{
    private readonly IOrderer _inner = new DefaultOrderer();

    /// <inheritdoc />
    public bool SeparateLogicalGroups => _inner.SeparateLogicalGroups;

    /// <inheritdoc />
    public IEnumerable<BenchmarkDotNet.Running.BenchmarkCase> GetExecutionOrder(ImmutableArray<BenchmarkDotNet.Running.BenchmarkCase> benchmarksCase, IEnumerable<BenchmarkLogicalGroupRule>? order = null) =>
        _inner.GetExecutionOrder(benchmarksCase, order);

    /// <inheritdoc />
    public IEnumerable<BenchmarkDotNet.Running.BenchmarkCase> GetSummaryOrder(ImmutableArray<BenchmarkDotNet.Running.BenchmarkCase> benchmarksCases, Summary summary) =>
        benchmarksCases.GroupBy(b => b.Descriptor.Type).SelectMany(g => _inner.GetSummaryOrder([.. g], summary));

    /// <inheritdoc />
    public string? GetHighlightGroupKey(BenchmarkDotNet.Running.BenchmarkCase benchmarkCase) => _inner.GetHighlightGroupKey(benchmarkCase);

    /// <inheritdoc />
    public string? GetLogicalGroupKey(ImmutableArray<BenchmarkDotNet.Running.BenchmarkCase> allBenchmarksCases, BenchmarkDotNet.Running.BenchmarkCase benchmarkCase)
    {
        // The key the class would have in a summary of its own, after the name of the class
        var type = benchmarkCase.Descriptor.Type;
        return $"{type.Name}-{_inner.GetLogicalGroupKey([.. allBenchmarksCases.Where(b => b.Descriptor.Type == type)], benchmarkCase)}";
    }

    /// <inheritdoc />
    public IEnumerable<IGrouping<string, BenchmarkDotNet.Running.BenchmarkCase>> GetLogicalGroupOrder(IEnumerable<IGrouping<string, BenchmarkDotNet.Running.BenchmarkCase>> logicalGroups, IEnumerable<BenchmarkLogicalGroupRule>? order = null) =>
        _inner.GetLogicalGroupOrder(logicalGroups, order);
}
