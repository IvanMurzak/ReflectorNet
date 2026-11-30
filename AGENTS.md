# AGENTS.md

ReflectorNet is discontinued: its code moved to MCP-Plugin-dotnet (`src/ReflectorNet/` of McpPlugin.Common and McpPlugin, copied
from 7d2bbf1). This repo only builds the `com.IvanMurzak.ReflectorNet` NuGet package, an assembly of type forwards for assemblies
compiled against ReflectorNet 5. Add no types here; fix and extend the code in MCP-Plugin-dotnet.

## Build / test

```bash
dotnet build --configuration Release
dotnet test --configuration Release --verbosity normal   # net8.0 + net9.0 + net10.0
dotnet pack ReflectorNet/ReflectorNet.csproj --configuration Release --output ./packages
```

## Layout

- `ReflectorNet/` — the only packed project: `Forwards.cs`, assembly name `ReflectorNet`, depends on `com.IvanMurzak.McpPlugin`.
- `ReflectorNet.Compat/` — an assembly compiled against the published ReflectorNet 5.7.0 and McpPlugin 8.26.1.
- `ReflectorNet.Tests/` — runs it against this repo's ReflectorNet and compares with 5.7.0; `PublicTypes-5.7.0.txt` says where
  every public type of 5.7.0 is, `RemovedMembers-5.7.0.txt` which members of the moved ones are gone (a type or member moved or
  removed in MCP-Plugin-dotnet changes these lists and `Forwards.cs`).
- `prerelease-packages/` — temporary: the unreleased McpPlugin packages the facade depends on (`Directory.Build.props`).
- `commands/` — maintainer PowerShell scripts (version bump, release notes).
- `.github/workflows/` — PR build/test (`pull_request.yml`) and the dispatch-only release (`docs/agents/release.md`).
