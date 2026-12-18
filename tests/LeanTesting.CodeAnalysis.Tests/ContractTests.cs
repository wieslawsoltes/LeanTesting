using Xunit;

namespace LeanTesting.CodeAnalysis.Tests;

public class ContractTests
{
    private static readonly HashSet<string> s_laws = new() { "T.law" };

    private static IReadOnlyList<string> Check(string source, params SourceContract[] contracts)
        => ContractChecker.Check(contracts, s_laws, f => f == "a.cs" ? source : null);

    [Fact]
    public void Contract_MatchesAcrossLinesIgnoringLineComments()
        => Assert.Empty(Check("int x = 1;\n// int x = 2;\nreturn\n  x;", new SourceContract("a.b", "a.cs", @"int x = (\d);.*return\s+x;", "T.law", "1")));

    [Fact]
    public void Contract_ReportsEveryKindOfViolation()
    {
        var errors = Check(
            "int x = 3;",
            new SourceContract("a.b", "a.cs", @"int x = (\d);", "T.law", "1"),
            new SourceContract("a.b", "a.cs", "absent", "T.law", null),
            new SourceContract("Bad-Id", "a.cs", "int", "T.missing", null),
            new SourceContract("a.c", "missing.cs", "int", "T.law", null));

        Assert.Contains("a.b: expected '1', found '3'", errors);
        Assert.Contains("a.b: duplicate id", errors);
        Assert.Contains("a.b: pattern not found in a.cs", errors);
        Assert.Contains("Bad-Id: id must be dotted lowercase snake_case", errors);
        Assert.Contains("Bad-Id: law T.missing not in laws-manifest", errors);
        Assert.Contains("a.c: missing file missing.cs", errors);
    }

    [Fact]
    public void Check_ReadsConfiguredFiles()
    {
        using var p = new TempProject();
        p.Write("src/A.cs", "const int Limit = 64;");
        p.WriteManifest(("T.limit", "impl", "src/A.cs", "L1-L1"));
        p.Write("formal/contracts.json", """{ "contracts": [ { "id": "a.limit", "file": "src/A.cs", "pattern": "Limit = (\\d+);", "expected": "64", "law": "T.limit" } ] }""");

        Assert.Empty(ContractChecker.Check(p.Config));
        p.Write("src/A.cs", "const int Limit = 65;");
        Assert.Equal(new[] { "a.limit: expected '64', found '65'" }, ContractChecker.Check(p.Config));
    }
}
