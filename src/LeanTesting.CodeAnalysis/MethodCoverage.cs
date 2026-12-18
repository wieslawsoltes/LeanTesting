namespace LeanTesting.CodeAnalysis;

/// <summary>A method and the laws that cover it.</summary>
/// <param name="Method">The method.</param>
/// <param name="Laws">Theorems whose anchors cover it (empty when uncovered).</param>
public sealed record CoveredMethod(MethodInfo Method, IReadOnlyList<string> Laws)
{
    /// <summary>Whether at least one law covers the method.</summary>
    public bool IsCovered => Laws.Count > 0;
}

/// <summary>Coverage of one file's non-trivial methods.</summary>
/// <param name="Path">Project-relative path.</param>
/// <param name="Lines">Line count.</param>
/// <param name="Methods">Methods with at least <see cref="CoverageRule.MinDecisions"/> decision points.</param>
public sealed record FileCoverage(string Path, int Lines, IReadOnlyList<CoveredMethod> Methods)
{
    /// <summary>Number of non-trivial methods.</summary>
    public int Total => Methods.Count;

    /// <summary>Number of covered methods.</summary>
    public int Covered => Methods.Count(m => m.IsCovered);

    /// <summary>Methods without a covering law.</summary>
    public IEnumerable<MethodInfo> Uncovered => Methods.Where(m => !m.IsCovered).Select(m => m.Method);

    /// <summary>Whether every non-trivial method is covered.</summary>
    public bool IsComplete => Covered == Total;
}

/// <summary>Totals over a coverage result.</summary>
/// <param name="Methods">Non-trivial methods.</param>
/// <param name="Covered">Covered methods.</param>
/// <param name="FilesWithMethods">Files with at least one non-trivial method.</param>
/// <param name="CompleteFiles">Files whose non-trivial methods are all covered.</param>
public sealed record CoverageSummary(int Methods, int Covered, int FilesWithMethods, int CompleteFiles)
{
    /// <summary>Covered percentage, rounded down (100 when there are no methods).</summary>
    public int Percent => Methods == 0 ? 100 : 100 * Covered / Methods;

    /// <summary>Covered fraction in [0, 1] (1 when there are no methods).</summary>
    public double Rate => Methods == 0 ? 1.0 : (double)Covered / Methods;
}

/// <summary>Computes which methods are covered by tightly anchored implementation laws.</summary>
public static class MethodCoverage
{
    /// <summary>Applies <paramref name="rule"/> to an inventory and a set of laws.</summary>
    public static IReadOnlyList<FileCoverage> Compute(IEnumerable<SourceFileInfo> files, IEnumerable<Law> laws, CoverageRule rule)
    {
        var kinds = new HashSet<string>(rule.Kinds, StringComparer.Ordinal);
        var byFile = laws.Where(l => kinds.Contains(l.Kind) && l.Range is not null)
            .GroupBy(l => l.SourceFile, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var result = new List<FileCoverage>();
        foreach (var file in files)
        {
            byFile.TryGetValue(file.Path, out var fileLaws);
            var methods = file.Methods.Where(m => m.Decisions >= rule.MinDecisions)
                .Select(m => new CoveredMethod(m, (fileLaws ?? new List<Law>())
                    .Where(l => rule.Covers(l.Range!.Value.Start, l.Range.Value.End, m.Start, m.End))
                    .Select(l => l.Theorem).Distinct().ToList()))
                .ToList();
            result.Add(new FileCoverage(file.Path, file.Lines, methods));
        }

        return result;
    }

    /// <summary>Computes coverage for a configured project from its committed inventory and laws manifest.</summary>
    public static IReadOnlyList<FileCoverage> Compute(LeanTestingConfig config)
        => Compute(MethodInventory.Read(config.Resolve(config.Inventory)), LawManifest.Load(config), config.Coverage);

    /// <summary>Totals of a coverage result.</summary>
    public static CoverageSummary Summarise(IReadOnlyList<FileCoverage> coverage)
        => new(
            coverage.Sum(c => c.Total),
            coverage.Sum(c => c.Covered),
            coverage.Count(c => c.Total > 0),
            coverage.Count(c => c.Total > 0 && c.IsComplete));
}
