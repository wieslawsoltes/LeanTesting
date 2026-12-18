---
title: "LeanTesting"
---

<p class="text-center"><img src="img/leantesting-logo.svg" alt="LeanTesting logo" width="160" height="160"></p>

# LeanTesting

**Lean 4 proofs for .NET code.** LeanTesting connects a C# code base to a Lean 4 proof suite and
keeps the two from drifting apart: every method with branches is linked to a kernel-checked
theorem, the link is checked by the compiler and by CI, and tests replay and fuzz the code against
the executable Lean models.

{.table}
| Package | What it gives you |
|---|---|
| [`LeanTesting.Tool`](articles/cli.md) | the `leantesting` .NET tool: method inventory, proof coverage (Markdown, JSON, Cobertura, lcov, SARIF), ratchet gate, source contracts, verbatim file splitting |
| [`LeanTesting.Analyzers`](articles/analyzers.md) | Roslyn analyzers and a source generator: `[LeanLaw]` checked at compile time, uncovered-method diagnostics, a typed `LeanLaws` catalog |
| [`LeanTesting.Xunit`](articles/xunit.md) / `LeanTesting.Xunit.V3` | `[LeanVectors]` theory data, `[VerifiesLaw]` traits, `LeanAssert` |
| [`LeanTesting.Testing`](articles/differential-testing.md) | the Lean oracle client and differential testing, framework-neutral |
| [`LeanTesting.CodeAnalysis`](articles/coverage.md) | the library behind all of the above |
| [Lean package](articles/lean-package.md) | `LawEntry`, the kernel-axiom auditor, the JSON-lines oracle server and vector export |

New to Lean? Read [Lean 4 for .NET developers](articles/lean-for-dotnet.md) for what proofs are and what they
solve for C# code bases. Then start with [Getting started](articles/getting-started.md), or read
[how the pieces fit together](articles/architecture.md).
