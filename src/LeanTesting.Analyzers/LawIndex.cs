using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LeanTesting.Analyzers;

/// <summary>A law as seen by the analyzer: theorem, kind, anchored file and range.</summary>
internal sealed class LawRecord
{
    public LawRecord(string theorem, string kind, string sourceFile, int start, int end, string summary)
    {
        Theorem = theorem;
        Kind = kind;
        SourceFile = sourceFile;
        Start = start;
        End = end;
        Summary = summary;
    }

    public string Theorem { get; }

    public string Kind { get; }

    public string SourceFile { get; }

    public int Start { get; }

    public int End { get; }

    public string Summary { get; }

    public bool HasRange => Start > 0;
}

/// <summary>Laws indexed by theorem and by anchored file.</summary>
internal sealed class LawIndex
{
    private static readonly HashSet<string> s_implementationKinds = new(StringComparer.Ordinal) { "impl", "backend", "perf", "memory" };
    private static readonly Regex s_range = new(@"^L(\d+)-L(\d+)$", RegexOptions.CultureInvariant);

    private LawIndex(IReadOnlyList<LawRecord> laws)
    {
        Laws = laws;
        ByTheorem = laws.GroupBy(l => l.Theorem, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        ByFile = laws.Where(l => l.HasRange && s_implementationKinds.Contains(l.Kind))
            .GroupBy(l => Normalize(l.SourceFile), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<LawRecord>)g.ToList(), StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<LawRecord> Laws { get; }

    public IReadOnlyDictionary<string, LawRecord> ByTheorem { get; }

    public IReadOnlyDictionary<string, IReadOnlyList<LawRecord>> ByFile { get; }

    public static LawIndex Parse(string json)
    {
        var laws = new List<LawRecord>();
        if (MiniJson.Parse(json) is Dictionary<string, object?> root && root.TryGetValue("laws", out var list) && list is List<object?> rows)
        {
            foreach (var row in rows.OfType<Dictionary<string, object?>>())
            {
                var theorem = row.TryGetValue("theorem", out var t) ? t as string : null;
                if (theorem is null)
                {
                    continue;
                }

                var lines = row.TryGetValue("sourceLines", out var sl) ? sl as string ?? "" : "";
                var m = s_range.Match(lines);
                laws.Add(new LawRecord(
                    theorem,
                    row.TryGetValue("kind", out var k) ? k as string ?? "" : "",
                    row.TryGetValue("sourceFile", out var f) ? f as string ?? "" : "",
                    m.Success ? int.Parse(m.Groups[1].Value) : 0,
                    m.Success ? int.Parse(m.Groups[2].Value) : 0,
                    row.TryGetValue("summary", out var s) ? s as string ?? "" : ""));
            }
        }

        return new LawIndex(laws);
    }

    /// <summary>Laws anchored to the document at <paramref name="absolutePath"/> (matched by path suffix).</summary>
    public IReadOnlyList<LawRecord> ForDocument(string absolutePath, string? root)
    {
        var path = Normalize(absolutePath);
        if (!string.IsNullOrEmpty(root))
        {
            var r = Normalize(root!).TrimEnd('/') + "/";
            if (path.StartsWith(r, StringComparison.OrdinalIgnoreCase) && ByFile.TryGetValue(path.Substring(r.Length), out var exact))
            {
                return exact;
            }
        }

        foreach (var pair in ByFile)
        {
            if (path.EndsWith("/" + pair.Key, StringComparison.OrdinalIgnoreCase) || string.Equals(path, pair.Key, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return Array.Empty<LawRecord>();
    }

    /// <summary>Whether <paramref name="law"/> is anchored to the document.</summary>
    public static bool IsAnchoredTo(LawRecord law, string absolutePath)
    {
        var path = Normalize(absolutePath);
        var file = Normalize(law.SourceFile);
        return path.EndsWith("/" + file, StringComparison.OrdinalIgnoreCase) || string.Equals(path, file, StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string path) => path.Replace('\\', '/');
}
