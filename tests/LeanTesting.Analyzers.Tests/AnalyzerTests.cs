using Microsoft.CodeAnalysis;
using Xunit;

namespace LeanTesting.Analyzers.Tests;

public class AnalyzerTests
{
    // Line numbers matter: Clamp spans lines 5-11, Sign spans 13-13, Plain spans 15-15.
    private const string Source = """
        using LeanTesting;

        public static class Calc
        {
            [LeanLaw("P.clamp_within")]
            public static int Clamp(int lo, int hi, int x)
            {
                if (x < lo) { return lo; }
                if (x > hi) { return hi; }
                return x;
            }

            public static int Sign(int x) => x > 0 ? 1 : x < 0 ? -1 : 0;

            public static int Plain(int x) => x + 1;
        }
        """;

    [Fact]
    public void CorrectlyAnchoredLawProducesNoWarnings()
    {
        var manifest = AnalyzerHarness.Manifest(
            ("P.clamp_within", "impl", "src/Calc.cs", "L5-L11", "Clamp stays in range."),
            ("P.sign_cases", "impl", "src/Calc.cs", "L13-L13", "Sign."));

        var (diagnostics, _, _) = AnalyzerHarness.Analyze(Source, manifest);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void UnknownTheoremIsLT0001()
    {
        var (diagnostics, _, _) = AnalyzerHarness.Analyze(Source, AnalyzerHarness.Manifest(("P.other", "impl", "src/Other.cs", "L1-L2", "x")));

        var d = Assert.Single(diagnostics, d => d.Id == "LT0001");
        Assert.Contains("P.clamp_within", d.GetMessage());
        Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
    }

    [Theory]
    [InlineData("src/Other.cs", "L5-L11")]
    [InlineData("src/Calc.cs", "L40-L60")]
    [InlineData("src/Calc.cs", "-")]
    public void LawAnchoredElsewhereIsLT0002(string file, string lines)
    {
        var (diagnostics, _, _) = AnalyzerHarness.Analyze(Source, AnalyzerHarness.Manifest(("P.clamp_within", "impl", file, lines, "x")));

        var d = Assert.Single(diagnostics, d => d.Id == "LT0002");
        Assert.Contains("Calc.Clamp", d.GetMessage());
    }

    [Fact]
    public void UncoveredMethodWithDecisionsIsLT0003OnlyInAnchoredFiles()
    {
        var manifest = AnalyzerHarness.Manifest(("P.clamp_within", "impl", "src/Calc.cs", "L5-L11", "x"));

        var (diagnostics, _, _) = AnalyzerHarness.Analyze(Source, manifest);
        var d = Assert.Single(diagnostics, d => d.Id == "LT0003");
        Assert.Contains("'Calc.Sign' has 2 decision point(s)", d.GetMessage());
        Assert.Equal(DiagnosticSeverity.Info, d.Severity);

        // A file with no anchored law is out of scope unless LeanTestingCoverAllFiles is set.
        var elsewhere = AnalyzerHarness.Manifest(("P.clamp_within", "impl", "src/Other.cs", "L5-L11", "x"));
        Assert.DoesNotContain(AnalyzerHarness.Analyze(Source.Replace("[LeanLaw(\"P.clamp_within\")]", ""), elsewhere).Diagnostics, x => x.Id == "LT0003");
        var all = new Dictionary<string, string> { ["build_property.LeanTestingCoverAllFiles"] = "true" };
        Assert.Equal(2, AnalyzerHarness.Analyze(Source.Replace("[LeanLaw(\"P.clamp_within\")]", ""), elsewhere, all).Diagnostics.Count(x => x.Id == "LT0003"));
    }

    [Fact]
    public void MissingManifestIsLT0004ForAnnotations()
    {
        var (diagnostics, _, _) = AnalyzerHarness.Analyze(Source, manifest: null);

        Assert.Equal("LT0004", Assert.Single(diagnostics).Id);
    }

    [Fact]
    public void GeneratedCatalogConstantsCanBeUsedInAttributes()
    {
        var source = Source.Replace("[LeanLaw(\"P.clamp_within\")]", "[LeanLaw(LeanLaws.P.clamp_within)]");
        var manifest = AnalyzerHarness.Manifest(
            ("P.clamp_within", "impl", "src/Calc.cs", "L5-L11", "Clamp <stays> in range."),
            ("P.sign_cases", "impl", "src/Calc.cs", "L13-L13", "Sign."));

        var (diagnostics, compilation, run) = AnalyzerHarness.Analyze(source, manifest);

        Assert.Empty(diagnostics);
        var catalog = run.Results.Single().GeneratedSources.Single(s => s.HintName == "LeanLaws.g.cs").SourceText.ToString();
        Assert.Contains("public const int Count = 2;", catalog);
        Assert.Contains("public const string clamp_within = \"P.clamp_within\";", catalog);
        Assert.Contains("Clamp &lt;stays&gt; in range. (impl, src/Calc.cs:L5-L11)", catalog);
        Assert.NotNull(compilation.GetTypeByMetadataName("LeanTesting.LeanLaws+P"));
    }

    [Fact]
    public void CatalogCanBeDisabledAndRenamed()
    {
        var manifest = AnalyzerHarness.Manifest(("P.clamp_within", "impl", "src/Calc.cs", "L5-L11", "x"));
        var off = AnalyzerHarness.Analyze(Source, manifest, new Dictionary<string, string> { ["build_property.LeanTestingLawCatalog"] = "false" });
        Assert.DoesNotContain(off.Run.Results.Single().GeneratedSources, s => s.HintName == "LeanLaws.g.cs");

        var renamed = AnalyzerHarness.Analyze(Source, manifest, new Dictionary<string, string> { ["build_property.LeanTestingLawCatalogNamespace"] = "My.Proofs" });
        Assert.NotNull(renamed.Compilation.GetTypeByMetadataName("My.Proofs.LeanLaws"));
    }

    [Fact]
    public void CatalogSanitisesLeanNames()
    {
        var manifest = AnalyzerHarness.Manifest(
            ("A.A.a", "spec", "-", "-", "same name as the enclosing class"),
            ("A.class.x'", "spec", "-", "-", "keyword and prime"),
            ("A.b", "spec", "-", "-", "constant and class with one name"),
            ("A.b.c", "spec", "-", "-", "nested"),
            ("Count.Count", "spec", "-", "-", "clash with Count"));

        var (_, compilation, _) = AnalyzerHarness.Analyze("class X {}", manifest);

        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Equal("@class", LeanLawsGenerator.Identifier("class"));
        Assert.Equal("x_", LeanLawsGenerator.Identifier("x'"));
        Assert.Equal("_1st", LeanLawsGenerator.Identifier("1st"));
    }

    [Fact]
    public void MiniJsonParsesTheManifestSubset()
    {
        var value = (Dictionary<string, object?>)MiniJson.Parse("""{ "a": [1, -2.5e1, true, false, null, "x\"\u0041\n"], "b": {} }""")!;
        var array = (List<object?>)value["a"]!;
        Assert.Equal(new object?[] { 1.0, -25.0, true, false, null, "x\"A\n" }, array);
        Assert.Throws<FormatException>(() => MiniJson.Parse("{ \"a\": }"));
        Assert.Throws<FormatException>(() => MiniJson.Parse("[1] 2"));
    }
}
