using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LeanTesting.CodeAnalysis;

/// <summary>Committed coverage ratchet: minimum covered methods per file family, and families that must stay complete.</summary>
public sealed class CoverageBaseline
{
    /// <summary>Minimum covered-method count per family.</summary>
    public SortedDictionary<string, int> Minimum { get; } = new(StringComparer.Ordinal);

    /// <summary>Families whose non-trivial methods must all stay covered.</summary>
    public SortedSet<string> Complete { get; } = new(StringComparer.Ordinal);

    /// <summary>Reads a baseline file; a missing file is an empty baseline.</summary>
    public static CoverageBaseline Read(string path)
    {
        var baseline = new CoverageBaseline();
        if (!File.Exists(path))
        {
            return baseline;
        }

        var node = JsonNode.Parse(File.ReadAllText(path))!;
        if (node["minimum"] is JsonObject min)
        {
            foreach (var (k, v) in min)
            {
                baseline.Minimum[k] = v!.GetValue<int>();
            }
        }

        if (node["complete"] is JsonArray complete)
        {
            foreach (var f in complete)
            {
                baseline.Complete.Add(f!.GetValue<string>());
            }
        }

        return baseline;
    }

    /// <summary>
    /// Serialises with sorted keys and one-space indentation (byte-compatible with Python's
    /// <c>json.dumps(indent=1, sort_keys=True)</c>, so baselines diff cleanly across tools).
    /// </summary>
    public string ToJson()
    {
        var sb = new StringBuilder("{\n \"complete\": [");
        sb.Append(Complete.Count == 0 ? "]" : "\n" + string.Join(",\n", Complete.Select(c => "  " + Quote(c))) + "\n ]");
        sb.Append(",\n \"minimum\": {");
        sb.Append(Minimum.Count == 0 ? "}" : "\n" + string.Join(",\n", Minimum.Select(kv => $"  {Quote(kv.Key)}: {kv.Value}")) + "\n }");
        return sb.Append("\n}\n").ToString();
    }

    private static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}

/// <summary>Coverage aggregated over a file family (<c>X.cs</c> plus its split parts).</summary>
/// <param name="Family">Family key.</param>
/// <param name="Methods">Non-trivial methods.</param>
/// <param name="Covered">Covered methods.</param>
/// <param name="Uncovered">Uncovered methods.</param>
public sealed record FamilyCoverage(string Family, int Methods, int Covered, IReadOnlyList<MethodInfo> Uncovered);

/// <summary>Outcome of <see cref="CoverageGate.Check(LeanTestingConfig, bool)"/>.</summary>
/// <param name="Files">Per-file coverage.</param>
/// <param name="Summary">Totals.</param>
/// <param name="Errors">Gate violations (empty when the gate passes).</param>
public sealed record GateResult(IReadOnlyList<FileCoverage> Files, CoverageSummary Summary, IReadOnlyList<string> Errors)
{
    /// <summary>Whether the gate passed.</summary>
    public bool Passed => Errors.Count == 0;
}

/// <summary>
/// The method-coverage gate: the committed inventory must be fresh (file hashes match), no family
/// may fall below its baseline, and families listed as complete must stay at 100%.
/// </summary>
public static class CoverageGate
{
    /// <summary>The family key of a file under <paramref name="rule"/>.</summary>
    public static string FamilyOf(string path, CoverageRule rule) => Regex.Replace(path, rule.FamilyPattern, ".cs");

    /// <summary>Aggregates per-file coverage into families.</summary>
    public static IReadOnlyDictionary<string, FamilyCoverage> Families(IEnumerable<FileCoverage> files, CoverageRule rule)
        => files.GroupBy(f => FamilyOf(f.Path, rule), StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => new FamilyCoverage(g.Key, g.Sum(f => f.Total), g.Sum(f => f.Covered), g.SelectMany(f => f.Uncovered).ToList()),
                StringComparer.Ordinal);

    /// <summary>Files of the committed inventory whose content changed or disappeared.</summary>
    public static IReadOnlyList<string> StaleFiles(LeanTestingConfig config, IEnumerable<SourceFileInfo> inventory)
    {
        var errors = new List<string>();
        foreach (var file in inventory)
        {
            var path = config.Resolve(file.Path);
            if (!File.Exists(path))
            {
                errors.Add($"{file.Path}: in the inventory but missing (run: leantesting inventory)");
            }
            else if (MethodInventory.ContentHash(File.ReadAllBytes(path)) != file.Sha256)
            {
                errors.Add($"{file.Path}: inventory is stale (run: leantesting inventory)");
            }
        }

        return errors;
    }

    /// <summary>Runs the gate; with <paramref name="updateBaseline"/> the baseline is raised to the current state first.</summary>
    public static GateResult Check(LeanTestingConfig config, bool updateBaseline = false)
    {
        var inventory = MethodInventory.Read(config.Resolve(config.Inventory));
        var files = MethodCoverage.Compute(inventory, LawManifest.Load(config), config.Coverage);
        var errors = new List<string>(StaleFiles(config, inventory));
        var baselinePath = config.Resolve(config.CoverageBaseline);
        var baseline = CoverageBaseline.Read(baselinePath);
        var families = Families(files, config.Coverage);

        if (updateBaseline)
        {
            baseline.Minimum.Clear();
            foreach (var f in families.Values.Where(f => f.Covered > 0))
            {
                baseline.Minimum[f.Family] = f.Covered;
            }

            foreach (var f in families.Values.Where(f => f.Methods > 0 && f.Covered == f.Methods))
            {
                baseline.Complete.Add(f.Family);
            }

            File.WriteAllText(baselinePath, baseline.ToJson());
        }

        errors.AddRange(Violations(baseline, families));
        return new GateResult(files, MethodCoverage.Summarise(files), errors);
    }

    /// <summary>Ratchet and completeness violations of <paramref name="families"/> against <paramref name="baseline"/>.</summary>
    public static IEnumerable<string> Violations(CoverageBaseline baseline, IReadOnlyDictionary<string, FamilyCoverage> families)
    {
        foreach (var (family, minimum) in baseline.Minimum)
        {
            if (families.TryGetValue(family, out var f) && f.Covered < minimum)
            {
                yield return $"{family}: method coverage regressed ({f.Covered} < baseline {minimum})";
            }
        }

        foreach (var family in baseline.Complete)
        {
            if (families.TryGetValue(family, out var f) && f.Covered < f.Methods)
            {
                var names = string.Join(", ", f.Uncovered.Take(5).Select(m => m.Name));
                yield return $"{family}: marked complete but {f.Methods - f.Covered} methods uncovered ({names})";
            }
        }
    }
}
