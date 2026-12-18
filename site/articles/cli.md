---
title: "Command-line tool"
---

# Command-line tool

```bash
dotnet tool install -g Soltes.LeanTesting.Tool      # or a local tool: dotnet new tool-manifest && dotnet tool install Soltes.LeanTesting.Tool
leantesting <command> [--config FILE] [options]
```

{.table}
| Command | Purpose |
|---|---|
| `init [--force]` | write `leantesting.json` with default settings |
| `inventory` | write the method inventory (every method, constructor, accessor, operator and local function with its span and decision points) |
| `inventory --check` | fail when the committed inventory does not match the sources |
| `coverage [--format F] [--output FILE] [--min-percent N] [--uncovered FILE.cs] [--committed]` | proof coverage; formats `markdown`, `json`, `cobertura`, `lcov`, `sarif`. Uses a fresh inventory unless `--committed` |
| `gate [--update-baseline] [--summary FILE] [--github]` | freshness, ratchet and complete-family checks |
| `contracts` | check [source contracts](contracts.md) |
| `verify [--summary FILE] [--github]` | `inventory --check`, `gate` and `contracts` together, for CI |
| `split [--max-lines N] [--target-lines N] [--write] [--map FILE] [files…]` | [split large files](splitting.md) into verbatim partial-type parts |
| `remap-anchors --map FILE` | move Lean anchors and contracts after a split |

Exit codes: `0` success, `1` a check failed, `2` usage or input error. `--github` appends the
Markdown summary to `$GITHUB_STEP_SUMMARY`.
