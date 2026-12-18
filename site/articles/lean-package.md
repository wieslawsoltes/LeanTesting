---
title: "The Lean package"
---

# The Lean package

The `lean/` directory of the repository is a Lake package named `LeanTesting` (Lean 4.36, core
only, no Mathlib). Require it from your proof project:

```toml
[[require]]
name = "LeanTesting"
git = "https://github.com/wieslawsoltes/LeanTesting"
rev = "v0.2.0"
subDir = "lean"
```

or, while developing against a submodule, `path = "../externals/LeanTesting/lean"`.

## `LeanTesting.LawEntry`

`LawKind` (`spec`, `impl`, `backend`, `perf`, `memory`, `interconnected`, `catalog`) and the
`LawEntry` record: theorem name, kind, subsystem, source file, line range (`Lx-Ly`), specification
ids and a summary. Write theorem names as ``` ``name ``` literals so a rename is a compile error.
Keep the registry next to the proofs: each module ends with `def laws : List LawEntry`, and one
`Registry.lean` concatenates them.

## `LeanTesting.Audit`

`LeanTesting.Audit.run (config) (laws) (args)` loads the compiled environment of
`config.module` (default: `config.suite`) and fails when

* a registered law is missing, is not a theorem, or is registered twice;
* a law, or any declaration under `config.suite`, depends on an axiom outside
  `config.allowedAxioms` (`propext`, `Classical.choice`, `Quot.sound`), which rules out `sorry`;
* a custom `axiom` is declared under `config.suite`.

With `write` it writes `laws-manifest.json` and `LAWS.md` into `config.outputDirectory`; every row
records whether the law is *quantified* (universally quantified over data rather than a closed
example). `leanFilePrefix` turns module names into project-relative `.lean` paths.

```lean
def main (args : List String) : IO UInt32 :=
  LeanTesting.Audit.run
    { suite := `MyProofs, outputDirectory := "build", leanFilePrefix := "formal/", label := "my-audit" }
    MyProofs.Registry.allLaws args
```

Run it with `lake env lean --run Audit.lean write`, or as a `lean_exe` with `lake exe`.

## `LeanTesting.Vectors`

Export conformance vectors computed by executable models:

```lean
LeanTesting.Vectors.write "build/conformance_vectors.json" "MyProofs"
  [("clamp", cases.map fun (lo, hi, x) =>
      Json.mkObj [("lo", lo), ("hi", hi), ("x", x), ("result", clamp lo hi x)])]
```

`LeanTesting.Vectors.rat q` writes an exact rational as `"num/den"`.

## `LeanTesting.Oracle`

A JSON-lines server over standard input and output, used for
[differential testing](differential-testing.md):

```lean
def handlers : List LeanTesting.Oracle.Handler :=
  [⟨"clamp", fun args => do
      return toJson (clamp (← args.getObjValAs? Int "lo") (← args.getObjValAs? Int "hi") (← args.getObjValAs? Int "x"))⟩]

def main : IO Unit := LeanTesting.Oracle.serve handlers
```

Requests are `{"id", "fn", "args"}`; replies are `{"id", "ok": true, "result"}` or
`{"id", "ok": false, "error"}`. The built-in function `__list` returns the handler names.
