using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LeanTesting.Analyzers;

/// <summary>Checks [LeanLaw] annotations and proof coverage against the laws manifest.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LeanLawAnalyzer : DiagnosticAnalyzer
{
    internal const string ManifestSuffix = "laws-manifest.json";

    private static readonly SyntaxKind[] s_methodKinds =
    {
        SyntaxKind.MethodDeclaration, SyntaxKind.ConstructorDeclaration, SyntaxKind.LocalFunctionStatement,
        SyntaxKind.OperatorDeclaration, SyntaxKind.ConversionOperatorDeclaration, SyntaxKind.GetAccessorDeclaration,
        SyntaxKind.SetAccessorDeclaration, SyntaxKind.InitAccessorDeclaration, SyntaxKind.AddAccessorDeclaration,
        SyntaxKind.RemoveAccessorDeclaration, SyntaxKind.PropertyDeclaration,
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.UnknownLaw, Descriptors.NotAnchored, Descriptors.Uncovered, Descriptors.NoManifest);

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var index = LoadIndex(start.Options.AdditionalFiles, start.CancellationToken);
            var global = start.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
            global.TryGetValue("build_property.LeanTestingRoot", out var root);
            var coverAll = global.TryGetValue("build_property.LeanTestingCoverAllFiles", out var all) &&
                           string.Equals(all, "true", StringComparison.OrdinalIgnoreCase);
            start.RegisterSyntaxNodeAction(c => AnalyzeMember(c, index, root, coverAll), s_methodKinds);
        });
    }

    internal static LawIndex? LoadIndex(ImmutableArray<AdditionalText> files, CancellationToken cancellationToken)
    {
        var manifest = files.FirstOrDefault(f => f.Path.Replace('\\', '/').EndsWith(ManifestSuffix, StringComparison.OrdinalIgnoreCase));
        var text = manifest?.GetText(cancellationToken)?.ToString();
        if (text is null)
        {
            return null;
        }

        try
        {
            return LawIndex.Parse(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static void AnalyzeMember(SyntaxNodeAnalysisContext context, LawIndex? index, string? root, bool coverAll)
    {
        var node = context.Node;
        var (name, body) = MethodShapes.Describe(node);
        var annotations = LeanLawAttributes(node, context.SemanticModel, context.CancellationToken).ToList();
        if (name is null)
        {
            // Properties with accessor bodies are analysed per accessor, but may still carry [LeanLaw].
            if (annotations.Count == 0 || node is not PropertyDeclarationSyntax)
            {
                return;
            }

            name = ((PropertyDeclarationSyntax)node).Identifier.Text;
        }

        var span = node.GetLocation().GetLineSpan();
        var start = span.StartLinePosition.Line + 1;
        var end = span.EndLinePosition.Line + 1;
        var path = node.SyntaxTree.FilePath;

        if (index is null)
        {
            foreach (var (attribute, _) in annotations)
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.NoManifest, attribute.GetLocation()));
            }

            return;
        }

        foreach (var (attribute, theorem) in annotations)
        {
            if (!index.ByTheorem.TryGetValue(theorem, out var law))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.UnknownLaw, attribute.GetLocation(), theorem));
            }
            else if (!law.HasRange || !LawIndex.IsAnchoredTo(law, path) || !MethodShapes.Covers(law.Start, law.End, start, end))
            {
                var anchor = law.HasRange ? $"{law.SourceFile}:L{law.Start}-L{law.End}" : $"{law.SourceFile} (no line range)";
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.NotAnchored, attribute.GetLocation(), theorem, anchor, name, start, end));
            }
        }

        if (body is null)
        {
            return;
        }

        var decisions = MethodShapes.CountDecisions(body);
        if (decisions < 1)
        {
            return;
        }

        var laws = index.ForDocument(path, root);
        if (laws.Count == 0 && !coverAll)
        {
            return;
        }

        if (!laws.Any(l => MethodShapes.Covers(l.Start, l.End, start, end)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.Uncovered, IdentifierLocation(node), name, decisions, start, end));
        }
    }

    private static IEnumerable<(AttributeSyntax Attribute, string Theorem)> LeanLawAttributes(SyntaxNode node, SemanticModel model, CancellationToken ct)
    {
        SyntaxList<AttributeListSyntax> lists = node switch
        {
            BaseMethodDeclarationSyntax m => m.AttributeLists,
            LocalFunctionStatementSyntax l => l.AttributeLists,
            AccessorDeclarationSyntax a => a.AttributeLists,
            PropertyDeclarationSyntax p => p.AttributeLists,
            _ => default,
        };
        foreach (var attribute in lists.SelectMany(l => l.Attributes))
        {
            var simple = attribute.Name switch
            {
                QualifiedNameSyntax q => q.Right.Identifier.Text,
                AliasQualifiedNameSyntax a => a.Name.Identifier.Text,
                SimpleNameSyntax s => s.Identifier.Text,
                _ => "",
            };
            if (simple is not ("LeanLaw" or "LeanLawAttribute"))
            {
                continue;
            }

            var argument = attribute.ArgumentList?.Arguments.FirstOrDefault();
            if (argument is null)
            {
                continue;
            }

            var constant = model.GetConstantValue(argument.Expression, ct);
            if (constant.HasValue && constant.Value is string theorem)
            {
                yield return (attribute, theorem);
            }
        }
    }

    private static Location IdentifierLocation(SyntaxNode node) => node switch
    {
        MethodDeclarationSyntax m => m.Identifier.GetLocation(),
        ConstructorDeclarationSyntax c => c.Identifier.GetLocation(),
        LocalFunctionStatementSyntax l => l.Identifier.GetLocation(),
        OperatorDeclarationSyntax o => o.OperatorToken.GetLocation(),
        AccessorDeclarationSyntax a => a.Keyword.GetLocation(),
        PropertyDeclarationSyntax p => p.Identifier.GetLocation(),
        _ => node.GetLocation(),
    };
}
