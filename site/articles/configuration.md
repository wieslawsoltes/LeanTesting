---
title: "Configuration (leantesting.json)"
---

# Configuration (`leantesting.json`)

`leantesting` and `LeanTesting.Testing` look for `leantesting.json` in the current directory (or
the test output directory) and its parents. Every path is relative to the file's directory. The
file may contain comments and trailing commas. A [JSON schema](../schema/leantesting.schema.json) is
available for editor completion:

```json
{ "$schema": "https://wieslawsoltes.github.io/LeanTesting/schema/leantesting.schema.json" }
```

{.table}
| Setting | Default | Meaning |
|---|---|---|
| `leanDirectory` | `formal` | Lean (Lake) project with the proofs; oracles are looked up under its `.lake/build/bin` |
| `leanSources` | `[leanDirectory]` | directories whose `.lean` files are rewritten by `remap-anchors` |
| `sources.manifest` | none | unit manifest: `{ "units": [{ "path": "src/X" }], "excludedFiles": { "src/X/Gen.cs": "why" } }` |
| `sources.roots` | `["src"]` | directories scanned when there is no manifest |
| `sources.include` | `["**/*.cs"]` | globs a file must match |
| `sources.exclude` | `["**/obj/**", "**/bin/**"]` | globs that exclude files |
| `inventory` | `formal/method_inventory.json` | committed method inventory |
| `lawsManifest` | `formal/build/laws-manifest.json` | written by `LeanTesting.Audit` |
| `contracts` | `formal/contracts.json` | [source contracts](contracts.md) |
| `coverageBaseline` | `formal/method_coverage_baseline.json` | ratchet baseline |
| `conformanceVectors` | `formal/conformance_vectors.json` | vectors replayed by `[LeanVectors]` |
| `preprocessorSymbols` | `NET`, `NET6_0_OR_GREATER`, `NET8_0_OR_GREATER` | symbols defined while parsing |
| `coverage.kinds` | `impl`, `backend`, `perf`, `memory` | law kinds that count as implementation evidence |
| `coverage.minDecisions` | `1` | methods with fewer decision points are not counted |
| `coverage.minOverlap` | `0.5` | fraction of the method the law range must overlap |
| `coverage.maxLengthFactor` / `maxLengthSlack` | `2` / `10` | a law may be at most `factor × length + slack` lines long |
| `coverage.familyPattern` | `\.Part\d+\.cs$` | regex mapping split parts to one ratchet family |

Decision points are `if`, `while`, `do`, `for`, `foreach`, `catch`, `?:`, `case` labels, switch
expression arms, `&&`, `||` and `??`, not counting nested local functions (they are methods of
their own).
