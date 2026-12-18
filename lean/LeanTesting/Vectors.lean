import Lean.Data.Json

/-!
  # LeanTesting.Vectors

  Helpers for exporting *conformance vectors*: input/output pairs computed by executable Lean
  models and replayed by .NET tests (`[LeanVectors("family")]`). The file format is

  ```json
  { "suite": "MyProofs", "format": "leantesting-vectors/1",
    "clamp": [ { "lo": 0, "hi": 10, "x": 12, "result": 10 }, … ] }
  ```

  Exact rationals are written as `"num/den"` strings (`LeanTesting.Vectors.rat`), which the .NET
  side parses with `LeanRational.Parse`.
-/

namespace LeanTesting.Vectors

open Lean

/-- The format tag written to vector files. -/
def formatTag : String := "leantesting-vectors/1"

/-- An exact rational as a `"num/den"` string. -/
def rat (q : Rat) : Json := Json.str s!"{q.num}/{q.den}"

/-- A vector file: the suite name and its families of rows. -/
def document (suite : String) (families : List (String × List Json)) : Json :=
  Json.mkObj ([("suite", Json.str suite), ("format", Json.str formatTag)] ++
    families.map (fun (name, rows) => (name, Json.arr rows.toArray)))

/-- Writes a vector file (pretty-printed, trailing newline). -/
def write (path : System.FilePath) (suite : String) (families : List (String × List Json)) : IO Unit :=
  IO.FS.writeFile path ((document suite families).pretty ++ "\n")

end LeanTesting.Vectors
