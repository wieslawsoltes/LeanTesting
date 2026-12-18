---
title: "Differential testing with a Lean oracle"
---

# Differential testing with a Lean oracle

Vectors check the cases someone exported. An *oracle* checks any input: the executable Lean model
runs as a child process, and tests compare the C# implementation with it on generated inputs.

## Lean side

```lean
import LeanTesting.Oracle

def handlers : List LeanTesting.Oracle.Handler :=
  [⟨"clamp", fun args => do
      let lo ← args.getObjValAs? Int "lo"
      let hi ← args.getObjValAs? Int "hi"
      let x ← args.getObjValAs? Int "x"
      return Lean.toJson (MyProofs.Calc.clamp lo hi x)⟩]

def main : IO Unit := LeanTesting.Oracle.serve handlers
```

```toml
[[lean_exe]]
name = "my_oracle"
root = "MyProofs.OracleMain"
```

`lake build my_oracle` produces `.lake/build/bin/my_oracle`.

## .NET side

```csharp
public sealed class ClampOracle : LeanOracleFixture
{
    protected override string ExecutableName => "my_oracle";
}

public class ClampTests : IClassFixture<ClampOracle>
{
    private readonly ClampOracle _oracle;
    public ClampTests(ClampOracle oracle) => _oracle = oracle;

    [Fact]
    public void Clamp_agrees_with_the_model()
    {
        var oracle = _oracle.Oracle ?? throw new InvalidOperationException(_oracle.UnavailableReason);
        var inputs = LeanDifferential.Integers(1000, -10_000, 10_000)
            .Select(x => new { Lo = -100, Hi = 100, X = x });
        LeanAssert.AgreesWithOracle(oracle, "clamp", inputs, i => Calc.Clamp(i.Lo, i.Hi, i.X));
    }
}
```

Inputs are sent as camelCase JSON objects; results are compared structurally as JSON. A failure
lists the first disagreements:

```
2 disagreement(s) with the Lean model 'clamp':
  input {"lo":0,"hi":10,"x":12}: Lean 10, C# 12
```

`LeanOracleFixture` uses the built executable when it exists. Override `AllowLake` to fall back
to `lake exe` (slower, needs elan). Without either, `Oracle` is `null`; skip the test locally and
set an environment variable in CI to make a missing oracle fail (the repository's own tests use
`LEANTESTING_REQUIRE_ORACLE=1`).

`LeanOracle.Start`, `StartLake` and `Call<T>` can be used without any test framework, and
`LeanDifferential.Compare` returns the disagreements instead of asserting.
