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

## Package IDs and the `Soltes.` prefix

The packages are published as `Soltes.LeanTesting.*` (`Soltes.LeanTesting.Tool`,
`Soltes.LeanTesting.Analyzers`, `Soltes.LeanTesting.Xunit`, `Soltes.LeanTesting.Xunit.V3`,
`Soltes.LeanTesting.Testing`, `Soltes.LeanTesting.CodeAnalysis`). Assembly names and namespaces
stay `LeanTesting.*`. The `LeanTesting.*` and `Lean.*` ID prefixes are reserved on nuget.org by
other owners, so uploads under them are rejected with `409 ... package ID is reserved`.

To reserve the `Soltes.` prefix so that only your account can publish under it:

1. Make sure the nuget.org account (or organization) that will own the prefix already owns at least
   one package under it, or is about to publish one; reservations are granted to the owner of the
   packages that use the prefix.
2. Email `account@nuget.org` from the address registered on that nuget.org account. The subject is
   `Package ID prefix reservation request`. In the body, give:
   - the nuget.org owner name (for example `wieslawsoltes`);
   - the prefix to reserve, `Soltes.` (a trailing dot reserves only IDs that start with `Soltes.`);
   - whether the prefix should be public (other owners may still publish under it, but only your
     packages get the verified check mark) or private (only you can publish under it); choose
     private;
   - why the prefix identifies you (your surname, and the packages already published under it).
3. The NuGet team checks the request against the
   [ID prefix reservation criteria](https://learn.microsoft.com/nuget/nuget-org/id-prefix-reservation)
   and answers by email. Once it is granted, nuget.org shows a verified check mark next to every
   `Soltes.*` package you own and rejects uploads of new `Soltes.*` IDs from other accounts.

Trusted publishing keeps working after the reservation: the short-lived key belongs to the policy
owner, which is the prefix owner.

The workflow also attaches the `.nupkg`/`.snupkg` files to a GitHub release. Pull-request builds
produce `0.1.0-ci.<run>` packages as artifacts.

The Lean package follows the same tags; require it with `rev = "v0.1.0"` and `subDir = "lean"`.
