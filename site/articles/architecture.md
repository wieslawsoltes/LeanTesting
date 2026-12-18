---
title: "Architecture and integration points"
---

# Architecture and integration points

LeanTesting treats a Lean 4 proof suite as a first-class part of a .NET build. This page explains
which bridges exist between the two worlds, why they are built the way they are, and what is left
for the future.

## The shared contract: the laws manifest

Every bridge goes through one artifact, `laws-manifest.json`, written by the Lean auditor
(`LeanTesting.Audit`) after the kernel has checked the proofs. Each row names a theorem, its
kind (`spec`, `impl`, `backend`, `perf`, `memory`, …), the source file and line range it models,
specification ids, whether it is quantified over data, and the axioms it depends on. The .NET side
never has to understand Lean syntax or run Lean to check links; it only reads this file. Lean, in
turn, never has to understand C#: the anchor is a path and a line range.

```
 Lean (Lake)                                      .NET
 ───────────                                      ────
 proofs + LawEntry registry ──► Audit ──► laws-manifest.json ──► leantesting gate / reports
                                   │                         ├──► analyzers (LT0001-LT0004)
                                   │                         ├──► source generator (LeanLaws)
                                   │                         └──► LeanAssert / [VerifiesLaw]
 executable models ──► Vectors ──► conformance_vectors.json ──► [LeanVectors] theories
                   └─► Oracle exe ◄── JSON lines ──────────────► LeanOracle (differential tests)
 C# sources ◄───────── Roslyn inventory (method spans, decision points) ──► coverage rule
```

## Integration points

{.table}
| Bridge | Direction | When it runs | What it catches |
|---|---|---|---|
| Method inventory + coverage rule | C# → manifest | CI (`leantesting gate`) | a method with branches that no law models |
| Ratchet baseline | both | CI | coverage going down, a complete file losing a law |
| Analyzer LT0001/LT0002 | manifest → compiler | every build, live in the IDE | `[LeanLaw]` pointing at a missing theorem or at code the law no longer covers |
| Analyzer LT0003 | manifest → compiler | every build | uncovered methods, as IDE diagnostics or build errors |
| Source generator `LeanLaws` | manifest → C# symbols | every build | renamed or deleted theorems (compile error at every use) |
| Source contracts | C# text → law | CI | a modelled constant or token changing without the proof |
| Conformance vectors | Lean → tests | `dotnet test` | the implementation diverging on exported cases |
| Lean oracle | Lean ↔ tests | `dotnet test` | divergence on generated inputs (differential fuzzing) |
| `[VerifiesLaw]` trait | tests → law | test discovery | which tests exercise which theorem; filter runs by law |
| Cobertura / lcov / SARIF | coverage → tooling | CI | proof coverage in Codecov, ReportGenerator, code scanning |

## Design decisions

**Anchors, not extraction.** Generating C# from Lean definitions (or Lean from C#) is attractive,
but real code bases have performance-driven shapes (spans, pooling, SIMD) that a proof-friendly
model should not mimic. LeanTesting models the code by hand and keeps the model honest with
anchors, contracts, vectors and the oracle. The coverage rule is deliberately strict: a law counts
for a method only if its range overlaps at least half of the method and is at most twice its
length plus ten lines, so one broad anchor cannot cover a whole file.

**Roslyn parses, it does not compile.** The inventory uses syntax trees only, so it runs on any
checkout without restoring or building the projects, and gives the same answer as the analyzer,
which shares the same method-shape code (`MethodShapes`).

**The analyzer has no runtime dependencies.** It targets netstandard2.0, embeds a minimal JSON
reader and reads the manifest as an `AdditionalFiles` item, so it loads into any compiler host
(Visual Studio, Rider, `dotnet build`, OmniSharp). The generated `[LeanLaw]` attribute is
`[Conditional]`, so annotations leave no trace in the compiled assembly.

**Generated artifacts are committed and checked for freshness.** Inventories, baselines, manifests
used by tests and exported vectors are committed so that .NET builds do not need a Lean toolchain;
CI regenerates them and fails on a diff.

**The oracle is a process, not FFI.** Lean compiles to native code, and calling it in-process would
need a C ABI shim per platform. A long-lived child process speaking JSON lines is portable, keeps
the test host safe from crashes in model code, and costs well under a millisecond per call once
started.

## Future directions

* **Property-based generators.** `LeanDifferential.Compare` accepts any input sequence; an adapter
  for FsCheck or CsCheck shrinking would turn oracle disagreements into minimal counterexamples.
* **Lean language server bridge.** A code lens in C# that opens the anchored theorem, using the
  manifest's `leanFile`, is a small editor extension on top of the analyzer.
* **Proof-carrying code fixes.** LT0002 could offer a code fix that rewrites the Lean anchor after a
  refactoring, using the same remapper as `split`.
