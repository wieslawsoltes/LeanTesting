---
title: "Source contracts"
---

# Source contracts

A proof models particular tokens of the code: a constant, an operator, the order of two checks.
A *source contract* pins those tokens with a regular expression and names the law that depends on
them, so changing the code without the proof fails CI.

```json
{
  "contracts": [
    {
      "id": "calc.clamp.lower_bound_first",
      "file": "src/Calc.cs",
      "pattern": "if \\(x < lo\\)\\s*\\{\\s*return lo;",
      "law": "MyProofs.Calc.clamp_within"
    },
    {
      "id": "parser.max_depth",
      "file": "src/Parser.cs",
      "pattern": "MaxDepth = (\\d+);",
      "expected": "64",
      "law": "MyProofs.Parser.depth_bounded"
    }
  ]
}
```

* The pattern is matched against the file with whole-line `//` comments removed; `.` matches
  newlines.
* With `expected`, the first capture group (or the whole match) must equal it.
* `law` must be in the laws manifest; ids are dotted lower-case snake_case and unique.

Run `leantesting contracts`, or `LeanAssert.ContractsHold()` in a test.
