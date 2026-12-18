import LeanTesting.LawEntry

/-!
  # LeanTestingExample.Clamp

  A small end-to-end example: the model of `Calculator.Clamp` in
  `samples/Calculator/Calculator.cs`, two laws about it, and their registry.
-/

namespace LeanTestingExample.Clamp

/-- Model of `Calculator.Clamp(lo, hi, x)`: values below `lo` become `lo`, above `hi` become `hi`. -/
def clamp (lo hi x : Int) : Int := if x < lo then lo else if hi < x then hi else x

theorem clamp_within (lo hi x : Int) (h : lo ≤ hi) : lo ≤ clamp lo hi x ∧ clamp lo hi x ≤ hi := by
  unfold clamp
  split <;> (try split) <;> omega

theorem clamp_idempotent (lo hi x : Int) (h : lo ≤ hi) : clamp lo hi (clamp lo hi x) = clamp lo hi x := by
  unfold clamp
  split <;> (try split) <;> (try split) <;> (try split) <;> omega

open LeanTesting in
def laws : List LawEntry :=
  [ ⟨``clamp_within, .impl, "Calculator", "samples/Calculator/Calculator.cs", "L7-L21", [], "Clamp stays within [lo, hi]."⟩,
    ⟨``clamp_idempotent, .impl, "Calculator", "samples/Calculator/Calculator.cs", "L7-L21", [], "Clamping twice changes nothing."⟩ ]

end LeanTestingExample.Clamp
