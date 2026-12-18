using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LeanTesting.CodeAnalysis;

/// <summary>A method-like member with its 1-based line span and decision-point count.</summary>
/// <param name="Name">Type-qualified member name, for example <c>Parser.ReadNumber</c> or <c>Box.Width.get</c>.</param>
/// <param name="Start">First line of the declaration (1-based).</param>
/// <param name="End">Last line of the declaration (1-based).</param>
/// <param name="Decisions">Number of decision points in the body.</param>
public sealed record MethodInfo(string Name, int Start, int End, int Decisions);

/// <summary>A production source file with its content hash and methods.</summary>
/// <param name="Path">Project-relative path with forward slashes.</param>
/// <param name="Sha256">Lower-case hex SHA-256 of the file bytes.</param>
/// <param name="Lines">Number of lines.</param>
/// <param name="Methods">Method-like members in source order.</param>
public sealed record SourceFileInfo(string Path, string Sha256, int Lines, IReadOnlyList<MethodInfo> Methods);

/// <summary>
/// Builds the method inventory: for every production file, every method, constructor, accessor,
/// operator and local function with its line span and decision points (<c>if</c>, loops,
/// <c>catch</c>, <c>?:</c>, switch labels and arms, <c>&amp;&amp;</c>, <c>||</c>, <c>??</c>).
/// Roslyn is used only to parse; nothing is compiled.
/// </summary>
public static class MethodInventory
{
    /// <summary>Parse options with the configured preprocessor symbols.</summary>
    public static CSharpParseOptions ParseOptions(LeanTestingConfig config)
        => new(LanguageVersion.Preview, preprocessorSymbols: config.PreprocessorSymbols);

    /// <summary>The production files selected by <see cref="LeanTestingConfig.Sources"/>, sorted ordinally.</summary>
    public static IReadOnlyList<string> ProductionFiles(LeanTestingConfig config)
    {
        var include = config.Sources.Include.Select(Glob.ToRegex).ToList();
        var exclude = config.Sources.Exclude.Select(Glob.ToRegex).ToList();
        var excludedFiles = new HashSet<string>(StringComparer.Ordinal);
        IEnumerable<string> roots = config.Sources.Roots;
        if (config.Sources.Manifest is { } manifestPath)
        {
            var manifest = JsonNode.Parse(File.ReadAllText(config.Resolve(manifestPath)))!;
            roots = manifest["units"]!.AsArray().Select(u => u!["path"]!.GetValue<string>()).ToList();
            if (manifest["excludedFiles"] is JsonObject ex)
            {
                excludedFiles.UnionWith(ex.Select(kv => kv.Key));
            }
        }

        var files = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var root in roots)
        {
            var dir = config.Resolve(root);
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (var path in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(config.Root, path).Replace('\\', '/');
                if (excludedFiles.Contains(rel) ||
                    !include.Any(r => r.IsMatch(rel)) ||
                    exclude.Any(r => r.IsMatch(rel)))
                {
                    continue;
                }

                files.Add(rel);
            }
        }

        return files.ToList();
    }

    /// <summary>Analyses one file given its project-relative path.</summary>
    public static SourceFileInfo Analyse(LeanTestingConfig config, string relativePath)
        => Analyse(relativePath, File.ReadAllBytes(config.Resolve(relativePath)), ParseOptions(config));

    /// <summary>Analyses source bytes (UTF-8, optional BOM).</summary>
    public static SourceFileInfo Analyse(string relativePath, byte[] bytes, CSharpParseOptions options)
    {
        var text = Encoding.UTF8.GetString(bytes);
        var tree = CSharpSyntaxTree.ParseText(text, options);
        var methods = new List<MethodInfo>();
        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            var (name, body) = MethodShapes.Describe(node);
            if (name is null || body is null)
            {
                continue;
            }

            var span = node.GetLocation().GetLineSpan();
            methods.Add(new MethodInfo(name, span.StartLinePosition.Line + 1, span.EndLinePosition.Line + 1, CountDecisions(body)));
        }

        return new SourceFileInfo(relativePath, ContentHash(bytes), text.Split('\n').Length, methods);
    }

    /// <summary>Lower-case hex SHA-256 of <paramref name="bytes"/>.</summary>
    public static string Sha256(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(bytes)).ToLowerInvariant();
    }

    /// <summary>
    /// The inventory's content hash: SHA-256 of the file with CRLF line endings normalised to LF, so a
    /// Windows checkout (<c>core.autocrlf</c>) hashes like the committed LF file.
    /// </summary>
    public static string ContentHash(byte[] bytes)
    {
        var crlf = false;
        for (var i = 0; i + 1 < bytes.Length; i++)
        {
            if (bytes[i] == '\r' && bytes[i + 1] == '\n')
            {
                crlf = true;
                break;
            }
        }

        if (!crlf)
        {
            return Sha256(bytes);
        }

        var normalised = new List<byte>(bytes.Length);
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == '\r' && i + 1 < bytes.Length && bytes[i + 1] == '\n')
            {
                continue;
            }

            normalised.Add(bytes[i]);
        }

        return Sha256(normalised.ToArray());
    }

    /// <summary>Builds the inventory of every production file.</summary>
    public static IReadOnlyList<SourceFileInfo> Build(LeanTestingConfig config)
        => ProductionFiles(config).Select(f => Analyse(config, f)).ToList();

    /// <summary>Serialises an inventory (the format read by <see cref="Read"/> and by the coverage gate).</summary>
    public static JsonObject ToJson(IEnumerable<SourceFileInfo> files)
    {
        var obj = new JsonObject();
        foreach (var f in files)
        {
            obj[f.Path] = new JsonObject
            {
                ["sha256"] = f.Sha256,
                ["lines"] = f.Lines,
                ["methods"] = new JsonArray(f.Methods.Select(m => (JsonNode)new JsonObject
                {
                    ["name"] = m.Name,
                    ["start"] = m.Start,
                    ["end"] = m.End,
                    ["decisions"] = m.Decisions,
                }).ToArray()),
            };
        }

        return new JsonObject
        {
            ["description"] = "Method inventory of the production files (generated by `leantesting inventory`).",
            ["files"] = obj,
        };
    }

    /// <summary>Writes the inventory to <see cref="LeanTestingConfig.Inventory"/>.</summary>
    public static void Write(LeanTestingConfig config, IEnumerable<SourceFileInfo> files)
    {
        var path = config.Resolve(config.Inventory);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Json.Indented(ToJson(files)) + "\n");
    }

    /// <summary>Reads a committed inventory.</summary>
    public static IReadOnlyList<SourceFileInfo> Read(string path)
    {
        var files = JsonNode.Parse(File.ReadAllText(path))!["files"]!.AsObject();
        return files.Select(kv => new SourceFileInfo(
            kv.Key,
            kv.Value!["sha256"]!.GetValue<string>(),
            kv.Value["lines"]!.GetValue<int>(),
            kv.Value["methods"]!.AsArray().Select(m => new MethodInfo(
                m!["name"]!.GetValue<string>(),
                m["start"]!.GetValue<int>(),
                m["end"]!.GetValue<int>(),
                m["decisions"]!.GetValue<int>())).ToList())).ToList();
    }

    /// <summary>Counts decision points in a body, not descending into nested local functions.</summary>
    public static int CountDecisions(SyntaxNode body) => MethodShapes.CountDecisions(body);
}
