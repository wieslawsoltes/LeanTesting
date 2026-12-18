import Lean
import LeanTesting.LawEntry

/-!
  # LeanTesting.Audit

  A reusable kernel-axiom auditor and laws-manifest writer. Call `LeanTesting.Audit.run` from a
  project's `Audit.lean` with the project's aggregated law registry:

  ```lean
  import LeanTesting.Audit
  import MyProofs.Registry

  def main (args : List String) : IO UInt32 :=
    LeanTesting.Audit.run { suite := `MyProofs } MyProofs.Registry.allLaws args
  ```

  It loads the compiled environment of `config.module`, then checks that every registered law
  names a theorem, is registered once, and depends only on `propext`, `Classical.choice` and
  `Quot.sound`. It also sweeps every declaration under `config.suite` for `sorryAx` and custom
  axioms. With `write` (or `--write`) it emits `laws-manifest.json` and `LAWS.md` into
  `config.outputDirectory`; the .NET tooling (`leantesting`) reads that manifest.

  Each manifest row also records whether the law is *quantified*, that is universally
  quantified over data rather than a closed statement about literals. The axiom collector is
  memoised over the declaration DAG, so auditing thousands of laws takes seconds.
-/

namespace LeanTesting.Audit

open Lean

/-- Auditor settings. -/
structure Config where
  /-- Root namespace of the proof suite; every declaration under it is swept. -/
  suite : Name
  /-- Module imported to obtain the environment (defaults to `suite`). -/
  module : Option Name := none
  /-- Directory receiving `laws-manifest.json` and `LAWS.md`. -/
  outputDirectory : System.FilePath := "build"
  /-- Prefix prepended to a module's path to form the `leanFile` field (for example `formal/`). -/
  leanFilePrefix : String := ""
  /-- Label used in console output. -/
  label : String := "leantesting-audit"
  /-- Axioms a law may depend on. -/
  allowedAxioms : List Name := [``propext, ``Classical.choice, ``Quot.sound]


private abbrev EnvM := ReaderT Environment Id

private instance : MonadEnv EnvM where
  getEnv := read
  modifyEnv _ := pure ()

private def collectAxiomsPure (env : Environment) (declName : Name) : Array Name :=
  (Lean.collectAxioms declName : EnvM (Array Name)).run env

private def collectTheoremAxioms (env : Environment) (declName : Name) : IO (Array Name) :=
  pure (collectAxiomsPure env declName)

private def mergeAxioms (a b : Array Name) : Array Name :=
  b.foldl (init := a) fun acc x => if acc.contains x then acc else acc.push x

private partial def collectMemoAux
    (env : Environment) (suiteRoot : Name)
    (cache : NameMap (Array Name)) (visiting : NameSet) (c : Name) :
    Array Name × NameMap (Array Name) :=
  match cache.find? c with
  | some axs => (axs, cache)
  | none =>
    if visiting.contains c then
      let axs := collectAxiomsPure env c
      (axs, cache)
    else if c.getRoot != suiteRoot then
      let axs := collectAxiomsPure env c
      (axs, cache.insert c axs)
    else
      match env.find? c with
      | none => (#[], cache.insert c #[])
      | some (.axiomInfo _) => (#[c], cache.insert c #[c])
      | some (.quotInfo _) => (#[], cache.insert c #[])
      | some info =>
        let visiting' := visiting.insert c
        let deps : Array Name :=
          match info with
          | .defnInfo v => v.type.getUsedConstants ++ v.value.getUsedConstants
          | .thmInfo v => v.type.getUsedConstants ++ v.value.getUsedConstants
          | .opaqueInfo v => v.type.getUsedConstants ++ v.value.getUsedConstants
          | .ctorInfo v => v.type.getUsedConstants
          | .recInfo v => v.type.getUsedConstants
          | .inductInfo v => v.type.getUsedConstants
          | _ => #[]
        let (axs, cache') := deps.foldl (init := (#[], cache)) fun (acc, m) d =>
          let (dAxs, m') := collectMemoAux env suiteRoot m visiting' d
          (mergeAxioms acc dAxs, m')
        (axs, cache'.insert c axs)

/-- A law is *quantified* when its statement (after `instantiateMVars`) is a pi type with at least
one explicit or implicit binder ranging over data (not merely a proof of a proposition), i.e. it
is universally quantified over some input rather than a closed proposition about literals. -/
private def isQuantifiedType (type : Expr) : MetaM Bool := do
  let type ← instantiateMVars type
  unless type.isForall do return false
  Meta.forallTelescope type fun xs _ => do
    for x in xs do
      let decl ← x.fvarId!.getDecl
      let bi := decl.binderInfo
      if bi.isExplicit || bi.isImplicit || bi.isStrictImplicit then
        unless (← Meta.isProp decl.type) do
          return true
    return false

private def lawIsQuantified (env : Environment) (declName : Name) : IO Bool := do
  match env.find? declName with
  | some (.thmInfo v) =>
    let ctx : Core.Context := { fileName := "<audit>", fileMap := default }
    let st : Core.State := { env }
    let (b, _) ← ((isQuantifiedType v.type).run' {} {}).toIO ctx st
    pure b
  | _ => pure false

private def jsonEscape (s : String) : String :=
  s.replace "\\" "\\\\" |>.replace "\"" "\\\"" |>.replace "\n" "\\n"

private def moduleOfDecl (env : Environment) (declName : Name) : String :=
  match env.getModuleIdxFor? declName with
  | some idx =>
    let mods := env.allImportedModuleNames
    if h : idx.toNat < mods.size then toString (mods[idx.toNat]'h) else ""
  | none => ""

private def leanFileOfModule (pre : String) (modName : String) : String :=
  if modName.isEmpty then "" else pre ++ modName.replace "." "/" ++ ".lean"

private def formatManifestJson (cfg : Config) (rows : Array (LawEntry × String × List String × Bool)) (totalTheorems : Nat) : String := Id.run do
  let mut out :=
    "{\n" ++
    s!"  \"suite\": \"{jsonEscape (toString cfg.suite)}\",\n" ++
    s!"  \"leanVersion\": \"{jsonEscape Lean.versionString}\",\n" ++
    s!"  \"lawCount\": {rows.size},\n" ++
    s!"  \"totalTheorems\": {totalTheorems},\n" ++
    "  \"laws\": [\n"
  let mut first := true
  for (law, modName, axs, quantified) in rows do
    let axJson := "[" ++ String.intercalate ", " (axs.map fun a => s!"\"{jsonEscape a}\"") ++ "]"
    let leanFile := leanFileOfModule cfg.leanFilePrefix modName
    if !first then
      out := out ++ ",\n"
    first := false
    out := out ++
      "  {\n" ++
      s!"    \"theorem\": \"{jsonEscape (toString law.theoremName)}\",\n" ++
      s!"    \"kind\": \"{law.kind.tag}\",\n" ++
      s!"    \"specRefs\": [{String.intercalate ", " (law.specRefs.map fun r => s!"\"{jsonEscape r}\"")}],\n" ++
      s!"    \"leanModule\": \"{jsonEscape modName}\",\n" ++
      s!"    \"leanFile\": \"{jsonEscape leanFile}\",\n" ++
      s!"    \"subsystem\": \"{jsonEscape law.subsystem}\",\n" ++
      s!"    \"sourceFile\": \"{jsonEscape law.sourceFile}\",\n" ++
      s!"    \"sourceLines\": \"{jsonEscape law.sourceLines}\",\n" ++
      s!"    \"summary\": \"{jsonEscape law.summary}\",\n" ++
      s!"    \"quantified\": {if quantified then "true" else "false"},\n" ++
      s!"    \"axioms\": {axJson}\n" ++
      "  }"
  out := out ++ "\n  ]\n}\n"
  return out

private def formatLawsMarkdown (cfg : Config) (rows : Array (LawEntry × String × List String × Bool)) : String := Id.run do
  let mut out :=
    s!"# {cfg.suite} Verified Laws Catalog\n\n" ++
    s!"> Auto-generated and kernel-audited by `LeanTesting.Audit` (`Lean {Lean.versionString}`). Total registered laws: **{rows.size}** (0 `sorry`, 0 custom axioms).\n\n" ++
    "| Kind | Subsystem | Theorem | Proof Module | Source Anchor | Axioms | Summary |\n" ++
    "|---|---|---|---|---|---|---|\n"
  for (law, modName, axs, _) in rows do
    let axStr := if axs.isEmpty then "`none` (constructive)" else String.intercalate ", " (axs.map fun a => s!"`{a}`")
    out := out ++ s!"| {law.kind.tag} | {law.subsystem} | `{law.theoremName}` | `{modName}` | `{law.sourceFile}:{law.sourceLines}` | {axStr} | {law.summary} |\n"
  return out

/-- Audits `laws`; returns the process exit code (0 when every check passes). -/
def run (cfg : Config) (laws : List LawEntry) (args : List String) : IO UInt32 := do
  initSearchPath (← findSysroot)
  let env ← importModules #[{ module := cfg.module.getD cfg.suite }] {} 0
  let mut failures : Array String := #[]
  let mut auditedRows : Array (LawEntry × String × List String × Bool) := #[]
  let mut axCache : NameMap (Array Name) := {}

  let mut seenLaws : NameSet := {}
  for law in laws do
    let n := law.theoremName
    if seenLaws.contains n then
      failures := failures.push s!"DUPLICATE theorem registration in the law registry: {law.theoremName}"
    else
      seenLaws := seenLaws.insert n
    match env.find? n with
    | none =>
      failures := failures.push s!"MISSING theorem in environment: {law.theoremName}"
    | some (.thmInfo _) =>
      let (axs, axCache') := collectMemoAux env cfg.suite.getRoot axCache {} n
      axCache := axCache'
      let axList := axs.toList
      let forbidden := axList.filter (fun a => !cfg.allowedAxioms.contains a)
      if !forbidden.isEmpty then
        failures := failures.push s!"FORBIDDEN AXIOMS in {law.theoremName}: {forbidden}"
      let axNames := (axList.map toString).mergeSort (· < ·)
      let modName := moduleOfDecl env n
      let quantified ← lawIsQuantified env n
      auditedRows := auditedRows.push (law, modName, axNames, quantified)
    | some _ =>
      failures := failures.push s!"NON-THEOREM registered in the law registry: {law.theoremName}"

  let (envThms, envDecls, customAxioms) := env.constants.fold (init := (#[], #[], #[])) fun (thms, decls, custAx) name info =>
    if name.getRoot == cfg.suite.getRoot then
      match info with
      | .thmInfo _ => (thms.push name, decls.push name, custAx)
      | .defnInfo _ => (thms, decls.push name, custAx)
      | .opaqueInfo _ => (thms, decls.push name, custAx)
      | .axiomInfo _ => (thms, decls.push name, custAx.push name)
      | _ => (thms, decls, custAx)
    else (thms, decls, custAx)
  for axName in customAxioms do
    failures := failures.push s!"CUSTOM AXIOM declared inside {cfg.suite}: {axName}"
  let totalEnvTheorems : Nat := envThms.size
  for name in envDecls do
    let (axs, axCache') := collectMemoAux env cfg.suite.getRoot axCache {} name
    axCache := axCache'
    let forbidden := axs.toList.filter (fun a => !cfg.allowedAxioms.contains a)
    if !forbidden.isEmpty then
      let exactAxs ← collectTheoremAxioms env name
      let exactForbidden := exactAxs.toList.filter (fun a => !cfg.allowedAxioms.contains a)
      if !exactForbidden.isEmpty then
        failures := failures.push s!"FORBIDDEN AXIOMS in env decl {name}: {exactForbidden}"

  if !failures.isEmpty then
    IO.eprintln s!"[{cfg.label}] FAILED:"
    for f in failures do
      IO.eprintln s!"  - {f}"
    return 1

  if args.contains "write" || args.contains "--write" then
    IO.FS.createDirAll cfg.outputDirectory
    IO.FS.writeFile (cfg.outputDirectory / "laws-manifest.json") (formatManifestJson cfg auditedRows totalEnvTheorems)
    IO.FS.writeFile (cfg.outputDirectory / "LAWS.md") (formatLawsMarkdown cfg auditedRows)
    IO.println s!"[{cfg.label}] Wrote {cfg.outputDirectory / "laws-manifest.json"} and {cfg.outputDirectory / "LAWS.md"}"

  IO.println s!"[{cfg.label}] PASS (Lean {Lean.versionString}): {auditedRows.size} registered laws audited ({totalEnvTheorems} theorems, {envDecls.size} total decls swept), 0 sorry, 0 forbidden axioms."
  return 0

end LeanTesting.Audit
