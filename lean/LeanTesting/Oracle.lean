import Lean.Data.Json

/-!
  # LeanTesting.Oracle

  Turns executable Lean models into a *test oracle* that .NET tests can query (differential
  testing). The protocol is JSON lines on standard input and output:

  * request: `{"id": 1, "fn": "clamp", "args": {"lo": 0, "hi": 10, "x": 12}}`
  * reply:   `{"id": 1, "ok": true, "result": 10}` or `{"id": 1, "ok": false, "error": "..."}`

  The server answers requests in order until standard input closes. A project defines its handlers
  and a `main`:

  ```lean
  def handlers : List LeanTesting.Oracle.Handler :=
    [⟨"clamp", fun args => do
        let lo ← args.getObjValAs? Int "lo"
        let hi ← args.getObjValAs? Int "hi"
        let x ← args.getObjValAs? Int "x"
        return Lean.toJson (clamp lo hi x)⟩]

  def main : IO Unit := LeanTesting.Oracle.serve handlers
  ```

  `LeanTesting.Testing.LeanOracle` (NuGet) starts the executable once and keeps it alive.
-/

namespace LeanTesting.Oracle

open Lean

/-- A named function of the oracle. -/
structure Handler where
  name : String
  run : Json → Except String Json

/-- The built-in `__list` function returns every handler name (used for health checks). -/
def listHandlers (handlers : List Handler) : Json :=
  Json.arr (handlers.map (fun h => Json.str h.name)).toArray

/-- Answers one request line; never throws. -/
def respond (handlers : List Handler) (line : String) : Json :=
  match Json.parse line with
  | .error e => Json.mkObj [("ok", false), ("error", s!"invalid JSON: {e}")]
  | .ok req =>
    let id := (req.getObjVal? "id").toOption.getD Json.null
    let reply (fields : List (String × Json)) := Json.mkObj (("id", id) :: fields)
    match req.getObjValAs? String "fn" with
    | .error _ => reply [("ok", false), ("error", "missing \"fn\"")]
    | .ok "__list" => reply [("ok", true), ("result", listHandlers handlers)]
    | .ok fn =>
      match handlers.find? (·.name == fn) with
      | none => reply [("ok", false), ("error", s!"unknown function {fn}")]
      | some h =>
        let args := (req.getObjVal? "args").toOption.getD Json.null
        match h.run args with
        | .ok result => reply [("ok", true), ("result", result)]
        | .error e => reply [("ok", false), ("error", e)]

/-- Serves requests from standard input until it closes. -/
partial def serve (handlers : List Handler) : IO Unit := do
  let stdin ← IO.getStdin
  let stdout ← IO.getStdout
  let rec loop : IO Unit := do
    let line ← stdin.getLine
    if line.isEmpty then return
    let trimmed := String.ofList (line.toList.reverse.dropWhile Char.isWhitespace).reverse
    unless trimmed.isEmpty do
      stdout.putStrLn (respond handlers trimmed).compress
      stdout.flush
    loop
  loop

end LeanTesting.Oracle
