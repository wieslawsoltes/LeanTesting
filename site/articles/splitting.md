---
title: "Splitting large files"
---

# Splitting large files

Small files make small proof modules. `leantesting split` moves whole members of large types into
partial-type part files `Name.Part01.cs`, … without reformatting anything (the only edit is adding
`partial`), and records where every line went:

```bash
leantesting split --max-lines 1000 --target-lines 600 --write --map build/split-map.json
leantesting remap-anchors --map build/split-map.json
leantesting inventory
```

`remap-anchors` rewrites the `sourceFile`/`sourceLines` of every `LawEntry` in `leanSources` (also
when the file is bound by `let f := "…"`) and the `file` of every contract, so the proofs keep
pointing at the same code. A cut is only made between members where `#if`/`#region` nesting is
balanced; files with directives around the namespace are skipped. The coverage ratchet is kept per
family (`X.cs` + parts), so a split never reads as a regression.

Projects that compile a file by explicit path must include `Name*.cs` afterwards.
