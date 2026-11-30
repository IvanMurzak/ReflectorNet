# CI/CD

- **PR workflow** (`pull_request.yml`): build + test on ubuntu with .NET 8.0, 9.0 and 10.0, publishes trx test results
- **Release workflow** (`release.yml`): `workflow_dispatch` only — merging to `main` publishes nothing. Reads the version from `ReflectorNet.csproj` `<Version>`, runs tests + pack, publishes the NuGet package (via `deploy.yml`), verifies it is live, then creates the tag and GitHub Release. Supports `dry_run=true`.

## The facade's release

Version 6.0.0, after McpPlugin's: pin the published McpPlugin, delete `prerelease-packages/` and its entry in `Directory.Build.props`, set
`<Version>` to 6.0.0 — all in one commit — then dispatch. Packing a stable version with a `-dev` McpPlugin fails (NU5104). A McpPlugin with MCPP001
refuses a `ReflectorNet.dll` whose assembly version is below 6.0.0, the facade's own too: `<AssemblyVersion>` is 6.0.0.0 for that (it stays, whatever
`<Version>` is), and the message of MCPP001 sends users to the package 6.0.0, so no lower one may be released. `-dev` versions are not
written to `<Version>`: `commands/bump-version.ps1` reads digits and dots only.

## Versioning

Version is defined in `ReflectorNet/ReflectorNet.csproj` `<Version>` element. A release is a version bump merged to `main` followed by a human dispatch of `release.yml`; do not bump the version or dispatch a release unless asked.
