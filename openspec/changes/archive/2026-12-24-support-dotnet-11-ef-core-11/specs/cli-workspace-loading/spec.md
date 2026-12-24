# Spec Delta

## ADDED Requirements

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
