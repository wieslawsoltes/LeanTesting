---
title: "Analyzers and source generator"
---

# Analyzers and source generator

```xml
<PackageReference Include="Soltes.LeanTesting.Analyzers" Version="0.2.0" PrivateAssets="all" />
```

The package finds `leantesting.json` above the project, passes
`<root>/formal/build/laws-manifest.json` to the compiler as an `AdditionalFiles` item when it
exists, and adds:

* the `[LeanTesting.LeanLaw("theorem")]` attribute (generated, `internal`, `[Conditional]` so it
  is not emitted into the assembly);
* the `LeanLaws` catalog: one `const string` per audited theorem, nested by Lean namespace, with
  the law's summary and anchor as XML documentation;
* the diagnostics below.

{.table}
| MSBuild property | Default | Meaning |
|---|---|---|
| `LeanTestingRoot` | directory of the nearest `leantesting.json` | root for anchored paths |
| `LeanTestingLawsManifest` | `$(LeanTestingRoot)/formal/build/laws-manifest.json` | manifest passed to the compiler |
| `LeanTestingLawCatalog` | `true` | generate `LeanLaws` |
| `LeanTestingLawCatalogNamespace` | `LeanTesting` | namespace of `LeanLaws` |
| `LeanTestingCoverAllFiles` | `false` | report LT0003 in files with no anchored law too |

```csharp
[LeanLaw(LeanLaws.MyProofs.Calc.clamp_within)]
public static int Clamp(int lo, int hi, int x) { … }
```

## LT0001

**Unknown Lean law** (warning). The theorem named by `[LeanLaw]` is not in the manifest: it was
renamed, deleted, failed the audit, or the name is misspelled. Using `LeanLaws` constants turns
this into a compile error instead.

## LT0002

**Lean law is not anchored to this member** (warning). The law exists, but its `sourceFile` is a
different file, it has no line range, or its range no longer covers the annotated member under the
coverage rule. Typical cause: the method moved or grew and the Lean anchor was not updated.

## LT0003

**Method is not covered by a Lean law** (info). A method with decision points has no covering law.
Reported in files that have at least one anchored law, or in every file with
`LeanTestingCoverAllFiles`. To enforce full coverage:

```ini
# .editorconfig
[src/**.cs]
dotnet_diagnostic.LT0003.severity = error
```

## LT0004

**No Lean laws manifest** (info). `[LeanLaw]` is used but no `laws-manifest.json` was passed to
the compiler. Build and audit the Lean project, or set `LeanTestingLawsManifest`.
