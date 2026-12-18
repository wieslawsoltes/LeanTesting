<p align="center"><img src="https://raw.githubusercontent.com/wieslawsoltes/LeanTesting/main/assets/logo-256.png" alt="LeanTesting logo" width="128" height="128"></p>

# LeanTesting

**Lean 4 proofs for .NET code.** LeanTesting connects a C# code base to a Lean 4 proof suite and
keeps them in step: every method with branches is linked to a kernel-checked theorem, the compiler
and CI check the links, and tests replay and fuzz the code against the executable Lean models.

[![CI](https://github.com/wieslawsoltes/LeanTesting/actions/workflows/ci.yml/badge.svg)](https://github.com/wieslawsoltes/LeanTesting/actions/workflows/ci.yml)
Documentation: <https://wieslawsoltes.github.io/LeanTesting/>

| Package | NuGet | Purpose |
|---|---|---|
| `Soltes.LeanTesting.Tool` | [![NuGet](https://img.shields.io/nuget/v/Soltes.LeanTesting.Tool.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Tool) [![Downloads](https://img.shields.io/nuget/dt/Soltes.LeanTesting.Tool.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Tool) | `leantesting` .NET tool: Roslyn method inventory, proof coverage (Markdown, JSON, Cobertura, lcov, SARIF), ratchet gate, source contracts, verbatim file splitting with anchor remapping |
| `Soltes.LeanTesting.Analyzers` | [![NuGet](https://img.shields.io/nuget/v/Soltes.LeanTesting.Analyzers.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Analyzers) [![Downloads](https://img.shields.io/nuget/dt/Soltes.LeanTesting.Analyzers.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Analyzers) | compile-time checks of `[LeanLaw]` annotations (LT0001, LT0002), uncovered-method diagnostics (LT0003), generated `LeanLaws` catalog |
| `Soltes.LeanTesting.Xunit` / `.Xunit.V3` / `.Xunit.V4` | [![NuGet](https://img.shields.io/nuget/v/Soltes.LeanTesting.Xunit.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Xunit) [![Downloads](https://img.shields.io/nuget/dt/Soltes.LeanTesting.Xunit.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Xunit)<br>[![NuGet](https://img.shields.io/nuget/v/Soltes.LeanTesting.Xunit.V3.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Xunit.V3) [![Downloads](https://img.shields.io/nuget/dt/Soltes.LeanTesting.Xunit.V3.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Xunit.V3)<br>[![NuGet](https://img.shields.io/nuget/v/Soltes.LeanTesting.Xunit.V4.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Xunit.V4) [![Downloads](https://img.shields.io/nuget/dt/Soltes.LeanTesting.Xunit.V4.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Xunit.V4) | for xUnit v2, v3 and v4: `[LeanVectors]` theory data (one case per Lean-exported row), `[VerifiesLaw]` traits, `LeanAssert` |
| `Soltes.LeanTesting.Testing` | [![NuGet](https://img.shields.io/nuget/v/Soltes.LeanTesting.Testing.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Testing) [![Downloads](https://img.shields.io/nuget/dt/Soltes.LeanTesting.Testing.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.Testing) | framework-neutral vectors, exact rationals, Lean oracle client and differential testing |
| `Soltes.LeanTesting.CodeAnalysis` | [![NuGet](https://img.shields.io/nuget/v/Soltes.LeanTesting.CodeAnalysis.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.CodeAnalysis) [![Downloads](https://img.shields.io/nuget/dt/Soltes.LeanTesting.CodeAnalysis.svg)](https://www.nuget.org/packages/Soltes.LeanTesting.CodeAnalysis) | the library behind the tool, analyzers and test helpers |
| Lean package (`lean/`) | Lake: `git` + `subDir = "lean"` | `LawEntry`, the kernel-axiom auditor that writes the laws manifest, a JSON-lines oracle server, vector export |

```bash
dotnet tool install -g Soltes.LeanTesting.Tool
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
