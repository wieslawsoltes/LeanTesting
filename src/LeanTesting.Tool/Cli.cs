using System.Text.Json;
using LeanTesting.CodeAnalysis;

namespace LeanTesting.Tool;

/// <summary>Command-line front end of LeanTesting.CodeAnalysis.</summary>
public static class Cli
{
    /// <summary>Usage text.</summary>
    public const string Usage = """
        usage: leantesting <command> [--config FILE] [options]

          init [--force]                     write leantesting.json with default settings
          inventory [--check]                write the method inventory (--check: fail if it is stale)
          coverage [--format F] [--output FILE] [--uncovered FILE.cs] [--min-percent N] [--committed]
                                             proof coverage; F = markdown | json | cobertura | lcov | sarif
          gate [--update-baseline] [--summary FILE]
                                             inventory freshness + per-family ratchet + complete files
          contracts                          check source contracts against code and laws manifest
          verify [--summary FILE]            inventory freshness, gate and contracts together
          split [--max-lines N] [--target-lines N] [--write] [--map FILE] [files...]
                                             split large files into verbatim partial-type parts
          remap-anchors --map FILE           move Lean law anchors and contracts after a split

        Without --config the nearest leantesting.json above the current directory is used.
        Exit codes: 0 success, 1 check failed, 2 usage error.
        """;

    /// <summary>Runs a command; returns the process exit code.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        var command = args.FirstOrDefault() ?? "help";
        var options = ParseOptions(args.Skip(1).ToArray(), out var positional);
        if (command is "help" or "--help" or "-h")
        {
            output.WriteLine(Usage);
            return 0;
        }

        try
        {
            if (command == "init")
            {
                return Init(options, output, error);
            }

            var config = LoadConfig(options);
            return command switch
            {
                "inventory" => Inventory(config, options, output),
                "coverage" => Coverage(config, options, output),
                "gate" => Gate(config, options, output),
                "contracts" => Contracts(config, output),
                "verify" => Verify(config, options, output),
                "split" => Split(config, options, positional, output),
                "remap-anchors" => Remap(config, options, output),
                _ => UsageError(error, $"unknown command '{command}'"),
            };
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or JsonException or FormatException or KeyNotFoundException)
        {
            error.WriteLine($"[leantesting] {ex.Message}");
            return 2;
        }
    }

    private static int UsageError(TextWriter error, string message)
    {
        error.WriteLine($"[leantesting] {message}");
        error.WriteLine(Usage);
        return 2;
    }

    private static LeanTestingConfig LoadConfig(Dictionary<string, string> options)
    {
        if (options.TryGetValue("config", out var path))
        {
            return LeanTestingConfig.Load(path);
        }

        return LeanTestingConfig.Find(Directory.GetCurrentDirectory()) ?? LeanTestingConfig.Default(Directory.GetCurrentDirectory());
    }

    private static int Init(Dictionary<string, string> options, TextWriter output, TextWriter error)
    {
        var path = Path.GetFullPath(options.GetValueOrDefault("config") ?? LeanTestingConfig.FileName);
        if (File.Exists(path) && !options.ContainsKey("force"))
        {
            error.WriteLine($"[leantesting] {path} already exists (use --force to overwrite)");
            return 1;
        }

        File.WriteAllText(path, LeanTestingConfig.Default(Path.GetDirectoryName(path)!).ToJson() + "\n");
        output.WriteLine($"[leantesting] wrote {path}");
        return 0;
    }

    private static int Inventory(LeanTestingConfig config, Dictionary<string, string> options, TextWriter output)
    {
        var files = MethodInventory.Build(config);
        if (options.ContainsKey("check"))
        {
            var path = config.Resolve(config.Inventory);
            var committed = File.Exists(path) ? MethodInventory.Read(path) : Array.Empty<SourceFileInfo>();
            var expected = files.ToDictionary(f => f.Path, f => f.Sha256, StringComparer.Ordinal);
            var actual = committed.ToDictionary(f => f.Path, f => f.Sha256, StringComparer.Ordinal);
            var stale = expected.Where(kv => !actual.TryGetValue(kv.Key, out var h) || h != kv.Value).Select(kv => kv.Key)
                .Concat(actual.Keys.Where(k => !expected.ContainsKey(k))).OrderBy(k => k, StringComparer.Ordinal).ToList();
            foreach (var f in stale)
            {
                output.WriteLine($"[inventory] stale: {f}");
            }

            output.WriteLine($"[inventory] {(stale.Count == 0 ? "PASS" : "FAIL")}: {files.Count} files, {stale.Count} stale");
            return stale.Count == 0 ? 0 : 1;
        }

        MethodInventory.Write(config, files);
        output.WriteLine($"[inventory] {files.Count} files, {files.Sum(f => f.Methods.Count)} methods");
        return 0;
    }

    private static int Coverage(LeanTestingConfig config, Dictionary<string, string> options, TextWriter output)
    {
        var inventory = options.ContainsKey("committed")
            ? MethodInventory.Read(config.Resolve(config.Inventory))
            : MethodInventory.Build(config);
        var coverage = MethodCoverage.Compute(inventory, LawManifest.Load(config), config.Coverage);
        if (options.TryGetValue("uncovered", out var only))
        {
            var file = coverage.FirstOrDefault(c => c.Path == only.Replace('\\', '/'));
            foreach (var m in file?.Uncovered ?? Enumerable.Empty<MethodInfo>())
            {
                output.WriteLine($"L{m.Start}-L{m.End}\t{m.Decisions}\t{m.Name}");
            }

            return 0;
        }

        var format = Enum.Parse<CoverageFormat>(options.GetValueOrDefault("format") ?? "markdown", ignoreCase: true);
        var report = CoverageReports.Render(coverage, format);
        if (options.TryGetValue("output", out var outputPath))
        {
            var full = Path.GetFullPath(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, report);
        }
        else if (options.ContainsKey("format"))
        {
            output.Write(report);
        }

        var s = MethodCoverage.Summarise(coverage);
        output.WriteLine($"[coverage] {s.Covered}/{s.Methods} non-trivial methods covered ({s.Percent}%), {s.CompleteFiles}/{s.FilesWithMethods} files complete");
        return options.TryGetValue("min-percent", out var min) && s.Percent < int.Parse(min) ? 1 : 0;
    }

    private static int Gate(LeanTestingConfig config, Dictionary<string, string> options, TextWriter output)
    {
        var result = CoverageGate.Check(config, options.ContainsKey("update-baseline"));
        foreach (var e in result.Errors.Take(100))
        {
            output.WriteLine($"[method-coverage] {e}");
        }

        var s = result.Summary;
        output.WriteLine($"[method-coverage] {(result.Passed ? "PASS" : "FAIL")}: {s.Covered}/{s.Methods} non-trivial methods covered ({s.Percent}%), {s.CompleteFiles}/{s.FilesWithMethods} files complete, {result.Errors.Count} errors");
        AppendSummary(options, CoverageReports.ToMarkdown(result.Files));
        return result.Passed ? 0 : 1;
    }

    private static int Contracts(LeanTestingConfig config, TextWriter output)
    {
        var errors = ContractChecker.Check(config);
        foreach (var e in errors)
        {
            output.WriteLine($"[contracts] {e}");
        }

        var path = config.Resolve(config.Contracts);
        var count = File.Exists(path) ? ContractChecker.Read(path).Count : 0;
        output.WriteLine($"[contracts] {(errors.Count == 0 ? "PASS" : "FAIL")}: {count} contracts, {errors.Count} errors");
        return errors.Count == 0 ? 0 : 1;
    }

    private static int Verify(LeanTestingConfig config, Dictionary<string, string> options, TextWriter output)
    {
        var inventory = Inventory(config, new Dictionary<string, string> { ["check"] = "true" }, output);
        var gate = Gate(config, options, output);
        var contracts = Contracts(config, output);
        var ok = inventory == 0 && gate == 0 && contracts == 0;
        output.WriteLine($"[verify] {(ok ? "ALL PASSED" : "FAILED")}");
        return ok ? 0 : 1;
    }

    private static int Split(LeanTestingConfig config, Dictionary<string, string> options, List<string> positional, TextWriter output)
    {
        var maxLines = int.Parse(options.GetValueOrDefault("max-lines") ?? "1000");
        var target = int.Parse(options.GetValueOrDefault("target-lines") ?? "600");
        var write = options.ContainsKey("write");
        var files = positional.Count > 0 ? positional : MethodInventory.ProductionFiles(config).ToList();
        var results = new List<SplitResult>();
        foreach (var f in files)
        {
            var r = FileSplitter.Split(config, f, maxLines, target, write);
            if (r.SkippedReason != "small")
            {
                output.WriteLine(r.SkippedReason is null
                    ? $"[split] {f} -> {r.NewFiles.Count} part files"
                    : $"[split] {f}: skipped ({r.SkippedReason})");
            }

            results.Add(r);
        }

        if (options.TryGetValue("map", out var mapPath))
        {
            File.WriteAllText(mapPath, JsonSerializer.Serialize(results.Where(r => r.SkippedReason is null), new JsonSerializerOptions { WriteIndented = true }));
        }

        return 0;
    }

    private static int Remap(LeanTestingConfig config, Dictionary<string, string> options, TextWriter output)
    {
        if (!options.TryGetValue("map", out var mapPath))
        {
            throw new KeyNotFoundException("remap-anchors needs --map FILE");
        }

        var results = JsonSerializer.Deserialize<List<SplitResult>>(File.ReadAllText(mapPath))!;
        var lean = AnchorRemapper.RemapLean(config, results.SelectMany(r => r.Moves).ToList());
        var contracts = AnchorRemapper.RemapContracts(config, results);
        output.WriteLine($"[remap] {lean} Lean law anchors and {contracts} contracts updated");
        return 0;
    }

    private static void AppendSummary(Dictionary<string, string> options, string markdown)
    {
        var path = options.GetValueOrDefault("summary") ?? (options.ContainsKey("github") ? Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") : null);
        if (!string.IsNullOrEmpty(path))
        {
            File.AppendAllText(path, markdown + "\n");
        }
    }

    internal static Dictionary<string, string> ParseOptions(string[] args, out List<string> positional)
    {
        var flags = new HashSet<string> { "write", "check", "force", "committed", "update-baseline", "github" };
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                var key = args[i][2..];
                if (!flags.Contains(key) && i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    options[key] = args[++i];
                }
                else
                {
                    options[key] = "true";
                }
            }
            else
            {
                positional.Add(args[i]);
            }
        }

        return options;
    }
}
