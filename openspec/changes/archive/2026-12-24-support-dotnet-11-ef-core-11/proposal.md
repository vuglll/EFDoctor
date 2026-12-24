# Proposal

## Why

.NET 11 and EF Core 11 are released, and eShop, Jellyfin, and Ardalis's Clean Architecture template already use them. EFDoctor should run there, but nothing proves it: every test compiles against EF Core 10. The rules also don't know EF Core 11's new query operators, and EFD036 can report a false positive when a model snapshot indexes a complex-type property.

## What Changes

- **Tests:** the analyzer suite also runs on `net11.0` against EF Core 11, and the CLI suite also runs with the .NET 11 SDK. A new CI job does both on every pull request, in parallel with the current one. A release doesn't publish unless the same tests pass.
- **CLI:** the CLI's bundled Roslyn is updated so that it can load C# 15 projects and run source generators built for the .NET 11 compiler. A `net11.0` fixture covers it.
- **`MinBy` and `MaxBy`:** EF Core 11 translates them and adds `MinByAsync` and `MaxByAsync`. The rules that list query terminals recognize them: EFD010, EFD019, EFD020, EFD024, EFD026, EFD028, EFD032, and EFD038. With EF Core 10 and earlier, which can't translate them, nothing changes.
- **EFD036:** a filter on a complex-type property, such as `c.Address.PostalCode`, counts as indexed when the snapshot has an index that starts with that path. EF Core 11 is the first version that allows such an index.
- **Rule pages:** EFD006 and EFD034 describe EF Core 11's changed behavior. A split query now throws when a concurrent change breaks its results, and `Migrate` throws when there are no migrations.
- **Validation corpus:** eShop, Jellyfin, and Ardalis's template move to commits that use EF Core 11, and their findings are triaged again.

There are no breaking changes. The packages keep their targets: `netstandard2.0` with Roslyn 4.8 for the analyzers, and `net10.0` for the CLI.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `public-release`: CI and releases also test with the .NET 11 SDK and EF Core 11. The CI requirement is also corrected to match when the Windows job really runs.
- `cli-workspace-loading`: loading `net11.0` and C# 15 projects.
- `efd010-sync-db-call-in-async`, `efd019-materialize-then-reduce`, `efd020-multiple-enumeration`, `efd024-include-filtered-in-memory`, `efd026-update-on-tracked-entity`, `efd028-client-method-in-query`, `efd032-untracked-change-lost`, `efd038-stale-tracked-entities`: recognizing `MinBy` and `MaxBy`.
- `efd036-unindexed-predicate-column`: indexes on complex-type properties.

## Impact

- **Code:** a shared check for EF Core's `MinByAsync`/`MaxByAsync`, the eight rules above, and `UnindexedPredicateColumnAnalyzer`.
- **Dependencies:** Roslyn in the CLI, and EF Core 11 and Npgsql 11 for the `net11.0` tests only.
- **Tests and CI:** `EFDoctor.Analyzers.Tests`, `EFDoctor.Cli.Tests`, a new fixture, `ci.yml`, and `release.yml`.
- **Docs:** the affected rule pages, `docs/usage.md`, `docs/development.md`, `CONTRIBUTING.md`, the roadmap, the CHANGELOG, and the validation documents.
- **Contributors:** the .NET 10 SDK is still enough to build and test. The .NET 11 SDK is needed only for the extra tests and for validating the EF Core 11 corpus projects.
