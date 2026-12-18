using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LeanTesting.CodeAnalysis;

/// <summary>A registered, kernel-audited law as written to the laws manifest by the Lean auditor.</summary>
/// <param name="Theorem">Fully qualified theorem name.</param>
/// <param name="Kind">Law kind tag (<c>spec</c>, <c>impl</c>, <c>backend</c>, <c>perf</c>, <c>memory</c>, …).</param>
/// <param name="SourceFile">Anchored source file (project-relative) or a specification anchor.</param>
/// <param name="SourceLines">Anchored range <c>Lx-Ly</c>, or <c>-</c>.</param>
/// <param name="SpecRefs">Specification ids the law discharges.</param>
/// <param name="Summary">One-line description.</param>
/// <param name="Quantified">Whether the statement quantifies over data (not just a closed example).</param>
/// <param name="Axioms">Axioms the proof depends on.</param>
public sealed record Law(
    string Theorem,
    string Kind,
    string SourceFile,
    string SourceLines,
    IReadOnlyList<string> SpecRefs,
    string Summary,
    bool Quantified,
    IReadOnlyList<string> Axioms)
{
    /// <summary>The anchored line range, when <see cref="SourceLines"/> has the form <c>Lx-Ly</c>.</summary>
    public (int Start, int End)? Range
    {
        get
        {
            var m = Regex.Match(SourceLines, @"^L(\d+)-L(\d+)$");
            return m.Success ? (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : null;
        }
    }
}

/// <summary>Reads the laws manifest written by <c>LeanTesting.Audit</c>.</summary>
public static class LawManifest
{
    /// <summary>Loads every law from a manifest file.</summary>
    public static IReadOnlyList<Law> Load(string path) => Parse(File.ReadAllText(path));

    /// <summary>Loads the manifest configured in <paramref name="config"/>.</summary>
    public static IReadOnlyList<Law> Load(LeanTestingConfig config) => Load(config.Resolve(config.LawsManifest));

    /// <summary>Parses manifest JSON text.</summary>
    public static IReadOnlyList<Law> Parse(string json)
    {
        var manifest = JsonNode.Parse(json)!;
        return manifest["laws"]!.AsArray().Select(l => new Law(
            l!["theorem"]!.GetValue<string>(),
            l["kind"]!.GetValue<string>(),
            l["sourceFile"]?.GetValue<string>() ?? "",
            l["sourceLines"]?.GetValue<string>() ?? "",
            l["specRefs"]?.AsArray().Select(r => r!.GetValue<string>()).ToList() ?? new List<string>(),
            l["summary"]?.GetValue<string>() ?? "",
            l["quantified"]?.GetValue<bool>() ?? false,
            l["axioms"]?.AsArray().Select(a => a!.GetValue<string>()).ToList() ?? new List<string>())).ToList();
    }
}
