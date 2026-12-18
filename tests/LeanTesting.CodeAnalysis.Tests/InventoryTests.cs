using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace LeanTesting.CodeAnalysis.Tests;

public class InventoryTests
{
    [Fact]
    public void CountDecisions_CountsBranchesLoopsAndShortCircuits()
    {
        var body = CSharpSyntaxTree.ParseText("""
            class C { int M(int x, string? s) {
              if (x > 0 && x < 10) return 1;
              for (var i = 0; i < x; i++) { }
              var y = s ?? "";
              return x switch { 1 => 2, _ => x > 3 ? 4 : 5 };
            } }
            """).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Single().Body!;

        // if, &&, for, ??, two switch arms, ?:
        Assert.Equal(7, MethodInventory.CountDecisions(body));
    }

    [Fact]
    public void CountDecisions_SkipsNestedLocalFunctions()
    {
        var method = CSharpSyntaxTree.ParseText("""
            class C { int M(int x) {
              if (x > 0) return 1;
              int Local(int y) { if (y > 0) return 1; while (y < 0) y++; return y; }
              return Local(x);
            } }
            """).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Single();

        Assert.Equal(1, MethodInventory.CountDecisions(method.Body!));
    }

    [Fact]
    public void Analyse_NamesEveryMethodLikeMember()
    {
        using var p = new TempProject();
        p.Write("src/Box.cs", """
            namespace N;
            public sealed class Box
            {
                public Box(int w) { Width = w > 0 ? w : 0; }
                public int Width { get; set { field = value < 0 ? 0 : value; } }
                public int Area => Width * Width;
                public int this[int i] { get => i == 0 ? Width : 0; }
                public static Box operator +(Box a, Box b) => new(a.Width + b.Width);
                public static implicit operator int(Box b) => b.Width;
                public event System.EventHandler? Changed { add { } remove { } }
                public int Twice(int x) { int Local(int y) => y * 2; return Local(x); }
            }
            """);

        var file = MethodInventory.Analyse(p.Config, "src/Box.cs");
        var names = file.Methods.Select(m => m.Name).ToList();

        Assert.Contains("Box.Box.ctor", names);
        Assert.Contains("Box.Width.set", names);
        Assert.Contains("Box.Area.get", names);
        Assert.Contains("Box.this[].get", names);
        Assert.Contains("Box.op_+", names);
        Assert.Contains("Box.op_implicit", names);
        Assert.Contains("Box.Changed.add", names);
        Assert.Contains("Box.Twice.Local", names);
        Assert.Equal(1, file.Methods.Single(m => m.Name == "Box.Box.ctor").Decisions);
        Assert.Equal(4, file.Methods.Single(m => m.Name == "Box.Box.ctor").Start);
        Assert.Equal(64, file.Sha256.Length);
    }

    [Fact]
    public void ProductionFiles_HonoursRootsIncludeAndExclude()
    {
        using var p = new TempProject();
        p.Write("src/A.cs", "class A {}");
        p.Write("src/obj/Gen.cs", "class G {}");
        p.Write("src/Sub/B.cs", "class B {}");
        p.Write("src/Sub/B.g.cs", "class Bg {}");
        p.Write("other/C.cs", "class C {}");
        p.Write("leantesting.json", """{ "sources": { "roots": ["src"], "exclude": ["**/obj/**", "**/*.g.cs"] } }""");

        Assert.Equal(new[] { "src/A.cs", "src/Sub/B.cs" }, MethodInventory.ProductionFiles(p.Config));
    }

    [Fact]
    public void ProductionFiles_ReadsUnitManifestAndExcludedFiles()
    {
        using var p = new TempProject();
        p.Write("lib/One/A.cs", "class A {}");
        p.Write("lib/One/Skip.cs", "class S {}");
        p.Write("lib/Two/B.cs", "class B {}");
        p.Write("units.json", """{ "units": [ { "path": "lib/One" }, { "path": "lib/Two" } ], "excludedFiles": { "lib/One/Skip.cs": "generated" } }""");
        p.Write("leantesting.json", """{ "sources": { "manifest": "units.json" } }""");

        Assert.Equal(new[] { "lib/One/A.cs", "lib/Two/B.cs" }, MethodInventory.ProductionFiles(p.Config));
    }

    [Fact]
    public void WriteAndRead_RoundTrip()
    {
        using var p = new TempProject();
        p.Write("src/A.cs", "class A { int M(int x) { return x > 0 ? 1 : 0; } }");
        var files = MethodInventory.Build(p.Config);
        MethodInventory.Write(p.Config, files);

        var read = MethodInventory.Read(p.Config.Resolve(p.Config.Inventory));

        Assert.Equal(files.Single().Sha256, read.Single().Sha256);
        Assert.Equal(files.Single().Methods, read.Single().Methods);
    }

    [Fact]
    public void ContentHash_IgnoresCrlfLineEndings()
    {
        var lf = System.Text.Encoding.UTF8.GetBytes("class A\n{\n}\n");
        var crlf = System.Text.Encoding.UTF8.GetBytes("class A\r\n{\r\n}\r\n");

        Assert.Equal(MethodInventory.Sha256(lf), MethodInventory.ContentHash(lf));
        Assert.Equal(MethodInventory.ContentHash(lf), MethodInventory.ContentHash(crlf));
        Assert.NotEqual(MethodInventory.ContentHash(lf), MethodInventory.ContentHash(System.Text.Encoding.UTF8.GetBytes("class B\n{\n}\n")));
    }

    [Theory]
    [InlineData("**/*.cs", "src/a/b.cs", true)]
    [InlineData("**/*.cs", "b.cs", true)]
    [InlineData("src/*.cs", "src/a/b.cs", false)]
    [InlineData("**/obj/**", "src/obj/x/y.cs", true)]
    [InlineData("src/?.cs", "src/a.cs", true)]
    [InlineData("src/?.cs", "src/ab.cs", false)]
    public void Glob_Matches(string glob, string path, bool expected) => Assert.Equal(expected, Glob.IsMatch(glob, path));
}
