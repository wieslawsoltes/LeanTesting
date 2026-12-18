---
title: "Lean 4 for .NET developers"
---

# Lean 4 for .NET developers

This page is for C# and .NET developers who have never used a proof assistant. It explains what
Lean 4 is, what a proof gives you that a test does not, and how LeanTesting links Lean proofs to a
C# code base. It ends with what proofs do *not* cover.

## What Lean 4 is

[Lean 4](https://lean-lang.org) is two things in one:

- **A functional programming language.** It has algebraic data types, pattern matching, type
  classes and a compiler, so its programs actually run. If you know F# or C# records with
  `switch` expressions, Lean code reads naturally.
- **A proof assistant.** You can state a property of your functions as a *theorem*. A small
  trusted program, the **kernel**, then checks the proof step by step. If the file compiles, the
  theorem holds: for **every** input, not just the ones you thought of.

A few lines show both at once:

```lean
/-- Clamp a colour component to 0..255. -/
def clamp (x : Nat) : Nat := min 255 x

/-- Clamping twice is the same as clamping once, for every x. -/
theorem clamp_idempotent (x : Nat) : clamp (clamp x) = clamp x := by
  unfold clamp; omega
```

`omega` is a *tactic*, an automated proof step for linear arithmetic. Others you will meet
often:

{.table}
| Tactic | What it does |
|---|---|
| `rfl` | the two sides compute to the same value |
| `decide` | evaluates a closed, finite statement (like a unit test that the kernel checks) |
| `simp` | rewrites with known lemmas until the goal is trivial |
| `omega` | solves linear arithmetic over `Nat`/`Int` |
| `induction` / `cases` | structural reasoning over lists, trees and enums |

There is also `sorry`, which means "I have not proved this yet". LeanTesting's audit rejects any
theorem that depends on it, or on any axiom other than the three standard ones.

## Proofs versus tests

{.table}
| | Unit test (xUnit) | Lean theorem |
|---|---|---|
| Inputs covered | the cases you wrote | all inputs of the stated types |
| Failure mode | a missed edge case goes unnoticed | the proof does not compile |
| What is checked | the real C# code | a *model* of the C# code |
| Cost | cheap to write and to run | costs more to write; checked at build time, with no run-time cost |
| Typical bugs found | regressions, integration faults | wrong invariants, off-by-one, broken algebra, spec misreadings |

Neither replaces the other. Tests run the real code, and proofs cover every input. LeanTesting
exists to join the two.

## What it solves for C# and .NET

### 1. Specifications you can check

Specifications such as the SVG standard, a pricing rule or a retry policy are prose. A Lean
theorem turns a sentence like "a negative value is an error" or "clamping is idempotent" into a
precise statement that the compiler checks. Ambiguities in the prose surface the moment you try
to write the statement down.

### 2. Properties over all inputs

Bugs hide at boundaries: zero, negative values, empty lists, overflow, alias cases. A theorem
quantified over `∀ x` covers them all. Every implementation module in the Svg.Skia proof suite
carries at least one such quantified theorem; the gate rejects closed examples alone.

### 3. A map from every method to a proof

The hard part of applying proofs to a real code base is keeping track of what is proved. Every
law is registered with the C# file and line range it describes:

```lean
⟨``clamp_idempotent, .impl, "MyLib/Colors", "src/MyLib/Colors.cs", "L40-L52",
  ["spec.ColorClamping#1"], "Clamping twice equals clamping once."⟩
```

LeanTesting's Roslyn inventory lists every non-trivial method in your projects. The
[coverage gate](coverage.md) then fails the build when:
- a method has no law;
- a law points at lines that no longer exist;
- coverage falls below the recorded baseline.

The [analyzers](analyzers.md) show the same information inside the IDE.

### 4. Keeping the model and the code in step

A theorem is about the Lean *model*, so the question is whether the model matches the C#. Three
mechanisms keep them aligned:

- **[Source contracts](contracts.md)** are regular expressions that pin the exact C# tokens a law
  relies on, such as `>= 0.5f` or `OrdinalIgnoreCase`. If someone edits the code, the contract
  fails and the law has to be revisited.
- **[Test vectors](xunit.md)**: Lean evaluates the model on chosen inputs and exports the results.
  `[LeanVectors]` replays them as xUnit theory data against the real C#.
- **[Differential testing](differential-testing.md)**: a Lean oracle server answers queries at test
  time, so randomly generated inputs are compared between the model and the C#.

### 5. Reviews that scale

A pull request that changes behaviour has to change a law, a contract or a vector, and each of
those is a small, readable diff. Reviewers can see what changed in meaning, not just in code.

## A worked example

C#:

```csharp
internal static float ResolveNonInterpolableFallbackValue(string from, string to, float progress)
    => progress >= 0.5f ? to : from;   // discrete switch at the half-way point
```

Lean model and theorems:

```lean
def fallback (fromV toV : String) (progressPct : Nat) : String :=
  if progressPct ≥ 50 then toV else fromV

theorem before_half_keeps_from (f t : String) (p : Nat) (h : p < 50) :
    fallback f t p = f := by simp [fallback]; omega

theorem from_half_takes_to (f t : String) (p : Nat) (h : 50 ≤ p) :
    fallback f t p = t := by simp [fallback, h]
```

Each theorem is registered against the method's line range. A source contract pins
`progress >= (0.5f)`, so a change to `> 0.5f` or `0.6f` fails the contract gate. A unit test
compares a rendered frame at 40% and at 60% with Chrome. The theorem covers every progress value,
the contract keeps the model honest, and the test checks the real runtime.

## What proofs do not solve

It helps to be clear about the limits:

- **Models are not the code.** A proof covers the Lean model; contracts, vectors and differential
  tests only narrow the gap between the model and the C#.
- **Floating point.** Models usually use exact rationals or integers. IEEE behaviour such as
  rounding, NaN and precision has to be handled with explicit special-value models and with
  tests.
- **Platform behaviour.** Rasterisers, fonts and OS APIs are outside the model. Pixel tests and
  reference images still matter.
- **The specification itself.** A proof shows that the code meets the statement you wrote, not
  that you wrote the right statement. Cross-checking against a reference implementation, such as
  Chrome for SVG, catches this kind of mistake.

## A real code base

[Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia) uses LeanTesting across its core and
rendering libraries:
- More than 7,000 registered laws, with 0 `sorry` and no extra axioms.
- 100% method coverage: 3,691 of 3,691 non-trivial methods across 284 files.
- All 467 normative sentences of SVG 1.1 formalised. Each one is either implemented with a proof,
  recorded as a deliberate Chrome-aligned deviation with Chrome evidence, or tracked as
  unsupported with an issue.

Writing those statements found real bugs. Examples include SMIL accumulation adding the wrong
amount per iteration, nested `textLength` overrunning, and external animation targets aborting a
document load. Each bug was then fixed, tested and proved.

## Where to go next

- [Getting started](getting-started.md): add LeanTesting to a solution in a few minutes.
- [The Lean package](lean-package.md): `LawEntry`, the audit, vectors and the oracle.
- [Architecture](architecture.md): how the tool, analyzers, xUnit helpers and Lean fit together.
- [Theorem Proving in Lean 4](https://lean-lang.org/theorem_proving_in_lean4/) and
  [Functional Programming in Lean](https://lean-lang.org/functional_programming_in_lean/): the
  official books.
