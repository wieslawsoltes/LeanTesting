; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
LT0001 | LeanTesting | Warning | LeanLawAnalyzer, [LeanLaw] names a theorem that is not in the laws manifest
LT0002 | LeanTesting | Warning | LeanLawAnalyzer, [LeanLaw] theorem is not anchored to the annotated member
LT0003 | LeanTesting | Info | LeanLawAnalyzer, method with decision points has no covering Lean law
LT0004 | LeanTesting | Info | LeanLawAnalyzer, [LeanLaw] used but no laws manifest is available
