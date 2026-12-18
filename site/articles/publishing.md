---
title: "Publishing and versioning"
---

# Publishing and versioning

LeanTesting is released from tags `v<major>.<minor>.<patch>` by `.github/workflows/release.yml`,
which builds, tests, packs and pushes every package to nuget.org with
[trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing): GitHub's OIDC
token is exchanged for a short-lived API key (`NuGet/login`), so the repository stores no NuGet key.

One-time setup:

1. On nuget.org, open **Trusted Publishing** for the account that owns the packages and add a
   policy for owner `wieslawsoltes`, repository `LeanTesting`, workflow file `release.yml`,
   environment `nuget`.
2. Push a tag: `git tag v0.1.0 && git push origin v0.1.0`.

GitHub creates the `nuget` environment on the first run; add required reviewers to it if releases
should wait for approval. The login uses the nuget.org profile `wieslawsoltes`; set the repository
variable `NUGET_USER` to publish under another profile.

The workflow also attaches the `.nupkg`/`.snupkg` files to a GitHub release. Pull-request builds
produce `0.1.0-ci.<run>` packages as artifacts.

The Lean package follows the same tags; require it with `rev = "v0.1.0"` and `subDir = "lean"`.
