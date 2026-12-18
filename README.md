<p align="center"><img src="https://raw.githubusercontent.com/wieslawsoltes/LeanTesting/main/assets/logo-256.png" alt="LeanTesting logo" width="128" height="128"></p>

# LeanTesting

**Lean 4 proofs for .NET code.** LeanTesting connects a C# code base to a Lean 4 proof suite and
keeps them in step: every method with branches is linked to a kernel-checked theorem, the compiler
and CI check the links, and tests replay and fuzz the code against the executable Lean models.

[![CI](https://github.com/wieslawsoltes/LeanTesting/actions/workflows/ci.yml/badge.svg)](https://github.com/wieslawsoltes/LeanTesting/actions/workflows/ci.yml)
Documentation: <https://wieslawsoltes.github.io/LeanTesting/>

| Package | NuGet | Purpose |
|---|---|---|
| `Lean.Testing.Tool` | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Tool.svg)](https://www.nuget.org/packages/Lean.Testing.Tool) [![Downloads](https://img.shields.io/nuget/dt/Lean.Testing.Tool.svg)](https://www.nuget.org/packages/Lean.Testing.Tool) | `leantesting` .NET tool: Roslyn method inventory, proof coverage (Markdown, JSON, Cobertura, lcov, SARIF), ratchet gate, source contracts, verbatim file splitting with anchor remapping |
| `Lean.Testing.Analyzers` | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Analyzers.svg)](https://www.nuget.org/packages/Lean.Testing.Analyzers) [![Downloads](https://img.shields.io/nuget/dt/Lean.Testing.Analyzers.svg)](https://www.nuget.org/packages/Lean.Testing.Analyzers) | compile-time checks of `[LeanLaw]` annotations (LT0001, LT0002), uncovered-method diagnostics (LT0003), generated `LeanLaws` catalog |
| `Lean.Testing.Xunit` / `Lean.Testing.Xunit.V3` | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Xunit.svg)](https://www.nuget.org/packages/Lean.Testing.Xunit) [![Downloads](https://img.shields.io/nuget/dt/Lean.Testing.Xunit.svg)](https://www.nuget.org/packages/Lean.Testing.Xunit)<br>[![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Xunit.V3.svg)](https://www.nuget.org/packages/Lean.Testing.Xunit.V3) [![Downloads](https://img.shields.io/nuget/dt/Lean.Testing.Xunit.V3.svg)](https://www.nuget.org/packages/Lean.Testing.Xunit.V3) | `[LeanVectors]` theory data (one case per Lean-exported row), `[VerifiesLaw]` traits, `LeanAssert` |
| `Lean.Testing.Testing` | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.Testing.svg)](https://www.nuget.org/packages/Lean.Testing.Testing) [![Downloads](https://img.shields.io/nuget/dt/Lean.Testing.Testing.svg)](https://www.nuget.org/packages/Lean.Testing.Testing) | framework-neutral vectors, exact rationals, Lean oracle client and differential testing |
| `Lean.Testing.CodeAnalysis` | [![NuGet](https://img.shields.io/nuget/v/Lean.Testing.CodeAnalysis.svg)](https://www.nuget.org/packages/Lean.Testing.CodeAnalysis) [![Downloads](https://img.shields.io/nuget/dt/Lean.Testing.CodeAnalysis.svg)](https://www.nuget.org/packages/Lean.Testing.CodeAnalysis) | the library behind the tool, analyzers and test helpers |
| Lean package (`lean/`) | Lake: `git` + `subDir = "lean"` | `LawEntry`, the kernel-axiom auditor that writes the laws manifest, a JSON-lines oracle server, vector export |

```bash
dotnet tool install -g Lean.Testing.Tool
leantesting init
leantesting inventory
leantesting verify
```

```csharp
[LeanLaw(LeanLaws.MyProofs.Calc.clamp_within)]          // checked at compile time
public static int Clamp(int lo, int hi, int x) { … }

[Theory, LeanVectors("clamp"), VerifiesLaw("MyProofs.Calc.clamp_within")]
public void Clamp_matches_the_model(LeanVector v)
    => Assert.Equal(v.Int("result"), Calc.Clamp((int)v.Int("lo"), (int)v.Int("hi"), (int)v.Int("x")));
```

The repository dogfoods itself: `samples/Calculator` is modelled by `lean/LeanTestingExample`,
its build fails on drift (LT0002/LT0003 are errors there), and the tests replay vectors and
differential-test it against the Lean oracle on random inputs.

## Building

The documentation site lives in `site/` and is built with [Lunet](https://lunet.io):

```bash
dotnet tool install -g lunet
cd site && lunet serve
```

## Building the code

```bash
dotnet build LeanTesting.slnx -c Release
cd lean && lake build && lake exe leantesting_example_audit write && cd ..
LEANTESTING_REQUIRE_ORACLE=1 dotnet test LeanTesting.slnx -c Release
```

Releases are published to nuget.org from `v*` tags with trusted publishing (see
[Publishing](https://wieslawsoltes.github.io/LeanTesting/articles/publishing.html)).

## License

MIT
