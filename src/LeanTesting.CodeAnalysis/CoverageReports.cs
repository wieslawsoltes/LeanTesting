using System.Globalization;
using System.Security;
using System.Text;
using System.Text.Json.Nodes;

namespace LeanTesting.CodeAnalysis;

/// <summary>Output formats of the proof-coverage report.</summary>
public enum CoverageFormat
{
    /// <summary>Human-readable Markdown table (largest files first).</summary>
    Markdown,

    /// <summary>JSON summary with per-file counts and uncovered methods.</summary>
    Json,

    /// <summary>Cobertura XML: one class per file, one method per non-trivial member, hits 1/0 on its lines.</summary>
    Cobertura,

    /// <summary>lcov tracefile with function records (<c>FN</c>/<c>FNDA</c>) and line records.</summary>
    Lcov,

    /// <summary>SARIF 2.1.0: one LT0003 result per uncovered method (GitHub code scanning, IDE SARIF viewers).</summary>
    Sarif,
}

/// <summary>
/// Renders proof coverage in formats understood by coverage tooling (ReportGenerator, Codecov,
/// Coveralls, IDE gutters). A method's lines count as "hit" when a Lean law covers the method.
/// </summary>
public static class CoverageReports
{
    /// <summary>Renders <paramref name="coverage"/> in <paramref name="format"/>.</summary>
    public static string Render(IReadOnlyList<FileCoverage> coverage, CoverageFormat format, int top = 60) => format switch
    {
        CoverageFormat.Markdown => ToMarkdown(coverage, top),
        CoverageFormat.Json => ToJson(coverage),
        CoverageFormat.Cobertura => ToCobertura(coverage),
        CoverageFormat.Lcov => ToLcov(coverage),
        CoverageFormat.Sarif => ToSarif(coverage),
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>Markdown summary table of the <paramref name="top"/> largest files.</summary>
    public static string ToMarkdown(IReadOnlyList<FileCoverage> coverage, int top = 60)
    {
        var s = MethodCoverage.Summarise(coverage);
        var sb = new StringBuilder()
            .AppendLine("# Method coverage by Lean implementation laws")
            .AppendLine()
            .AppendLine($"**{s.Covered}/{s.Methods}** non-trivial methods covered ({s.Percent}%), {s.CompleteFiles}/{s.FilesWithMethods} files complete.")
            .AppendLine()
            .AppendLine("| File | Lines | Covered | % |")
            .AppendLine("|---|---:|---:|---:|");
        foreach (var c in coverage.Where(c => c.Total > 0).OrderByDescending(c => c.Lines).ThenBy(c => c.Path, StringComparer.Ordinal).Take(top))
        {
            sb.AppendLine($"| `{c.Path}` | {c.Lines} | {c.Covered}/{c.Total} | {(c.Total == 0 ? 100 : 100 * c.Covered / c.Total)}% |");
        }

        return sb.ToString();
    }

    /// <summary>JSON summary (totals, per-file counts and uncovered methods).</summary>
    public static string ToJson(IReadOnlyList<FileCoverage> coverage)
    {
        var s = MethodCoverage.Summarise(coverage);
        var perFile = new JsonObject();
        foreach (var c in coverage)
        {
            perFile[c.Path] = new JsonObject
            {
                ["methods"] = c.Total,
                ["covered"] = c.Covered,
                ["uncovered"] = new JsonArray(c.Uncovered.Select(m => (JsonNode)new JsonObject
                {
                    ["name"] = m.Name,
                    ["start"] = m.Start,
                    ["end"] = m.End,
                    ["decisions"] = m.Decisions,
                }).ToArray()),
            };
        }

        return Json.Indented(new JsonObject
        {
            ["methods"] = s.Methods,
            ["covered"] = s.Covered,
            ["percent"] = s.Percent,
            ["completeFiles"] = s.CompleteFiles,
            ["filesWithMethods"] = s.FilesWithMethods,
            ["perFile"] = perFile,
        }) + "\n";
    }

    /// <summary>Cobertura 1.9 XML.</summary>
    public static string ToCobertura(IReadOnlyList<FileCoverage> coverage, long timestamp = 0)
    {
        var s = MethodCoverage.Summarise(coverage);
        var allLines = coverage.SelectMany(c => c.Methods.SelectMany(LinesOf)).ToList();
        var lineHits = allLines.Count(l => l.Hit);
        var sb = new StringBuilder()
            .AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>")
            .AppendLine($"<coverage line-rate=\"{Rate(lineHits, allLines.Count)}\" branch-rate=\"{Rate(s.Covered, s.Methods)}\" lines-covered=\"{lineHits}\" lines-valid=\"{allLines.Count}\" branches-covered=\"{s.Covered}\" branches-valid=\"{s.Methods}\" complexity=\"0\" version=\"1.9\" timestamp=\"{timestamp}\">")
            .AppendLine("  <sources><source>.</source></sources>")
            .AppendLine("  <packages>");
        foreach (var package in coverage.Where(c => c.Total > 0).GroupBy(c => PackageOf(c.Path)).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var pkgLines = package.SelectMany(c => c.Methods.SelectMany(LinesOf)).ToList();
            sb.AppendLine($"    <package name=\"{X(package.Key)}\" line-rate=\"{Rate(pkgLines.Count(l => l.Hit), pkgLines.Count)}\" branch-rate=\"{Rate(package.Sum(c => c.Covered), package.Sum(c => c.Total))}\" complexity=\"0\">")
              .AppendLine("      <classes>");
            foreach (var file in package.OrderBy(c => c.Path, StringComparer.Ordinal))
            {
                var lines = file.Methods.SelectMany(LinesOf).GroupBy(l => l.Line).Select(g => (Line: g.Key, Hit: g.Any(x => x.Hit))).OrderBy(l => l.Line).ToList();
                sb.AppendLine($"        <class name=\"{X(file.Path)}\" filename=\"{X(file.Path)}\" line-rate=\"{Rate(lines.Count(l => l.Hit), lines.Count)}\" branch-rate=\"{Rate(file.Covered, file.Total)}\" complexity=\"0\">")
                  .AppendLine("          <methods>");
                foreach (var m in file.Methods)
                {
                    var hit = m.IsCovered ? 1 : 0;
                    sb.AppendLine($"            <method name=\"{X(m.Method.Name)}\" signature=\"\" line-rate=\"{hit}\" branch-rate=\"{hit}\" complexity=\"{m.Method.Decisions}\">")
                      .AppendLine($"              <lines><line number=\"{m.Method.Start}\" hits=\"{hit}\" branch=\"false\" /></lines>")
                      .AppendLine("            </method>");
                }

                sb.AppendLine("          </methods>")
                  .AppendLine("          <lines>");
                foreach (var (line, hit) in lines)
                {
                    sb.AppendLine($"            <line number=\"{line}\" hits=\"{(hit ? 1 : 0)}\" branch=\"false\" />");
                }

                sb.AppendLine("          </lines>")
                  .AppendLine("        </class>");
            }

            sb.AppendLine("      </classes>")
              .AppendLine("    </package>");
        }

        return sb.AppendLine("  </packages>").AppendLine("</coverage>").ToString();
    }

    /// <summary>lcov tracefile.</summary>
    public static string ToLcov(IReadOnlyList<FileCoverage> coverage)
    {
        var sb = new StringBuilder();
        foreach (var file in coverage.Where(c => c.Total > 0).OrderBy(c => c.Path, StringComparer.Ordinal))
        {
            sb.Append("TN:\nSF:").Append(file.Path).Append('\n');
            foreach (var m in file.Methods)
            {
                sb.Append("FN:").Append(m.Method.Start).Append(',').Append(m.Method.End).Append(',').Append(m.Method.Name).Append('\n');
            }

            foreach (var m in file.Methods)
            {
                sb.Append("FNDA:").Append(m.IsCovered ? 1 : 0).Append(',').Append(m.Method.Name).Append('\n');
            }

            sb.Append("FNF:").Append(file.Total).Append('\n').Append("FNH:").Append(file.Covered).Append('\n');
            var lines = file.Methods.SelectMany(LinesOf).GroupBy(l => l.Line).Select(g => (Line: g.Key, Hit: g.Any(x => x.Hit))).OrderBy(l => l.Line).ToList();
            foreach (var (line, hit) in lines)
            {
                sb.Append("DA:").Append(line).Append(',').Append(hit ? 1 : 0).Append('\n');
            }

            sb.Append("LF:").Append(lines.Count).Append('\n').Append("LH:").Append(lines.Count(l => l.Hit)).Append('\n').Append("end_of_record\n");
        }

        return sb.ToString();
    }

    /// <summary>SARIF 2.1.0 log with one result per uncovered method.</summary>
    public static string ToSarif(IReadOnlyList<FileCoverage> coverage)
    {
        var results = new JsonArray();
        foreach (var file in coverage.OrderBy(c => c.Path, StringComparer.Ordinal))
        {
            foreach (var m in file.Uncovered)
            {
                results.Add(new JsonObject
                {
                    ["ruleId"] = "LT0003",
                    ["level"] = "warning",
                    ["message"] = new JsonObject { ["text"] = $"'{m.Name}' has {m.Decisions} decision point(s) but no Lean implementation law covers lines {m.Start}-{m.End}." },
                    ["locations"] = new JsonArray(new JsonObject
                    {
                        ["physicalLocation"] = new JsonObject
                        {
                            ["artifactLocation"] = new JsonObject { ["uri"] = file.Path, ["uriBaseId"] = "%SRCROOT%" },
                            ["region"] = new JsonObject { ["startLine"] = m.Start, ["endLine"] = m.End },
                        },
                    }),
                });
            }
        }

        return Json.Indented(new JsonObject
        {
            ["$schema"] = "https://json.schemastore.org/sarif-2.1.0.json",
            ["version"] = "2.1.0",
            ["runs"] = new JsonArray(new JsonObject
            {
                ["tool"] = new JsonObject
                {
                    ["driver"] = new JsonObject
                    {
                        ["name"] = "LeanTesting",
                        ["informationUri"] = "https://wieslawsoltes.github.io/LeanTesting/",
                        ["rules"] = new JsonArray(new JsonObject
                        {
                            ["id"] = "LT0003",
                            ["name"] = "MethodNotCoveredByLeanLaw",
                            ["shortDescription"] = new JsonObject { ["text"] = "Method is not covered by a Lean law" },
                            ["helpUri"] = "https://wieslawsoltes.github.io/LeanTesting/articles/analyzers.html#lt0003",
                        }),
                    },
                },
                ["results"] = results,
            }),
        }) + "\n";
    }

    private static IEnumerable<(int Line, bool Hit)> LinesOf(CoveredMethod m)
    {
        for (var line = m.Method.Start; line <= m.Method.End; line++)
        {
            yield return (line, m.IsCovered);
        }
    }

    private static string PackageOf(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash < 0 ? "." : path.Substring(0, slash).Replace('/', '.');
    }

    private static string Rate(int hit, int total)
        => (total == 0 ? 1.0 : (double)hit / total).ToString("0.####", CultureInfo.InvariantCulture);

    private static string X(string s) => SecurityElement.Escape(s) ?? "";
}
