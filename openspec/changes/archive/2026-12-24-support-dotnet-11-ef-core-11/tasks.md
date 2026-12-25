# Tasks

## 1. Test against EF Core 11

- [x] 1.1 Install the .NET 10 and 11 SDKs side by side in a folder of their own, leaving the system installation alone; verify `dotnet --list-sdks` there shows both.
- [x] 1.2 Add the opt-in `net11.0` target to `EFDoctor.Analyzers.Tests`, with EF Core and Npgsql versions by target framework in `Directory.Packages.props`; verify that the solution builds with the .NET 10 SDK alone, and that both targets build with `EFDoctorTestNet11=true`.
- [x] 1.3 Run the analyzer suite on `net11.0` and fix what fails; verify both targets pass.
- [x] 1.4 Document the property and the optional SDK in `docs/development.md` and `CONTRIBUTING.md`; verify the documented command runs as written.

## 2. CLI on .NET 11

- [x] 2.1 Run the corpus at its current pins, then update the CLI's Roslyn packages and run it again; verify there is no unexplained difference, and that `RepositoryConsistencyTests` still finds the analyzers on Roslyn 4.8.
- [x] 2.2 Add a `net11.0` fixture with EF Core 11, C# 15 syntax, and a source generator, restored only when `EFDoctorTestNet11` is set, and its end-to-end tests; verify they pass with the .NET 11 SDK, are skipped without the variable, and fail when it's set and the SDK is missing.
- [x] 2.3 Test the packed tool on the .NET 11 runtime, and the analyzer package in a .NET 11 SDK build; verify both report the expected finding.
- [x] 2.4 Update `docs/usage.md` and both `PACKAGE.md` files where they state supported versions; verify the documentation tests pass.

## 3. CI and release

- [x] 3.1 Add the `build-and-test-net11` job to `ci.yml`; verify on the pull request that it runs both test targets with no skipped .NET 11 test, and that `build-and-test` keeps its name and takes about as long as before.
- [x] 3.2 Add the .NET 11 test job to `release.yml`, and make `publish` depend on it; verify the workflow parses and `publish` still uses the .NET 10 SDK.

## 4. `MinBy` and `MaxBy`

- [x] 4.1 Add the shared check and use it in EFD010, EFD019, EFD020, EFD024, EFD026, EFD028, EFD032, and EFD038; verify each rule's new scenarios on `net11.0`, and that `net10.0` reports nothing for them.
- [x] 4.2 Verify with tests that the EFD010 and EFD019 code fixes produce `MaxByAsync`, and that EFD016 and EFD018 report it, changing the code only if a test fails.
- [x] 4.3 Update the eight rule pages; verify the documentation tests pass.

## 5. Other EF Core 11 changes

- [x] 5.1 Generate an EF Core 11 migration with an index on a complex-type property, and use its snapshot in an EFD036 test; verify the test fails before the fix.
- [x] 5.2 Match complex-type paths against leading index columns in EFD036, including snapshots from other projects, and update its rule page; verify the EFD036 tests pass on both targets.
- [x] 5.3 Test EFD003, EFD034, EFD035, and EFD036 against that generated migration, with its file-scoped namespace, `LastMigrationId`, and ID-based class name; verify they give the same results as with an EF Core 10 migration.
- [x] 5.4 Update the EFD006 and EFD034 pages for the changed split-query and `Migrate` behavior; verify each statement against Microsoft's breaking-changes page.

## 6. Validation and integration

- [x] 6.1 Re-pin eShop, Jellyfin, and Ardalis's template to commits that use EF Core 11, and run the corpus; verify every project is analyzed completely.
- [x] 6.2 Triage the new and changed findings, and update `validation/FINDINGS.md` and `SUMMARY.md`; verify there is no `TODO` and every rule meets the 90% precision bar.
- [x] 6.3 Update the CHANGELOG, the roadmap, and the change list in `docs/development.md`; verify the repository consistency tests pass.
- [x] 6.4 Run the full suite with each SDK, and `openspec validate support-dotnet-11-ef-core-11 --strict`; verify everything passes.

## Workflow follow-up

- Archive the change after the pull request's CI passes.
- Ask the maintainer to make `build-and-test-net11` a required check on `dev` and `main`.
- Releasing 0.9.0 is a separate step that needs the maintainer's go-ahead.
