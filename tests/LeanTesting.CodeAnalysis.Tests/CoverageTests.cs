using System.Xml.Linq;
using Xunit;

namespace LeanTesting.CodeAnalysis.Tests;

public class CoverageTests
{
    private const string Source = """
        class C
        {
            int A(int x)
            {
                if (x > 0) { return 1; }
                return 0;
            }

            int B(int x) => x > 0 ? 1 : 0;

            int Plain() => 1;
        }
        """;

    [Theory]
    [InlineData(10, 20, 10, 20, true)]
    [InlineData(10, 14, 10, 20, false)]
    [InlineData(10, 15, 10, 20, true)]
    [InlineData(1, 100, 10, 20, false)]
    [InlineData(5, 25, 10, 20, true)]
    public void Covers_RequiresTightOverlap(int ls, int le, int s, int e, bool expected)
        => Assert.Equal(expected, new CoverageRule().Covers(ls, le, s, e));

    [Fact]
    public void Covers_UsesConfiguredParameters()
    {
        var strict = new CoverageRule { MinOverlap = 1.0, MaxLengthFactor = 1, MaxLengthSlack = 0 };
        Assert.True(strict.Covers(10, 20, 10, 20));
        Assert.False(strict.Covers(10, 19, 10, 20));
        Assert.False(strict.Covers(9, 20, 10, 20));
    }

    [Fact]
    public void Compute_CountsOnlyMethodsWithDecisionsAndImplementationKinds()
    {
        using var p = new TempProject();
        p.Write("src/C.cs", Source);
        p.WriteManifest(("T.a", "impl", "src/C.cs", "L3-L7"), ("T.b", "spec", "src/C.cs", "L9-L9"));
        var coverage = MethodCoverage.Compute(MethodInventory.Build(p.Config), LawManifest.Load(p.Config), p.Config.Coverage);

        var file = Assert.Single(coverage);
        Assert.Equal(2, file.Total);
        Assert.Equal(1, file.Covered);
        Assert.Equal("C.B", Assert.Single(file.Uncovered).Name);
        Assert.Equal(new[] { "T.a" }, file.Methods.Single(m => m.Method.Name == "C.A").Laws);
    }

    [Fact]
    public void Reports_RenderEveryFormat()
    {
        using var p = new TempProject();
        p.Write("src/C.cs", Source);
        p.WriteManifest(("T.a", "impl", "src/C.cs", "L3-L7"));
        var coverage = MethodCoverage.Compute(MethodInventory.Build(p.Config), LawManifest.Load(p.Config), p.Config.Coverage);

        var cobertura = XDocument.Parse(CoverageReports.Render(coverage, CoverageFormat.Cobertura));
        Assert.Equal("0.5", cobertura.Root!.Attribute("branch-rate")!.Value);
        Assert.Equal(2, cobertura.Descendants("method").Count());
        Assert.Equal("1", cobertura.Descendants("method").First(m => m.Attribute("name")!.Value == "C.A").Attribute("line-rate")!.Value);

        var lcov = CoverageReports.Render(coverage, CoverageFormat.Lcov);
        Assert.Contains("SF:src/C.cs", lcov);
        Assert.Contains("FNDA:1,C.A", lcov);
        Assert.Contains("FNDA:0,C.B", lcov);
        Assert.Contains("FNF:2\nFNH:1", lcov);
        Assert.EndsWith("end_of_record\n", lcov);

        var json = System.Text.Json.JsonDocument.Parse(CoverageReports.Render(coverage, CoverageFormat.Json)).RootElement;
        Assert.Equal(50, json.GetProperty("percent").GetInt32());
        Assert.Equal("C.B", json.GetProperty("perFile").GetProperty("src/C.cs").GetProperty("uncovered")[0].GetProperty("name").GetString());

        Assert.Contains("**1/2** non-trivial methods covered (50%)", CoverageReports.Render(coverage, CoverageFormat.Markdown));

        var sarif = System.Text.Json.JsonDocument.Parse(CoverageReports.Render(coverage, CoverageFormat.Sarif)).RootElement;
        Assert.Equal("2.1.0", sarif.GetProperty("version").GetString());
        var result = Assert.Single(sarif.GetProperty("runs")[0].GetProperty("results").EnumerateArray());
        Assert.Equal("LT0003", result.GetProperty("ruleId").GetString());
        Assert.Equal(9, result.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32());
    }

    [Fact]
    public void Gate_DetectsStaleInventoryRatchetAndCompleteFiles()
    {
        using var p = new TempProject();
        p.Write("src/C.cs", Source);
        p.WriteManifest(("T.a", "impl", "src/C.cs", "L3-L7"), ("T.b", "impl", "src/C.cs", "L9-L9"));
        MethodInventory.Write(p.Config, MethodInventory.Build(p.Config));

        var first = CoverageGate.Check(p.Config, updateBaseline: true);
        Assert.True(first.Passed, string.Join("\n", first.Errors));
        Assert.Contains("\"src/C.cs\"", p.Read("formal/method_coverage_baseline.json"));

        // Losing a law breaks both the ratchet and the complete-file rule.
        p.WriteManifest(("T.a", "impl", "src/C.cs", "L3-L7"));
        var regressed = CoverageGate.Check(p.Config);
        Assert.Contains(regressed.Errors, e => e.Contains("regressed (1 < baseline 2)"));
        Assert.Contains(regressed.Errors, e => e.Contains("marked complete but 1 methods uncovered (C.B)"));

        // Editing the source without regenerating the inventory is reported.
        p.Write("src/C.cs", Source + "\n");
        Assert.Contains(CoverageGate.Check(p.Config).Errors, e => e.Contains("inventory is stale"));
    }

    [Fact]
    public void Gate_RatchetsPerFamilyAcrossSplitParts()
    {
        var rule = new CoverageRule();
        Assert.Equal("src/Big.cs", CoverageGate.FamilyOf("src/Big.Part03.cs", rule));
        Assert.Equal("src/Big.cs", CoverageGate.FamilyOf("src/Big.cs", rule));
        Assert.Equal("src/Partner.cs", CoverageGate.FamilyOf("src/Partner.cs", rule));
    }

    [Fact]
    public void Baseline_SerialisesLikePythonJsonDumps()
    {
        var b = new CoverageBaseline();
        b.Minimum["b.cs"] = 2;
        b.Minimum["a.cs"] = 1;
        b.Complete.Add("a.cs");

        Assert.Equal("{\n \"complete\": [\n  \"a.cs\"\n ],\n \"minimum\": {\n  \"a.cs\": 1,\n  \"b.cs\": 2\n }\n}\n", b.ToJson());
        Assert.Equal("{\n \"complete\": [],\n \"minimum\": {}\n}\n", new CoverageBaseline().ToJson());
    }
}
