---
title: "Getting started"
---

# Getting started

This walk-through links one C# method to a Lean theorem, then lets the compiler, the test suite
and CI check the link. The repository's `samples/Calculator` and `lean/LeanTestingExample` are the
finished version.

## 1. Install

```bash
dotnet tool install -g Soltes.LeanTesting.Tool
```

In the projects you prove:

```xml
<PackageReference Include="Soltes.LeanTesting.Analyzers" Version="0.2.0" PrivateAssets="all" />
```

In the test project (xUnit v2; use `Soltes.LeanTesting.Xunit.V3` for xUnit v3 or `Soltes.LeanTesting.Xunit.V4` for xUnit v4):

```xml
<PackageReference Include="Soltes.LeanTesting.Xunit" Version="0.2.0" />
```

Lean 4 is installed with [elan](https://github.com/leanprover/elan). Add the Lean package to your
proof project's `lakefile.toml`:

```toml
[[require]]
name = "LeanTesting"
git = "https://github.com/wieslawsoltes/LeanTesting"
rev = "main"
subDir = "lean"
```

## 2. Configure

```bash
leantesting init
```

writes `leantesting.json` at the repository root. Point it at your Lean project and sources
(see [Configuration](configuration.md)):

```json
{
  "leanDirectory": "formal",
  "sources": { "roots": [ "src" ] },
  "lawsManifest": "formal/build/laws-manifest.json"
}
```

## 3. Model the code and register a law

```csharp
public static int Clamp(int lo, int hi, int x)   // src/Calc.cs, lines 7-21
{
    if (x < lo) { return lo; }
    if (x > hi) { return hi; }
    return x;
}
```

```lean
import LeanTesting.LawEntry

namespace MyProofs.Calc

def clamp (lo hi x : Int) : Int := if x < lo then lo else if hi < x then hi else x

theorem clamp_within (lo hi x : Int) (h : lo ≤ hi) : lo ≤ clamp lo hi x ∧ clamp lo hi x ≤ hi := by
  unfold clamp; split <;> (try split) <;> omega

open LeanTesting in
def laws : List LawEntry :=
  [ ⟨``clamp_within, .impl, "Calc", "src/Calc.cs", "L7-L21", [], "Clamp stays within [lo, hi]."⟩ ]

end MyProofs.Calc
```

The double-backtick name makes a renamed theorem a compile error. Aggregate every module's
`laws` into one list and audit it ([The Lean package](lean-package.md)):

```lean
import LeanTesting.Audit
import MyProofs.Registry

def main (args : List String) : IO UInt32 :=
  LeanTesting.Audit.run { suite := `MyProofs } MyProofs.Registry.allLaws args
```

```bash
cd formal && lake build && lake env lean --run Audit.lean write
```

The auditor checks that every law is a theorem, is registered once and uses only the standard
axioms (no `sorry`), then writes `build/laws-manifest.json`.

## 4. Check coverage

```bash
leantesting inventory          # Roslyn method inventory with decision points
leantesting gate --update-baseline
leantesting verify             # inventory freshness + gate + contracts, for CI
```

## 5. Annotate and test

```csharp
[LeanLaw(LeanLaws.MyProofs.Calc.clamp_within)]
public static int Clamp(int lo, int hi, int x) { … }
```

The analyzer reports `LT0002` if the theorem's anchor stops covering `Clamp`, and the generated
`LeanLaws` catalog turns a renamed theorem into a compile error.

```csharp
[Theory, LeanVectors("clamp")]
[VerifiesLaw("MyProofs.Calc.clamp_within")]
public void Clamp_matches_the_model(LeanVector v)
    => Assert.Equal(v.Int("result"), Calc.Clamp((int)v.Int("lo"), (int)v.Int("hi"), (int)v.Int("x")));
```

Next: [differential testing](differential-testing.md) against the executable Lean model, and
[CI recipes](ci.md).
