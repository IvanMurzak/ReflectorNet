# ReflectorNet (discontinued)

[![NuGet](https://img.shields.io/nuget/v/com.IvanMurzak.ReflectorNet?label=NuGet)](https://www.nuget.org/packages/com.IvanMurzak.ReflectorNet/)

ReflectorNet has no code of its own any more. What was left of it is part of
[MCP-Plugin-dotnet](https://github.com/IvanMurzak/MCP-Plugin-dotnet), with the same namespaces and type names:

| ReflectorNet 5 | Now |
| --- | --- |
| `Reflector` (JSON, JSON Schema, new instances and defaults), `JsonSerializer`, `JsonSchema`, JSON converters, `TypeUtils`, `AssemblyUtils`, `MethodUtils`, `StringUtils`, `MimeType`, `Consts`, `Logs`, `MethodRef`, `MethodData`, extension methods | `com.IvanMurzak.McpPlugin.Common` |
| `MethodWrapper`, `MainThread` | `com.IvanMurzak.McpPlugin` |
| The object layer: `SerializedMember`, reflection converters, `Reflector.Converters` (registry, type blacklist), `Serialize`, `Deserialize`, `TryModify`, `TryPatch`, `View`, `Grep`, `TryReadAt`, `TryModifyAt`, `MethodCall`, `FindMethod`, `AllMethods`, `AreEqual`, `Reflector.Error`, `TypeUtils.GetTypeWith…Priority`, `Print`, and their exceptions | gone; use [RQL](https://github.com/IvanMurzak/RQL) |

## Move your project

Replace the package reference; `using` lines stay as they are.

```diff
-<PackageReference Include="com.IvanMurzak.ReflectorNet" Version="5.7.0" />
+<PackageReference Include="com.IvanMurzak.McpPlugin" Version="..." />
```

Do not keep ReflectorNet 5 next to a McpPlugin that contains these types. The compiler reports `CS0433` (the type exists in both
assemblies). An already compiled plugin fails with `MissingMethodException` where it hands a ReflectorNet type to McpPlugin
(`McpPluginBuilder.Build(reflector)`, `new RunTool(reflector, …)`), but where it does not, nothing fails: its `MainThread.Instance`
and its `JsonSchemaConverter` are those of the old assembly, which McpPlugin does not know.

## The `com.IvanMurzak.ReflectorNet` package

Only for assemblies compiled against ReflectorNet 5: an assembly with the same name whose types are forwarded to McpPlugin, on which
the package depends. On .NET a removed type fails with `TypeLoadException`, a removed member with `MissingMethodException`; both name
it. Mono can be less clear, and worse: a class that derives from a removed type (a reflection converter) can hide the other types of its
assembly from a scan. Rebuild such a plugin.
[`PublicTypes-5.7.0.txt`](ReflectorNet.Tests/PublicTypes-5.7.0.txt) lists where every public type of 5.7.0 is.

## License

[Apache License 2.0](LICENSE). Copyright (c) Ivan Murzak.
