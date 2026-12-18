using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace LeanTesting.CodeAnalysis.Tests;

public class SplitTests
{
    private static string BigSource()
    {
        var sb = new StringBuilder("using System;\n\nnamespace N;\n\ninternal static class Big\n{\n");
        for (var i = 0; i < 40; i++)
        {
            sb.Append($"    // method {i}\n    public static int M{i}(int x)\n    {{\n        return x > {i} ? x : {i};\n    }}\n\n");
        }

        return sb.Append("}\n").ToString();
    }

    [Fact]
    public void Split_MovesMembersVerbatimAndRecordsTheLineMap()
    {
        using var p = new TempProject();
        var source = BigSource();
        p.Write("src/Big.cs", source);

        var result = FileSplitter.Split(p.Config, "src/Big.cs", maxLines: 100, targetLines: 60, write: true);

        Assert.Null(result.SkippedReason);
        Assert.NotEmpty(result.NewFiles);
        Assert.All(result.NewFiles, f => Assert.Matches(@"src/Big\.Part\d\d\.cs$", f));
        var all = new[] { "src/Big.cs" }.Concat(result.NewFiles).Select(p.Read).ToList();
        Assert.All(all, text => Assert.Contains("partial class Big", text));
        var methods = all.SelectMany(t => CSharpSyntaxTree.ParseText(t).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            .Select(m => m.ToString()).ToList();
        Assert.Equal(40, methods.Count);
        Assert.Equal(40, methods.Distinct().Count());

        var originalLines = source.Split('\n');
        foreach (var move in result.Moves)
        {
            var newLines = p.Read(move.NewFile).Split('\n');
            for (var line = move.OldStart; line <= move.OldEnd; line++)
            {
                if (originalLines[line - 1].Contains("class Big", StringComparison.Ordinal))
                {
                    continue;
                }

                Assert.Equal(originalLines[line - 1], newLines[move.NewStart + (line - move.OldStart) - 1]);
            }
        }
    }

    [Fact]
    public void Split_SkipsSmallFilesAndDoesNotWriteOnDryRun()
    {
        using var p = new TempProject();
        p.Write("src/Big.cs", BigSource());

        Assert.Equal("small", FileSplitter.Split(p.Config, "src/Big.cs", maxLines: 10_000, targetLines: 60, write: false).SkippedReason);
        var dry = FileSplitter.Split(p.Config, "src/Big.cs", maxLines: 100, targetLines: 60, write: false);
        Assert.NotEmpty(dry.NewFiles);
        Assert.All(dry.NewFiles, f => Assert.False(File.Exists(Path.Combine(p.Root, f))));
    }

    [Fact]
    public void Map_FollowsTheMovedRange()
    {
        var moves = new[]
        {
            new LineMove("a.cs", 1, 50, "a.cs", 1),
            new LineMove("a.cs", 51, 120, "a.Part01.cs", 7),
        };

        Assert.Equal(("a.Part01.cs", 17, 27), AnchorRemapper.Map(moves, "a.cs", 61, 71));
        Assert.Equal(("a.cs", 10, 20), AnchorRemapper.Map(moves, "a.cs", 10, 20));
        Assert.Equal(("a.cs", 45, 50), AnchorRemapper.Map(moves, "a.cs", 45, 60));
        Assert.Null(AnchorRemapper.Map(moves, "b.cs", 1, 2));
    }

    [Fact]
    public void Remap_RewritesLeanAnchorsAndContractsAfterASplit()
    {
        using var p = new TempProject();
        p.Write("src/Big.cs", BigSource());
        // M30 sits near the end of the file, so it moves into a part file.
        var m30 = BigSource().Split('\n').ToList().FindIndex(l => l.Contains("M30(", StringComparison.Ordinal)) + 1;
        p.Write("formal/Proofs/Big.lean", $$"""
            def laws : List LawEntry :=
              let f := "src/Big.cs"
              [ ⟨``m30_law, .impl, "Big", f, "L{{m30}}-L{{m30 + 3}}", [], "M30."⟩ ]
            """);
        p.Write("formal/contracts.json", """{ "contracts": [ { "id": "big.m30", "file": "src/Big.cs", "pattern": "x > 30 \\? x : 30", "law": "T.m30" } ] }""");

        var split = FileSplitter.Split(p.Config, "src/Big.cs", maxLines: 100, targetLines: 60, write: true);
        var changed = AnchorRemapper.RemapLean(p.Config, split.Moves);
        var contracts = AnchorRemapper.RemapContracts(p.Config, new[] { split });

        Assert.Equal(1, changed);
        Assert.Equal(1, contracts);
        var lean = p.Read("formal/Proofs/Big.lean");
        var target = split.NewFiles.Single(f => p.Read(f).Contains("M30(", StringComparison.Ordinal));
        Assert.Contains($"\"{target}\"", lean);
        Assert.DoesNotContain("let f :=", lean);
        var newLine = p.Read(target).Split('\n').ToList().FindIndex(l => l.Contains("M30(", StringComparison.Ordinal)) + 1;
        Assert.Contains($"\"L{newLine}-L{newLine + 3}\"", lean);
        Assert.Contains(target, p.Read("formal/contracts.json"));
    }
}
