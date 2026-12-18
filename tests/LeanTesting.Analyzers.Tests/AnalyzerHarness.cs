using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LeanTesting.Analyzers.Tests;

internal sealed class InMemoryAdditionalText : AdditionalText
{
    private readonly string _text;

    public InMemoryAdditionalText(string path, string text)
    {
        Path = path;
        _text = text;
    }

    public override string Path { get; }

    public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(_text, Encoding.UTF8);
}

internal sealed class TestOptionsProvider : AnalyzerConfigOptionsProvider
{
    private readonly Options _options;

    public TestOptionsProvider(IReadOnlyDictionary<string, string> values) => _options = new Options(values);

    public override AnalyzerConfigOptions GlobalOptions => _options;

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _options;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _options;

    private sealed class Options : AnalyzerConfigOptions
    {
        private readonly IReadOnlyDictionary<string, string> _values;

        public Options(IReadOnlyDictionary<string, string> values) => _values = values;

        public override bool TryGetValue(string key, out string value)
        {
            if (_values.TryGetValue(key, out var v))
            {
                value = v;
                return true;
            }

            value = "";
            return false;
        }
    }
}

internal static class AnalyzerHarness
{
    public const string SourcePath = "/repo/src/Calc.cs";

    public static string Manifest(params (string Theorem, string Kind, string File, string Lines, string Summary)[] laws)
        => "{\"suite\":\"T\",\"laws\":[" + string.Join(",", laws.Select(l =>
            $"{{\"theorem\":\"{l.Theorem}\",\"kind\":\"{l.Kind}\",\"specRefs\":[],\"sourceFile\":\"{l.File}\",\"sourceLines\":\"{l.Lines}\",\"summary\":\"{l.Summary}\",\"quantified\":true,\"axioms\":[\"propext\"]}}")) + "]}";

    /// <summary>Runs the generator, then the analyzer on the generated compilation.</summary>
    public static (ImmutableArray<Diagnostic> Diagnostics, Compilation Compilation, GeneratorDriverRunResult Run) Analyze(
        string source, string? manifest, IReadOnlyDictionary<string, string>? options = null)
    {
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), path: SourcePath);
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location));
        var compilation = CSharpCompilation.Create("Test", new[] { tree }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var additional = manifest is null
            ? ImmutableArray<AdditionalText>.Empty
            : ImmutableArray.Create<AdditionalText>(new InMemoryAdditionalText("/repo/formal/build/laws-manifest.json", manifest));
        var optionsProvider = new TestOptionsProvider(options ?? new Dictionary<string, string>());

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new LeanLawsGenerator().AsSourceGenerator() }, additional, (CSharpParseOptions)tree.Options, optionsProvider);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);

        var compileErrors = output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (compileErrors.Count > 0)
        {
            throw new InvalidOperationException("Test source does not compile:\n" + string.Join("\n", compileErrors));
        }

        var analyzerOptions = new AnalyzerOptions(additional, optionsProvider);
        var diagnostics = output.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new LeanLawAnalyzer()), analyzerOptions)
            .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
        return (diagnostics, output, driver.GetRunResult());
    }
}
