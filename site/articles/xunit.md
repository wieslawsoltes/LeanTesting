---
title: "xUnit integration"
---

# xUnit integration

```xml
<PackageReference Include="Soltes.LeanTesting.Xunit" Version="0.2.0" />      <!-- xUnit v2 -->
<PackageReference Include="Soltes.LeanTesting.Xunit.V3" Version="0.2.0" />   <!-- xUnit v3 (xunit.v3 3.x) -->
<PackageReference Include="Soltes.LeanTesting.Xunit.V4" Version="0.2.0" />   <!-- xUnit v4 (xunit.v3 4.x) -->
```

All three packages expose the same API in the `LeanTesting.Xunit` namespace. xUnit v4 ships under
the `xunit.v3` package IDs as versions 4.x; `Soltes.LeanTesting.Xunit.V4` is built against them.

xUnit v4 makes test projects Microsoft.Testing.Platform applications by default, and the .NET 10
SDK no longer runs those through the classic `dotnet test` (VSTest) path ("Testing with VSTest
target is no longer supported by Microsoft.Testing.Platform"). Either opt the repository into the
new `dotnet test` experience in `global.json`:

```json
{ "test": { "runner": "Microsoft.Testing.Platform" } }
```

or keep the project on VSTest:

```xml
<PropertyGroup>
  <IsTestingPlatformApplication>false</IsTestingPlatformApplication>
</PropertyGroup>
``` The test project finds
`leantesting.json` above its output directory.

## Replaying conformance vectors

```csharp
[Theory, LeanVectors("clamp")]
public void Clamp_matches_the_model(LeanVector v)
    => Assert.Equal(v.Int("result"), Calc.Clamp((int)v.Int("lo"), (int)v.Int("hi"), (int)v.Int("x")));
```

Every row is its own test case (`clamp[0]`, `clamp[1]`, …). `LeanVector` offers `Int`, `Str`,
`Bool`, `Rational` (for `"num/den"` strings), `Get<T>` and the raw `Element`. Use `File = "…"` to
read another vector file.

## Linking tests to theorems

```csharp
[Fact, VerifiesLaw("MyProofs.Calc.clamp_within")]
public void Clamp_never_leaves_the_range() { … }
```

adds the trait `LeanLaw=MyProofs.Calc.clamp_within`, so you can run every test of one theorem:

```bash
dotnet test --filter "LeanLaw=MyProofs.Calc.clamp_within"
```

## Project assertions

```csharp
[Fact]
public void Proofs_are_complete_and_fresh()
{
    LeanAssert.InventoryIsFresh();
    LeanAssert.CoverageGatePasses();
    LeanAssert.ContractsHold();
    LeanAssert.ProofCoverageAtLeast(100);
    LeanAssert.LawExists("MyProofs.Calc.clamp_within");
}
```

`LeanAssert.Close(expected, actual, tolerance)` compares rationals replayed in floating point with
a relative tolerance. `LeanAssert.AgreesWithOracle` and `MatchesOracle` are described in
[Differential testing](differential-testing.md).
