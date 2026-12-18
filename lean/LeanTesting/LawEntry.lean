/-!
  # LeanTesting.LawEntry

  The registry record that links a kernel-checked theorem to the code or specification text it
  is about. A proof module ends with a co-located `def laws : List LawEntry` whose theorem names
  are written as double-backtick name literals (``` ``foo ```), so renaming or deleting a theorem
  is a compile error rather than a stale registry row. The auditor (`LeanTesting.Audit`) checks
  every registered law and writes the laws manifest that the .NET tooling reads.
-/

namespace LeanTesting

/-- What kind of guarantee a law provides. -/
inductive LawKind
  /-- Formalisation of normative specification text. -/
  | spec
  /-- Model of a concrete source file (anchored to a line range). -/
  | impl
  /-- Backend-agnostic contract reusable by any implementation of an interface. -/
  | backend
  /-- Time-complexity or work bound. -/
  | perf
  /-- Memory or allocation bound. -/
  | memory
  /-- Cross-layer soundness between models. -/
  | interconnected
  /-- Machine-checked catalog invariant. -/
  | catalog
  deriving Repr, DecidableEq, Inhabited

/-- The kind's tag as written to the laws manifest. -/
def LawKind.tag : LawKind → String
  | .spec => "spec" | .impl => "impl" | .backend => "backend" | .perf => "perf"
  | .memory => "memory" | .interconnected => "interconnected" | .catalog => "catalog"

/-- A registered law. -/
structure LawEntry where
  /-- Fully qualified theorem name (checked at elaboration via ``` ``name ```). -/
  theoremName : Lean.Name
  kind        : LawKind
  /-- Short subsystem label, for example `Parser/Numbers`. -/
  subsystem   : String
  /-- Project-relative anchor: a source file (`src/X.cs`) or a specification page. -/
  sourceFile  : String
  /-- Line range in `sourceFile` (`L10-L42`), or `-` for specification anchors. -/
  sourceLines : String
  /-- Specification ids this law discharges. -/
  specRefs    : List String
  summary     : String
  deriving Repr, Inhabited

end LeanTesting
