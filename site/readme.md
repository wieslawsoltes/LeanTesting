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
| Package | NuGet | What it gives you |
|---|---|---|
| [`Lean.Testing.Tool`](articles/cli.md) | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Tool.svg)](https://www.nuget.org/packages/Lean.Testing.Tool) | the `leantesting` .NET tool: method inventory, proof coverage (Markdown, JSON, Cobertura, lcov, SARIF), ratchet gate, source contracts, verbatim file splitting |
| [`Lean.Testing.Analyzers`](articles/analyzers.md) | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Analyzers.svg)](https://www.nuget.org/packages/Lean.Testing.Analyzers) | Roslyn analyzers and a source generator: `[LeanLaw]` checked at compile time, uncovered-method diagnostics, a typed `LeanLaws` catalog |
| [`Lean.Testing.Xunit`](articles/xunit.md) / `Lean.Testing.Xunit.V3` | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Xunit.svg)](https://www.nuget.org/packages/Lean.Testing.Xunit)<br>[![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Xunit.V3.svg)](https://www.nuget.org/packages/Lean.Testing.Xunit.V3) | `[LeanVectors]` theory data, `[VerifiesLaw]` traits, `LeanAssert` |
| [`Lean.Testing.Testing`](articles/differential-testing.md) | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Testing.svg)](https://www.nuget.org/packages/Lean.Testing.Testing) | the Lean oracle client and differential testing, framework-neutral |
| [`Lean.Testing.CodeAnalysis`](articles/coverage.md) | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.CodeAnalysis.svg)](https://www.nuget.org/packages/Lean.Testing.CodeAnalysis) | the library behind all of the above |
| [Lean package](articles/lean-package.md) | Lake | `LawEntry`, the kernel-axiom auditor, the JSON-lines oracle server and vector export |

New to Lean? Read [Lean 4 for .NET developers](articles/lean-for-dotnet.md) for what proofs are and what they
solve for C# code bases. Then start with [Getting started](articles/getting-started.md), or read
[how the pieces fit together](articles/architecture.md).
