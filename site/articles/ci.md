---
title: "CI recipes"
---

# CI recipes

## GitHub Actions

```yaml
jobs:
  proofs:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - name: Install elan
        run: |
          curl -sSfL https://raw.githubusercontent.com/leanprover/elan/master/elan-init.sh | sh -s -- -y --default-toolchain none
          echo "$HOME/.elan/bin" >> "$GITHUB_PATH"
      - uses: actions/cache@v4
        with:
          path: |
            ~/.elan/toolchains
            formal/.lake
          key: lean-${{ '{{' }} hashFiles('formal/lean-toolchain', 'formal/lakefile.toml', 'formal/**/*.lean') {{ '}}' }}
      - name: Build and audit the proofs
        working-directory: formal
        run: |
          lake build
          lake env lean --run Audit.lean write
      - uses: actions/setup-dotnet@v4
        with: { dotnet-version: 10.0.x }
      - run: dotnet tool install -g Soltes.LeanTesting.Tool
      - name: Gate
        run: leantesting verify --github
      - name: Proof coverage for code scanning
        run: leantesting coverage --format sarif --output proof-coverage.sarif
      - uses: github/codeql-action/upload-sarif@v3
        with: { sarif_file: proof-coverage.sarif, category: lean-proofs }
      - name: Proof coverage for Codecov
        run: leantesting coverage --format cobertura --output proof-coverage.xml
      - uses: codecov/codecov-action@v5
        with: { files: proof-coverage.xml, flags: proofs }
```

## Keeping .NET jobs Lean-free

Commit the generated inventory, baseline and the vectors your tests replay. A Lean job regenerates
them and fails on `git diff --exit-code`, so other jobs (Windows, macOS, mobile) can run the tests
without installing Lean.

## Differential tests in CI

Build the oracle in the Lean job, upload `.lake/build/bin/<oracle>` as an artifact, download it in
the test job, `chmod +x` it, and set your "oracle required" variable so a missing oracle fails
instead of skipping.
