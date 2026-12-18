using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LeanTesting;

/// <summary>
/// Which syntax nodes count as methods, how they are named, and how decision points are counted.
/// Shared by the method inventory (LeanTesting.CodeAnalysis) and the analyzer (LeanTesting.Analyzers)
/// so both apply exactly the same rule.
/// </summary>
internal static class MethodShapes
{
    /// <summary>The qualified name and body of a method-like node, or nulls.</summary>
    public static (string? Name, SyntaxNode? Body) Describe(SyntaxNode node)
    {
        switch (node)
        {
            case MethodDeclarationSyntax m:
                return (Qualify(m, m.Identifier.Text), (SyntaxNode?)m.Body ?? m.ExpressionBody);
            case ConstructorDeclarationSyntax c:
                return (Qualify(c, c.Identifier.Text + ".ctor"), (SyntaxNode?)c.Body ?? c.ExpressionBody);
            case LocalFunctionStatementSyntax l:
                return (Qualify(l, l.Identifier.Text), (SyntaxNode?)l.Body ?? l.ExpressionBody);
            case OperatorDeclarationSyntax o:
                return (Qualify(o, "op_" + o.OperatorToken.Text), (SyntaxNode?)o.Body ?? o.ExpressionBody);
            case ConversionOperatorDeclarationSyntax co:
                return (Qualify(co, "op_" + co.ImplicitOrExplicitKeyword.Text), (SyntaxNode?)co.Body ?? co.ExpressionBody);
            case AccessorDeclarationSyntax a:
                return (Qualify(a, AccessorOwner(a) + "." + a.Keyword.Text), (SyntaxNode?)a.Body ?? a.ExpressionBody);
            case PropertyDeclarationSyntax p when p.ExpressionBody is not null:
                return (Qualify(p, p.Identifier.Text + ".get"), p.ExpressionBody);
            default:
                return (null, null);
        }
    }

    private static string AccessorOwner(AccessorDeclarationSyntax a)
    {
        switch (a.Parent?.Parent)
        {
            case PropertyDeclarationSyntax p:
                return p.Identifier.Text;
            case IndexerDeclarationSyntax:
                return "this[]";
            case EventDeclarationSyntax e:
                return e.Identifier.Text;
            default:
                return "member";
        }
    }

    private static string Qualify(SyntaxNode node, string name)
    {
        var parts = new List<string> { name };
        for (var p = node.Parent; p is not null; p = p.Parent)
        {
            switch (p)
            {
                case BaseTypeDeclarationSyntax t:
                    parts.Insert(0, t.Identifier.Text);
                    break;
                case LocalFunctionStatementSyntax lf:
                    parts.Insert(0, lf.Identifier.Text);
                    break;
                case MethodDeclarationSyntax md:
                    parts.Insert(0, md.Identifier.Text);
                    break;
            }
        }

        return string.Join(".", parts);
    }

    /// <summary>Counts decision points in a body, not descending into nested local functions.</summary>
    public static int CountDecisions(SyntaxNode body)
    {
        var n = 0;
        foreach (var d in body.DescendantNodesAndSelf(x => x == body || x is not LocalFunctionStatementSyntax))
        {
            switch (d)
            {
                case IfStatementSyntax:
                case WhileStatementSyntax:
                case DoStatementSyntax:
                case ForStatementSyntax:
                case ForEachStatementSyntax:
                case CatchClauseSyntax:
                case ConditionalExpressionSyntax:
                case CaseSwitchLabelSyntax:
                case CasePatternSwitchLabelSyntax:
                case SwitchExpressionArmSyntax:
                    n++;
                    break;
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.LogicalAndExpression) ||
                                                  b.IsKind(SyntaxKind.LogicalOrExpression) ||
                                                  b.IsKind(SyntaxKind.CoalesceExpression):
                    n++;
                    break;
            }
        }

        return n;
    }

    /// <summary>The coverage rule with its default parameters (see CoverageRule).</summary>
    public static bool Covers(int lawStart, int lawEnd, int start, int end, double minOverlap = 0.5, int maxLengthFactor = 2, int maxLengthSlack = 10)
    {
        var length = end - start + 1;
        var overlap = System.Math.Min(lawEnd, end) - System.Math.Max(lawStart, start) + 1;
        return overlap >= minOverlap * length && lawEnd - lawStart + 1 <= maxLengthFactor * length + maxLengthSlack;
    }
}
