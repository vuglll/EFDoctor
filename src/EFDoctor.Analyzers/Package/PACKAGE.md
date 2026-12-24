# EFDoctor.Analyzers

Roslyn analyzers that find EF Core performance and correctness problems in every build and in the IDE.

They report evidence-based findings, such as `SaveChanges` inside a loop, a query materialized before filtering, a synchronous database call in async code, or an EF Core task that is never awaited. Everything runs inside the compiler: there is no telemetry, network call, or source upload.

These are the same rules as the [`EFDoctor`](https://www.nuget.org/packages/EFDoctor) command-line tool. Use the tool for a full report with evidence, likely impact, and remediation, or for JSON output in CI. Use this package to see findings while you write code.

Its findings hold up in real code: three synchronous EF Core calls it found in Microsoft's eShop reference app were [fixed upstream](https://github.com/dotnet/eShop/pull/1041). On a corpus of 10 open-source EF Core applications, it has no open false positives.

> **0.x.** Rules and defaults may still change before 1.0.

## Install

```bash
dotnet add package EFDoctor.Analyzers
```

Or once for every project, with central package management:

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="EFDoctor.Analyzers" Version="x.y.z" />

<!-- Directory.Build.props -->
<ItemGroup>
  <PackageReference Include="EFDoctor.Analyzers" PrivateAssets="all" />
</ItemGroup>
```

The analyzers need the .NET 8 SDK or later, or Visual Studio 2022 17.8 or later. The project can target any framework. The rules are tested with EF Core 10 and EF Core 11.

## Severities

Each finding has a confidence, and its default severity follows it:

| Confidence | Default severity |
|---|---|
| High | `warning` (`suggestion` for the cleanup rule EFD025) |
| Medium | `suggestion` |
| Advisory | `suggestion` |

So only high-confidence findings can fail a build that treats warnings as errors. Change a rule's severity in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.EFD010.severity = warning   # raise a medium-confidence rule
dotnet_diagnostic.EFD023.severity = none      # turn a rule off
```

## Test projects

Test projects are skipped: a project with `IsTestProject` set to `true`, or one that references xunit, NUnit, the Visual Studio test platform, or `Microsoft.NET.Test.Sdk`. To analyze one anyway, set this in its project file:

```xml
<PropertyGroup>
  <EFDoctorAnalyzeTestProjects>true</EFDoctorAnalyzeTestProjects>
</PropertyGroup>
```

## Rules and suppression

The rules are listed with their confidence in the [project README](https://github.com/vuglll/EFDoctor#rules). Every diagnostic links to its [rule page](https://github.com/vuglll/EFDoctor/tree/main/docs/rules), which describes what triggers the rule, what deliberately doesn't, and the fix. Suppress an intentional finding with standard Roslyn mechanisms (`#pragma warning disable EFD001`, `.editorconfig`, or `[SuppressMessage]`), and record why.

## Code fixes

For the mechanical remediations, the IDE offers a quick action that applies the fix. Four are available so far:

- EFD002: replace a count compared for existence with `Any`, or its negation.
- EFD010: await the async counterpart of the synchronous call, passing a `CancellationToken` in scope.
- EFD019: drop the materialization and reduce in the query, in async form when it was awaited.
- EFD029: replace the discarding `OrderBy` with `ThenBy`.

The fixes ship in this package, in `EFDoctor.CodeFixes.dll`, which only IDEs load. The command-line build ignores it.

## License

Apache-2.0. See the `NOTICE` file included in the package.
