# Design

## Context

See `proposal.md` for the motivation. These facts, checked on 2026-12-24, shape the approach:

- EF Core 11.0.1 and Npgsql's provider 11.0.0 ship only a `net11.0` library, so testing against them needs a `net11.0` test target and the .NET 11 SDK.
- Pomelo has no EF Core 11 release. The tests use its 9.0.0 assembly only as a compilation reference, already outside its declared EF Core range (`NU1608` is suppressed).
- Comparing the public API documentation of 10.0.12 and 11.0.1, `MinByAsync` and `MaxByAsync` are the only additions to `EntityFrameworkQueryableExtensions`. The bulk APIs have no additions or removals.
- The .NET 11 SDK's default language is C# 15. The CLI bundles Roslyn 5.9.0, and 5.12.0 and 5.13.0 have been published since.
- `EfPredicateScan` and several rules each keep their own list of terminals. Rules that match on the `Async` suffix, such as EFD016 and EFD018, should already see the new methods.

## Goals / Non-Goals

**Goals:**

- Prove both packages on .NET 11 without making the required CI check slower.
- Change nothing for projects on EF Core 10 and earlier.

**Non-Goals:**

- Retargeting the CLI to `net11.0`, or raising the analyzers' Roslyn 4.8 baseline.
- New rules. EF Core 11 has its own analyzer, `EF1004`, for `ToAsyncEnumerable` on a query.
- Following `FullJoin` in the chain proof. `Join` and `LeftJoin` aren't followed either, so such queries stay unreported.
- Reporting a complex-type property as unindexed. Before EF Core 11 the advice couldn't be followed.
- EFD037 and in-memory `MinBy`/`MaxBy` over a loaded list, which doesn't depend on EF Core 11.

## Decisions

### An opt-in `net11.0` test target

`EFDoctor.Analyzers.Tests` targets `net10.0`, and adds `net11.0` when the MSBuild property `EFDoctorTestNet11` is `true`. MSBuild reads environment variables as properties, so CI sets it once per job. `Directory.Packages.props` picks the EF Core and Npgsql versions by target framework.

- *Always multi-targeting* would make every contributor install the .NET 11 SDK, and would move the required check off the .NET 10 SDK, which most users still have.
- *A second test project* that links the sources would duplicate the project setup for no gain.

The shared tests run on both targets. Tests of `MinByAsync` and `MaxByAsync` compile only for `net11.0`. A test on `net10.0` checks that the rules ignore `MinBy` and `MaxBy` there.

### A parallel CI job

`build-and-test` keeps its name, its SDK, and its steps. A new job, `build-and-test-net11`, installs both SDKs, sets `EFDoctorTestNet11`, and runs the whole suite, so the CLI tests load their fixtures with the .NET 11 SDK. The jobs run in parallel, so a pull request shouldn't take longer. Making the new check required is a branch protection setting, which the maintainer changes.

`release.yml` runs the same tests in a job that `publish` depends on. `publish` keeps building the packages with the .NET 10 SDK, so the shipped binaries don't change compiler.

### Tests that need the .NET 11 SDK

The `net11.0` fixture stays out of the solution, like `EFD005.TestSample`, and is restored only when `EFDoctorTestNet11` is set. Its tests are skipped when the variable isn't set. When it is set and the SDK is missing, they fail, so CI can't skip them silently.

### Roslyn in the CLI

The CLI moves to the newest Roslyn 5.x that matches a released .NET 11 SDK. An older Roslyn may reject C# 15 syntax, and can't run a source generator that references a newer compiler, which would leave generated code out of the analysis. The analyzers' own reference stays at 4.8.

### One check for `MinBy` and `MaxBy`

A shared helper recognizes the four methods. They count only when `EntityFrameworkQueryableExtensions` declares `MaxByAsync`, which is true from EF Core 11. Checking for the method is more direct than comparing assembly versions. Overloads with a comparer don't count: they have no async counterpart, and a comparer can't be translated.

EFD019 also leaves out a nullable key. LINQ skips null keys, while SQL Server sorts nulls first in ascending order, so moving `MinBy` into the query could return a different row.

### Complex-type paths in EFD036

A filter column gets a dotted path from the lambda parameter, such as `Address.PostalCode`, which is how EF Core names a nested property in `HasIndex`. The path is only compared with the leading index columns. A match means the query is indexed. A path without a match is ignored, as today, so a navigation such as `o.Customer.Name` can't cause a new finding.

### Re-pinning the corpus

The three projects are re-pinned instead of added a second time, so their findings aren't counted twice. The old and new results are compared by rule and code, so verdicts on unchanged code carry over and only the rest is triaged.

## Risks / Trade-offs

- [The snapshot may write complex-type indexes in another form than `HasIndex("Address.PostalCode")`] → Generate a real EF Core 11 snapshot first, and base the test on it.
- [The Roslyn update may change how projects load] → Run the unchanged corpus before and after, before re-pinning, and explain every difference.
- [Conditional package versions may conflict with central transitive pinning] → Restore and build both targets as the first task.
- [Re-pinned projects may bring many new findings] → Any rule that falls below the 90% precision bar is fixed before 0.9.
- [Pomelo may not load next to EF Core 11] → If so, replace its reference in the `net11.0` tests with a stub assembly of the same name.

## Migration Plan

Everything merges to `dev`. Users have nothing to migrate. If the Roslyn update causes problems, it can be reverted alone.
