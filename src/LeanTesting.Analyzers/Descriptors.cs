using Microsoft.CodeAnalysis;

namespace LeanTesting.Analyzers;

internal static class Descriptors
{
    private const string Category = "LeanTesting";
    private const string HelpBase = "https://wieslawsoltes.github.io/LeanTesting/articles/analyzers.html#";

    public static readonly DiagnosticDescriptor UnknownLaw = new(
        "LT0001",
        "Unknown Lean law",
        "'{0}' is not a registered, audited law in the laws manifest",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The theorem named by [LeanLaw] must appear in the laws manifest written by LeanTesting.Audit.",
        helpLinkUri: HelpBase + "lt0001");

    public static readonly DiagnosticDescriptor NotAnchored = new(
        "LT0002",
        "Lean law is not anchored to this member",
        "Law '{0}' is anchored to {1}, which does not cover '{2}' (lines {3}-{4})",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A [LeanLaw] annotation must point at a law whose source anchor covers the annotated member, so that the code and the proof cannot drift apart silently.",
        helpLinkUri: HelpBase + "lt0002");

    public static readonly DiagnosticDescriptor Uncovered = new(
        "LT0003",
        "Method is not covered by a Lean law",
        "'{0}' has {1} decision point(s) but no Lean implementation law covers lines {2}-{3}",
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "Reported for files that have at least one anchored law (or every file when LeanTestingCoverAllFiles is true). Raise the severity in .editorconfig to enforce full proof coverage.",
        helpLinkUri: HelpBase + "lt0003");

    public static readonly DiagnosticDescriptor NoManifest = new(
        "LT0004",
        "No Lean laws manifest",
        "[LeanLaw] cannot be checked: no laws-manifest.json is passed as an AdditionalFiles item",
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "Build the Lean suite (LeanTesting.Audit write) or set LeanTestingLawsManifest so the analyzer can check annotations.",
        helpLinkUri: HelpBase + "lt0004");
}
