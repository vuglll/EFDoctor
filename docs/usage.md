# Usage

## Analyze a solution or project

Restore or build the target first; EFDoctor never runs `restore`. Then:

```bash
efdoctor analyze path/to/App.sln
efdoctor analyze path/to/App.csproj --format json --quiet
```

Command shape:

```text
efdoctor analyze <solution-or-project-path> [--format console|json] [--quiet] [--no-color] [--include-test-projects]
```

`efdoctor --version` prints the tool version, and `efdoctor --help` prints usage, options, and exit codes.

- Console output is the default. It includes the rule, severity, confidence, source range, evidence, likely impact, remediation, and documentation key.
- `--format json` reserves standard output for JSON, and implies no color.
- `--quiet` suppresses nonessential progress or decoration, but not the requested report or errors.
- `--no-color` removes ANSI color sequences, for automation.
- `--include-test-projects` analyzes test projects too. By default they are skipped; when included, their findings are reported at Advisory confidence and `Info` severity.
- Findings are ordered by normalized source path, start line and column, end line and column, and rule ID.

### Exit codes

| Code | Meaning |
|---:|---|
| `0` | Analysis completed successfully with no findings. |
| `1` | Analysis completed successfully with one or more findings. |
| `2` | The input was invalid, or analysis could not complete. |

Exit code `1` is a successful scan result, not an EFDoctor failure.

### JSON schema version 1

JSON reports contain a numeric `schemaVersion: 1`, a `summary.findingCount`, and an ordered `findings` array. Every finding includes `ruleId`, `ruleTitle`, `severity`, `confidence`, `message`, `sourceFile`, one-based `range` coordinates, `evidence`, `likelyImpact`, `suggestedRemediation`, and `documentationReference`.

Invalid-input and analysis failures in JSON mode use the same schema version, with an `error` object that has stable `code` and `message` fields.

### Projects whose EF Core types don't resolve

Every rule needs EF Core types. A project whose source uses EF Core (a `using Microsoft.EntityFrameworkCore…` directive), but whose compilation can't resolve `DbContext`, would otherwise look clean. That happens when the project isn't restored, or when its design-time build fails. EFDoctor doesn't analyze such a project. Instead:

- It writes `EFDoctor warning: …` to standard error, naming the project and including up to three of its load diagnostics. This happens in console and JSON modes alike, and even with `--quiet`. Standard output and the JSON schema are unchanged.
- If no project that uses EF Core could be analyzed, the run fails with exit code `2` instead of reporting no findings.

### Loading multi-targeted projects

Roslyn's MSBuildWorkspace splits a project's `TargetFrameworks` list on `;` without trimming. So a list written across several lines fails its design-time build, even though `dotnet build` accepts it.

EFDoctor works around this without touching the analyzed repository. It loads targets with the MSBuild global property `CustomAfterMicrosoftCommonCrossTargetingTargets` pointing to `build/EFDoctor.Workspace.targets`, which ships with the tool. That file:
- removes whitespace and empty entries from `TargetFrameworks` in a multi-targeted project's outer evaluation;
- then imports the SDK's default file for that hook, if one exists.

Single-targeted projects never import it. A project that sets `CustomAfterMicrosoftCommonCrossTargetingTargets` itself has its value replaced during analysis.

## Install

EFDoctor is published on nuget.org as the `EFDoctor` .NET tool, with the command `efdoctor`. Install it globally, so `efdoctor` works from any directory:

```bash
dotnet tool install --global EFDoctor
efdoctor --version
```

Global tools are installed in `~/.dotnet/tools` (`%USERPROFILE%\.dotnet\tools` on Windows). If `efdoctor` isn't found, add that directory to your `PATH`.

Or install it as a local tool, pinned in a repository's tool manifest (`dotnet-tools.json`):

```bash
dotnet new tool-manifest
dotnet tool install EFDoctor
dotnet efdoctor analyze App.sln
```

Update or remove it:

```bash
dotnet tool update --global EFDoctor
dotnet tool uninstall --global EFDoctor
```

### Prerequisites

- The .NET 10 runtime or later. EFDoctor is tested on .NET 10 and .NET 11, with EF Core 10 and EF Core 11.
- A .NET SDK that can build the analyzed project. The SDK is resolved from the target's own directory, so a `global.json` in the target repository is honored no matter where you run `efdoctor`. If no installed SDK satisfies it, EFDoctor exits with code `2` and names the SDK version to install. In JSON mode, standard output then holds only the error envelope.
- A target that has already been restored or built.
- Only analyze repositories you trust, because loading a project runs its MSBuild logic (see [Trust boundary](#trust-boundary)).

### Build and install from source

To try unreleased changes, pack the tool from a checkout and install it from the output folder:

```bash
dotnet pack src/EFDoctor.Cli/EFDoctor.Cli.csproj -c Release -o artifacts
# creates artifacts/EFDoctor.<version>.nupkg and a matching .snupkg symbols package
dotnet tool update --global EFDoctor --add-source ./artifacts
```

NuGet caches each package version, so a rebuilt package with an unchanged `<Version>` is not picked up by `install` or `update`. Bump the version in `Directory.Build.props`, or delete `~/.nuget/packages/efdoctor/<version>`, before reinstalling.

### Package contents

The package declares the Apache-2.0 license. It includes `NOTICE`, [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) for the bundled Roslyn and runtime libraries, and [`CHANGELOG.md`](../CHANGELOG.md). It carries repository and project URLs, and Source Link, only when the build property `EFDoctorRepositoryUrl` is set.

## Analyzer package

`EFDoctor.Analyzers` runs the same rules inside the compiler: in every build, and in the IDE as you type. It adds nothing to your build output and has no dependencies.

Add it to one project:

```bash
dotnet add package EFDoctor.Analyzers
```

Or add it once for every project, with central package management:

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="EFDoctor.Analyzers" Version="x.y.z" />

<!-- Directory.Build.props -->
<ItemGroup>
  <PackageReference Include="EFDoctor.Analyzers" PrivateAssets="all" />
</ItemGroup>
```

The analyzers need the .NET 8 SDK or later, or Visual Studio 2022 17.8 or later. The analyzed project can target any framework. Each diagnostic links to its rule page.

### Default severities

A diagnostic's default severity follows the confidence of its finding:

| Confidence | Default severity | Rules |
|---|---|---|
| High | `warning` | EFD001, EFD003, EFD004, EFD011, EFD012, EFD014, EFD017 through EFD019, EFD021, EFD022, EFD027 through EFD034, and the high-confidence findings of EFD002, EFD005, EFD035, and EFD038 |
| High, cleanup | `suggestion` | EFD025 |
| Medium | `suggestion` | EFD006, EFD009, EFD010, EFD013, EFD020, and the medium-confidence findings of EFD002 (a null-checked `FirstOrDefault`), EFD005, and EFD038 |
| Advisory | `suggestion` | EFD015, EFD016, EFD023, EFD024, EFD026, EFD036, EFD037, and the advisory findings of EFD005 and EFD035 |

So only a high-confidence finding can fail a build that treats warnings as errors. Suggestions appear in the IDE, but not in command-line build output. The CLI reports every finding, and its report severities are not affected: there, a medium-confidence finding is a `Warning`.

Change a rule's severity in `.editorconfig`. The configured severity applies to all of that rule's findings:

```ini
[*.cs]
dotnet_diagnostic.EFD010.severity = warning   # raise a medium-confidence rule
dotnet_diagnostic.EFD001.severity = error     # fail the build on a rule
dotnet_diagnostic.EFD023.severity = none      # turn a rule off
```

[Suppressing findings](suppression.md) covers pragmas and `SuppressMessage`.

### Test projects

The analyzers skip test projects, as the CLI does by default. A test project is one with the MSBuild property `IsTestProject` set to `true`, or one that references a test framework's core assembly: xunit, NUnit, the Visual Studio test framework, or `Microsoft.NET.Test.Sdk`. An assertion library alone, such as `xunit.assert`, doesn't make a project a test project. To analyze a test project anyway, set this in its project file:

```xml
<PropertyGroup>
  <EFDoctorAnalyzeTestProjects>true</EFDoctorAnalyzeTestProjects>
</PropertyGroup>
```

Its findings then have the same severities as anywhere else.

EFD006 doesn't report when the project configures split queries by default with `UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)`. The analyzers see one project at a time. When the context is configured in another project, such as the web host, tell them in a `.globalconfig` file in the data project:

```ini
is_global = true
efdoctor.split_query_by_default = true
```

The `efdoctor` CLI sees every project it scans, so it doesn't need this.

### Build and reference from source

```bash
dotnet pack src/EFDoctor.Analyzers/EFDoctor.Analyzers.csproj -c Release -o artifacts
# creates artifacts/EFDoctor.Analyzers.<version>.nupkg
```

Add `./artifacts` as a package source to reference it.

## Trust boundary

EFDoctor includes no telemetry, HTTP client, update check, license validation, source upload, or hosted component. Once the target and its dependencies are available locally, the CLI doesn't invoke restore and doesn't initiate network calls. The analyzer package runs inside the compiler and makes no network calls either.

Project loading uses Roslyn's MSBuild workspace. MSBuild can execute design-time targets authored by the project being analyzed, so only analyze repositories you trust. Local-first operation keeps EFDoctor from transmitting source or findings, but it isn't a sandbox for untrusted MSBuild logic. Restore or build the target yourself before analysis, so its SDKs and dependencies are already present.
