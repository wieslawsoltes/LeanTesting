using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeanTesting.CodeAnalysis;

/// <summary>
/// Settings of a LeanTesting project, read from <c>leantesting.json</c>. Every path is relative to
/// the directory holding the configuration file (the project root).
/// </summary>
public sealed class LeanTestingConfig
{
    /// <summary>The configuration file name searched for by <see cref="Find"/>.</summary>
    public const string FileName = "leantesting.json";

    /// <summary>Directory of the Lean (Lake) project that holds the proofs.</summary>
    public string LeanDirectory { get; set; } = "formal";

    /// <summary>
    /// Directories scanned for Lean files whose <c>LawEntry</c> anchors are rewritten by
    /// <c>remap-anchors</c>. Defaults to <see cref="LeanDirectory"/>.
    /// </summary>
    public List<string> LeanSources { get; set; } = new();

    /// <summary>Which C# files make up the production code that the proofs model.</summary>
    public SourceSelection Sources { get; set; } = new();

    /// <summary>Method inventory written by <c>leantesting inventory</c>.</summary>
    public string Inventory { get; set; } = "formal/method_inventory.json";

    /// <summary>Laws manifest written by the Lean auditor (<c>LeanTesting.Audit</c>).</summary>
    public string LawsManifest { get; set; } = "formal/build/laws-manifest.json";

    /// <summary>Source contracts: regular expressions pinning C# tokens that a law models.</summary>
    public string Contracts { get; set; } = "formal/contracts.json";

    /// <summary>Per-family coverage ratchet and the list of files that must stay complete.</summary>
    public string CoverageBaseline { get; set; } = "formal/method_coverage_baseline.json";

    /// <summary>Conformance vectors exported from the Lean models and replayed by tests.</summary>
    public string ConformanceVectors { get; set; } = "formal/conformance_vectors.json";

    /// <summary>Preprocessor symbols defined while parsing C# sources.</summary>
    public List<string> PreprocessorSymbols { get; set; } = new() { "NET", "NET6_0_OR_GREATER", "NET8_0_OR_GREATER" };

    /// <summary>The rule deciding when a law covers a method.</summary>
    public CoverageRule Coverage { get; set; } = new();

    /// <summary>Absolute path of the project root (the configuration file's directory).</summary>
    [JsonIgnore]
    public string Root { get; private set; } = Directory.GetCurrentDirectory();

    /// <summary>Resolves a configured path against <see cref="Root"/>.</summary>
    public string Resolve(string relativePath) => Path.GetFullPath(Path.Combine(Root, relativePath));

    /// <summary>The directories scanned by anchor remapping.</summary>
    public IEnumerable<string> EffectiveLeanSources() => LeanSources.Count > 0 ? LeanSources : new List<string> { LeanDirectory };

    private static readonly JsonSerializerOptions s_options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Loads a configuration file; its directory becomes the project root.</summary>
    public static LeanTestingConfig Load(string path)
    {
        var full = Path.GetFullPath(path);
        var config = JsonSerializer.Deserialize<LeanTestingConfig>(File.ReadAllText(full), s_options) ?? new LeanTestingConfig();
        config.Root = Path.GetDirectoryName(full)!;
        return config;
    }

    /// <summary>Default settings rooted at <paramref name="root"/> (used when there is no configuration file).</summary>
    public static LeanTestingConfig Default(string root) => new() { Root = Path.GetFullPath(root) };

    /// <summary>
    /// Finds <c>leantesting.json</c> in <paramref name="startDirectory"/> or one of its parents and
    /// loads it; returns <c>null</c> when there is none.
    /// </summary>
    public static LeanTestingConfig? Find(string startDirectory)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(startDirectory)); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, FileName);
            if (File.Exists(candidate))
            {
                return Load(candidate);
            }
        }

        return null;
    }

    /// <summary>Serialises the settings (without the root) for <c>leantesting init</c>.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, s_options);
}

/// <summary>Selects the production C# files.</summary>
public sealed class SourceSelection
{
    /// <summary>
    /// Optional unit manifest: a JSON file with <c>units: [{ "path": "src/X" }]</c> and an optional
    /// <c>excludedFiles</c> object whose keys are repository-relative files to skip.
    /// </summary>
    public string? Manifest { get; set; }

    /// <summary>Directories scanned when no manifest is given.</summary>
    public List<string> Roots { get; set; } = new() { "src" };

    /// <summary>Glob patterns (relative to the project root) a file must match.</summary>
    public List<string> Include { get; set; } = new() { "**/*.cs" };

    /// <summary>Glob patterns that exclude files.</summary>
    public List<string> Exclude { get; set; } = new() { "**/obj/**", "**/bin/**" };
}

/// <summary>
/// When a law covers a method: the law has a kind in <see cref="Kinds"/>, the same source file, a
/// range overlapping at least <see cref="MinOverlap"/> of the method, and a length of at most
/// <see cref="MaxLengthFactor"/> × method length + <see cref="MaxLengthSlack"/> lines.
/// Methods with fewer than <see cref="MinDecisions"/> decision points are not counted.
/// </summary>
public sealed class CoverageRule
{
    /// <summary>Law kinds that count as implementation evidence.</summary>
    public List<string> Kinds { get; set; } = new() { "impl", "backend", "perf", "memory" };

    /// <summary>Minimum number of decision points for a method to need a law.</summary>
    public int MinDecisions { get; set; } = 1;

    /// <summary>Minimum fraction of the method's lines that the law range must overlap.</summary>
    public double MinOverlap { get; set; } = 0.5;

    /// <summary>Maximum law length as a multiple of the method length.</summary>
    public int MaxLengthFactor { get; set; } = 2;

    /// <summary>Extra lines allowed on top of <see cref="MaxLengthFactor"/>.</summary>
    public int MaxLengthSlack { get; set; } = 10;

    /// <summary>
    /// Regular expression whose match is replaced by <c>.cs</c> to find a file's family, so that
    /// <c>X.cs</c> and its split parts <c>X.Part01.cs</c> share one ratchet entry.
    /// </summary>
    public string FamilyPattern { get; set; } = @"\.Part\d+\.cs$";

    /// <summary>Whether the law range <c>[lawStart, lawEnd]</c> covers the method <c>[start, end]</c>.</summary>
    public bool Covers(int lawStart, int lawEnd, int start, int end)
    {
        var length = end - start + 1;
        var overlap = Math.Min(lawEnd, end) - Math.Max(lawStart, start) + 1;
        return overlap >= MinOverlap * length && lawEnd - lawStart + 1 <= MaxLengthFactor * length + MaxLengthSlack;
    }
}
