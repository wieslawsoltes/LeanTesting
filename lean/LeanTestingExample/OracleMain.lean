import LeanTesting.Oracle
import LeanTestingExample.Clamp

open Lean

/-- Oracle handlers for the example model. -/
def handlers : List LeanTesting.Oracle.Handler :=
  [ ⟨"clamp", fun args => do
      let lo ← args.getObjValAs? Int "lo"
      let hi ← args.getObjValAs? Int "hi"
      let x ← args.getObjValAs? Int "x"
      return toJson (LeanTestingExample.Clamp.clamp lo hi x)⟩ ]

def main : IO Unit := LeanTesting.Oracle.serve handlers
