# cli-workspace-loading Specification

## Purpose
Defines how the CLI works around MSBuildWorkspace load limitations, so that projects `dotnet build` accepts are analyzed rather than reported as unanalyzable.

## Requirements

### Requirement: Load multi-targeted projects whose framework list contains whitespace
The CLI SHALL load a multi-targeted project whose `TargetFrameworks` value, after property evaluation, has whitespace or line breaks around or between its entries, or empty entries. It SHALL analyze the project exactly as if the list had been written on one line without whitespace. The CLI SHALL NOT modify any file in the analyzed repository to do so. Single-targeted projects SHALL load as before.

#### Scenario: Framework list spans several lines
- **WHEN** a restored project that uses EF Core sets `TargetFrameworks` to a value that has one target framework on its own indented line
- **THEN** the CLI analyzes the project and reports its findings, and writes no EF resolution warning

#### Scenario: Framework list with several entries separated by line breaks
- **WHEN** a restored project sets `TargetFrameworks` to two target frameworks separated by `;` and line breaks, with a trailing `;`
- **THEN** the CLI analyzes the project for its target frameworks and reports its findings once per location

### Requirement: Analyze .NET 11 projects
The CLI SHALL analyze a project that targets `net11.0`, references EF Core 11, and uses C# 15 syntax or source generators built for the .NET 11 compiler, when the .NET 11 SDK is installed. It SHALL do so on the .NET 10 runtime and on the .NET 11 runtime.

#### Scenario: Project on .NET 11
- **WHEN** a restored `net11.0` project with EF Core 11 and C# 15 syntax calls `SaveChanges` inside a loop, and is analyzed with the .NET 11 SDK
- **THEN** the analysis is complete and reports EFD001

#### Scenario: Source generator for the .NET 11 compiler
- **WHEN** the project's code depends on a source generator that references the .NET 11 SDK's compiler version
- **THEN** the generator runs, and the analysis is complete

#### Scenario: Tool on the .NET 11 runtime
- **WHEN** the installed `efdoctor` tool runs on the .NET 11 runtime
- **THEN** it produces the same findings and exit code as on the .NET 10 runtime
