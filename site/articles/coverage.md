---
title: "Proof coverage and the gate"
---

# Proof coverage and the gate

## The rule

A method is *non-trivial* when it has at least `coverage.minDecisions` decision points. It is
*covered* when an audited law of an implementation kind (`impl`, `backend`, `perf`, `memory` by
default) has the same source file and a line range that

1. overlaps at least half (`minOverlap`) of the method's lines, and
2. is at most `2 × method length + 10` lines long (`maxLengthFactor`, `maxLengthSlack`).

The second condition stops a broad anchor (a whole class) from counting for every method inside
it. A method's lines include its attributes and doc comments' declaration span as Roslyn reports it.

## The gate

`leantesting gate` (and `CoverageGate.Check`) fails when

* the committed inventory is stale (a file's SHA-256 changed, or a file disappeared);
* a *family* (`X.cs` and its split parts `X.Part01.cs`, …) covers fewer methods than its entry in
  the baseline's `minimum`;
* a family listed under `complete` has an uncovered method.

`--update-baseline` raises `minimum` to the current counts and adds newly complete families, so
coverage can only go up. The baseline file is written with sorted keys and one-space indentation,
byte-compatible with Python's `json.dumps(indent=1, sort_keys=True)`.

## Reports

```bash
leantesting coverage --format markdown --output proof-coverage.md
leantesting coverage --format cobertura --output proof-coverage.cobertura.xml
leantesting coverage --format lcov --output proof-coverage.lcov
leantesting coverage --format sarif --output proof-coverage.sarif
leantesting coverage --format json
```

{.table}
| Format | Use it with |
|---|---|
| Cobertura | ReportGenerator, Azure DevOps, GitLab, Codecov (`flags: proofs`) |
| lcov | Coveralls, IDE gutter extensions; functions are `FN`/`FNDA` records |
| SARIF 2.1.0 | GitHub code scanning (`github/codeql-action/upload-sarif`): uncovered methods appear as alerts on pull requests |
| JSON | scripts; includes every uncovered method |
| Markdown | job summaries (`--summary $GITHUB_STEP_SUMMARY` or `--github`) |

In Cobertura and lcov, a covered method's lines have one hit and an uncovered method's lines have
zero, so "line coverage" reads as "lines of code modelled by a proof".

`--min-percent N` makes the command fail below `N`%. `--uncovered FILE.cs` lists the methods of one
file that still need a law, with their line ranges and decision counts.
