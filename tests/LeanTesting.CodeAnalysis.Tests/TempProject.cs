using System.Text;
using LeanTesting.CodeAnalysis;

namespace LeanTesting.CodeAnalysis.Tests;

/// <summary>A throw-away LeanTesting project on disk.</summary>
internal sealed class TempProject : IDisposable
{
    public TempProject()
    {
        Root = Directory.CreateTempSubdirectory("leantesting-").FullName;
        Directory.CreateDirectory(Path.Combine(Root, "src"));
        Directory.CreateDirectory(Path.Combine(Root, "formal", "build"));
    }

    public string Root { get; }

    public LeanTestingConfig Config => LeanTestingConfig.Find(Root) ?? LeanTestingConfig.Default(Root);

    public string Write(string relativePath, string text)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }

    public string Read(string relativePath) => File.ReadAllText(Path.Combine(Root, relativePath));

    public void WriteManifest(params (string Theorem, string Kind, string File, string Lines)[] laws)
    {
        var rows = laws.Select(l =>
            $"{{\"theorem\":\"{l.Theorem}\",\"kind\":\"{l.Kind}\",\"specRefs\":[],\"sourceFile\":\"{l.File}\",\"sourceLines\":\"{l.Lines}\",\"summary\":\"s\",\"quantified\":true,\"axioms\":[]}}");
        Write("formal/build/laws-manifest.json", $"{{\"suite\":\"T\",\"laws\":[{string.Join(",", rows)}]}}");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
