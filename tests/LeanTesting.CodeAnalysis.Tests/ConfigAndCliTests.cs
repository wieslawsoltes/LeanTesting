using LeanTesting.Tool;
using Xunit;

namespace LeanTesting.CodeAnalysis.Tests;

public class ConfigAndCliTests
{
    [Fact]
    public void Config_IsFoundAboveAndResolvesRelativeToItsDirectory()
    {
        using var p = new TempProject();
        p.Write("leantesting.json", """
            // comments and trailing commas are allowed
            { "leanDirectory": "proofs", "inventory": "proofs/inv.json", "coverage": { "minOverlap": 1.0 }, }
            """);
        Directory.CreateDirectory(Path.Combine(p.Root, "a", "b"));

        var config = LeanTestingConfig.Find(Path.Combine(p.Root, "a", "b"))!;

        Assert.Equal(Path.GetFullPath(p.Root), config.Root);
        Assert.Equal(Path.Combine(config.Root, "proofs", "inv.json"), config.Resolve(config.Inventory));
        Assert.Equal(1.0, config.Coverage.MinOverlap);
        Assert.Equal(new[] { "proofs" }, config.EffectiveLeanSources());
        Assert.Null(LeanTestingConfig.Find(Path.GetTempPath()) is { } c && c.Root.StartsWith(p.Root, StringComparison.Ordinal) ? c : null);
    }

    private static (int Code, string Output) Run(TempProject p, params string[] args)
    {
        var output = new StringWriter();
        var code = Cli.Run(args.Concat(new[] { "--config", Path.Combine(p.Root, "leantesting.json") }).ToArray(), output, output);
        return (code, output.ToString());
    }

    [Fact]
    public void Cli_RunsTheWholeWorkflow()
    {
        using var p = new TempProject();
        Assert.Equal(0, Run(p, "init").Code);
        Assert.Equal(1, Run(p, "init").Code);
        p.Write("src/C.cs", "class C\n{\n    int A(int x)\n    {\n        return x > 0 ? 1 : 0;\n    }\n}\n");
        p.WriteManifest(("T.a", "impl", "src/C.cs", "L3-L6"));
        p.Write("formal/contracts.json", """{ "contracts": [ { "id": "c.sign", "file": "src/C.cs", "pattern": "x > 0", "law": "T.a" } ] }""");

        Assert.Equal(1, Run(p, "inventory", "--check").Code);
        Assert.Contains("[inventory] 1 files, 1 methods", Run(p, "inventory").Output);
        Assert.Equal(0, Run(p, "inventory", "--check").Code);
        Assert.Contains("PASS: 1/1", Run(p, "gate", "--update-baseline").Output);
        Assert.Equal(0, Run(p, "contracts").Code);
        var summary = Path.Combine(p.Root, "summary.md");
        var verify = Run(p, "verify", "--summary", summary);
        Assert.Equal(0, verify.Code);
        Assert.Contains("[verify] ALL PASSED", verify.Output);
        Assert.Contains("| `src/C.cs` |", File.ReadAllText(summary));

        var lcov = Path.Combine(p.Root, "out", "proofs.lcov");
        Assert.Equal(0, Run(p, "coverage", "--format", "lcov", "--output", lcov, "--min-percent", "100").Code);
        Assert.Contains("FNH:1", File.ReadAllText(lcov));
        Assert.Contains("<coverage", Run(p, "coverage", "--format", "cobertura").Output);

        p.WriteManifest();
        Assert.Equal(1, Run(p, "coverage", "--min-percent", "100").Code);
        Assert.Contains("L3-L6\t1\tC.A", Run(p, "coverage", "--uncovered", "src/C.cs").Output);
        Assert.Equal(1, Run(p, "verify").Code);
    }

    [Fact]
    public void Cli_ReportsUsageErrors()
    {
        using var p = new TempProject();
        p.Write("leantesting.json", "{}");
        Assert.Equal(2, Run(p, "nonsense").Code);
        Assert.Equal(2, Run(p, "remap-anchors").Code);
        Assert.Equal(0, Cli.Run(new[] { "help" }, new StringWriter(), new StringWriter()));
    }

    [Fact]
    public void ParseOptions_SeparatesFlagsValuesAndPositionals()
    {
        var options = Cli.ParseOptions(new[] { "--write", "a.cs", "--max-lines", "10", "b.cs" }, out var positional);
        Assert.Equal("true", options["write"]);
        Assert.Equal("10", options["max-lines"]);
        Assert.Equal(new[] { "a.cs", "b.cs" }, positional);
    }
}
