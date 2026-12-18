import LeanTesting.Audit
import LeanTesting.Vectors
import LeanTestingExample

open Lean

/-- Audits the example laws and writes the manifest and conformance vectors used by the .NET tests. -/
def main (args : List String) : IO UInt32 := do
  let code ← LeanTesting.Audit.run
    { suite := `LeanTestingExample, outputDirectory := "generated", leanFilePrefix := "lean/" }
    LeanTestingExample.Clamp.laws args
  if code == 0 && (args.contains "write" || args.contains "--write") then
    let rows := [(-5, 0), (0, 0), (5, 5), (12, 10)].map fun (x, r) =>
      Json.mkObj [("lo", (0 : Int)), ("hi", (10 : Int)), ("x", (x : Int)), ("result", (r : Int))]
    LeanTesting.Vectors.write "generated/conformance_vectors.json" "LeanTestingExample" [("clamp", rows)]
  return code
