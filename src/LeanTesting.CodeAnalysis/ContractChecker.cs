using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LeanTesting.CodeAnalysis;

/// <summary>
/// A source contract: a regular expression that must match a C# file (whole-line <c>//</c>
/// comments removed, <c>.</c> matching newlines), optionally with its first capture group equal to
/// <see cref="Expected"/>, linked to the law that models those tokens.
/// </summary>
/// <param name="Id">Dotted lower-case snake_case id.</param>
/// <param name="File">Project-relative source file.</param>
/// <param name="Pattern">Regular expression.</param>
/// <param name="Law">Fully qualified theorem name in the laws manifest.</param>
/// <param name="Expected">Optional expected value of the first capture group (or the whole match).</param>
public sealed record SourceContract(string Id, string File, string Pattern, string Law, string? Expected);

/// <summary>Checks source contracts against the code and the laws manifest.</summary>
public static class ContractChecker
{
    private static readonly Regex s_id = new(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$", RegexOptions.CultureInvariant);

    /// <summary>Reads a contracts file (<c>{ "contracts": [ … ] }</c>).</summary>
    public static IReadOnlyList<SourceContract> Read(string path)
        => JsonNode.Parse(System.IO.File.ReadAllText(path))!["contracts"]!.AsArray().Select(c => new SourceContract(
            c!["id"]!.GetValue<string>(),
            c["file"]!.GetValue<string>(),
            c["pattern"]!.GetValue<string>(),
            c["law"]!.GetValue<string>(),
            c["expected"]?.GetValue<string>())).ToList();

    /// <summary>Removes whole-line <c>//</c> comments, the form contracts are matched against.</summary>
    public static string StripLineComments(string text) => Regex.Replace(text, @"(?m)^\s*//.*$", "");

    /// <summary>Checks every contract; returns the violations.</summary>
    public static IReadOnlyList<string> Check(LeanTestingConfig config)
    {
        var path = config.Resolve(config.Contracts);
        if (!System.IO.File.Exists(path))
        {
            return Array.Empty<string>();
        }

        var laws = new HashSet<string>(LawManifest.Load(config).Select(l => l.Theorem), StringComparer.Ordinal);
        return Check(Read(path), laws, file =>
        {
            var full = config.Resolve(file);
            return System.IO.File.Exists(full) ? System.IO.File.ReadAllText(full) : null;
        });
    }

    /// <summary>Checks contracts given the known theorems and a file reader (returning <c>null</c> for a missing file).</summary>
    public static IReadOnlyList<string> Check(IEnumerable<SourceContract> contracts, IReadOnlySet<string> laws, Func<string, string?> readFile)
    {
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in contracts)
        {
            if (!s_id.IsMatch(c.Id))
            {
                errors.Add($"{c.Id}: id must be dotted lowercase snake_case");
            }

            if (!seen.Add(c.Id))
            {
                errors.Add($"{c.Id}: duplicate id");
            }

            var text = readFile(c.File);
            if (text is null)
            {
                errors.Add($"{c.Id}: missing file {c.File}");
                continue;
            }

            var m = Regex.Match(StripLineComments(text.TrimStart('\uFEFF')), c.Pattern, RegexOptions.Singleline);
            if (!m.Success)
            {
                errors.Add($"{c.Id}: pattern not found in {c.File}");
            }
            else if (c.Expected is not null)
            {
                var actual = m.Groups.Count > 1 ? m.Groups[1].Value : m.Value;
                if (actual != c.Expected)
                {
                    errors.Add($"{c.Id}: expected '{c.Expected}', found '{actual}'");
                }
            }

            if (!laws.Contains(c.Law))
            {
                errors.Add($"{c.Id}: law {c.Law} not in laws-manifest");
            }
        }

        return errors;
    }
}
