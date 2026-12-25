# EFDoctor

[![NuGet: EFDoctor.Analyzers](https://img.shields.io/nuget/v/EFDoctor.Analyzers.svg?label=EFDoctor.Analyzers)](https://www.nuget.org/packages/EFDoctor.Analyzers)
[![NuGet: EFDoctor](https://img.shields.io/nuget/v/EFDoctor.svg?label=EFDoctor%20CLI)](https://www.nuget.org/packages/EFDoctor)
[![CI](https://github.com/vuglll/EFDoctor/actions/workflows/ci.yml/badge.svg)](https://github.com/vuglll/EFDoctor/actions/workflows/ci.yml)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](LICENSE)

**Roslyn analyzers that catch EF Core performance and correctness bugs while you type.**

Add one package, and your IDE and build flag EF Core mistakes that survive code review: `SaveChanges` inside a loop, synchronous database calls in async code, unbounded `ToList`, cartesian `Include` chains, LINQ that EF Core can't translate, raw SQL built from strings, and more. Every diagnostic links to a rule page that explains the evidence, the likely cost, and the fix, and the mechanical fixes are one quick action away. It all runs inside the compiler, with no telemetry and nothing sent anywhere.

```bash
dotnet add package EFDoctor.Analyzers
```

> **Project status:** 0.x. EFD001 through EFD006, and EFD009 through EFD038 ship in the `EFDoctor.Analyzers` package and the `efdoctor` tool. Rules, options, and output may still change before 1.0; see the [roadmap](docs/roadmap.md).

## Found in real code, fixed upstream

EFDoctor is validated against open-source EF Core applications, and its findings hold up. In Microsoft's [eShop](https://github.com/dotnet/eShop) reference app, it found three `async` Catalog handlers making synchronous EF Core calls (EFD010). One ran once per item in an order:

```csharp
foreach (var orderStockItem in @event.OrderStockItems)
{
    var catalogItem = catalogContext.CatalogItems.Find(orderStockItem.ProductId); // EFD010
    ...
}
```

Each call blocked a thread-pool thread for a full database round trip. The fix, `await catalogContext.CatalogItems.FindAsync(...)`, was [merged into dotnet/eShop](https://github.com/dotnet/eShop/pull/1041).

Precision matters more than rule count, so every finding on the corpus gets a verdict. Across 10 projects, including eShop, Jellyfin, Bitwarden, Smartstore, Kavita, and ErsatzTV, EFDoctor reports 600 findings: 92 worth acting on, 484 correct but acceptable in context, 24 debatable, and **no open false positives**. Each rule's page names the acceptable cases. See the [validation corpus and results](validation/).

## Install

Add the package to every project at once, with central package management:

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="EFDoctor.Analyzers" Version="x.y.z" />

<!-- Directory.Build.props -->
<ItemGroup>
  <PackageReference Include="EFDoctor.Analyzers" PrivateAssets="all" />
</ItemGroup>
```

It needs the .NET 8 SDK or later, or Visual Studio 2022 17.8 or later, and works with any target framework. The rules are tested with EF Core 10 and EF Core 11. It adds nothing to your build output.

- **Severities follow confidence.** High-confidence findings are warnings. Medium-confidence and advisory findings are suggestions, so they show in the IDE without failing a build. Change any of them in `.editorconfig`, such as `dotnet_diagnostic.EFD005.severity = warning`.
- **Test projects are skipped.**
- **Quick actions** fix EFD002 (`Count() > 0` to `Any()`), EFD004 (move a filter or projection before `ToList`), EFD010 (await the async counterpart), EFD019 (reduce in the query), EFD026 (remove a redundant `Update`), and EFD029 (`OrderBy` to `ThenBy`).

The [usage guide](docs/usage.md#analyzer-package) covers severities, `.editorconfig`, suppression, and supported SDKs.

## CLI or analyzer package

The same rules also ship as a .NET tool, for a one-off audit or a CI gate without changing the repository:

```bash
dotnet tool install --global EFDoctor
efdoctor analyze path/to/App.sln
```

![efdoctor analyzing Microsoft's eShop](docs/assets/demo.svg)

<sub>Output of `efdoctor` 0.2.0 on eShop at commit `b4a4087`, trimmed to two of its findings.</sub>

| | `EFDoctor.Analyzers` (analyzer package) | `EFDoctor` (.NET tool) |
|---|---|---|
| Runs | In every build and in the IDE, as you type | When you run `efdoctor analyze`, locally or in CI |
| Shows | Compiler diagnostics linked to rule pages, with quick actions | A report with evidence, likely impact, and remediation; console or JSON |
| Setup | One package reference | Nothing in the repository; needs the .NET 10 runtime and a restored solution |
| Good for | Catching a problem while the code is being written | Auditing a codebase, CI gates, and reviewing every finding in context |

Use `--format json` for automation. The exit code is `0` for no findings, `1` for findings, and `2` when the target can't be analyzed. The [usage guide](docs/usage.md) covers every option.

## Rules

| Rule | Finding | Confidence |
|---|---|---|
| **EFD001** | `SaveChanges` or `SaveChangesAsync` executed inside a loop | High |
| **EFD002** | Query result used only to test existence: `Count` or `CountAsync` compared with zero instead of `Any` or `AnyAsync`, or `FirstOrDefault` used only as a null check | High / Medium |
| **EFD003** | Foreign key without a covering index in a SQL Server or PostgreSQL model snapshot | High |
| **EFD004** | Query materialized before filtering, projection, ordering, or paging that could run in SQL | High |
| **EFD005** | `ToList` or `ToListAsync` on a query with no recognized row bound | High / Medium / Advisory |
| **EFD006** | Multiple sibling collection `Include` paths that may cause a cartesian explosion | Medium |
| **EFD009** | `ToLower()` or `ToUpper()` on a column in a predicate, which prevents an index seek | Medium |
| **EFD010** | Synchronous EF Core database call (`ToList`, `Count`, `SaveChanges`, `Find`, …) inside an `async` method | Medium |
| **EFD011** | `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()` blocking on an EF Core async operation | High |
| **EFD012** | SQL built by interpolation or concatenation passed to `FromSqlRaw`, `ExecuteSqlRaw`, or `SqlQueryRaw` | High |
| **EFD013** | Load, loop, and save pattern that could be `ExecuteUpdate` or `ExecuteDelete` | Medium |
| **EFD014** | `Skip` pagination with no preceding `OrderBy`, so pages are non-deterministic | High |
| **EFD015** | Key list loaded from one query only to filter another with `Contains`, where a subquery saves a round trip | Advisory |
| **EFD016** | EF Core async call that leaves out the `CancellationToken` in scope, so cancellation doesn't stop the command | Advisory |
| **EFD017** | `Include` ignored by a later `Select` that projects only non-entity values | High |
| **EFD018** | EF Core async operation whose task is discarded instead of awaited | High |
| **EFD019** | Query materialized and immediately reduced, such as `ToList().First()`, or stored in a local that is used only for its count | High |
| **EFD020** | `IQueryable` local enumerated more than once, re-running the query each time | Medium |
| **EFD021** | `DbContext` held in a `static` field, which isn't thread-safe | High |
| **EFD022** | `StringComparison` overload in a query predicate, which EF Core can't translate and throws at runtime | High |
| **EFD023** | `Contains`, `EndsWith`, or a leading-wildcard `Like` on a column, which can't seek an index | Advisory |
| **EFD024** | Collection loaded in full by `Include` but only used filtered in memory, where a filtered `Include` filters in SQL | Advisory |
| **EFD025** | `Include` path that duplicates, or is covered by, another `Include` in the same query | High |
| **EFD026** | `Update(entity)` on an entity the method loaded with tracking, which writes every column | Advisory |
| **EFD027** | Two EF Core operations running at once on the same `DbContext`, which throws at run time | High |
| **EFD028** | Method of the application inside a query filter or ordering, which EF Core can't translate and throws at runtime | High |
| **EFD029** | Second `OrderBy` that discards an earlier ordering where `ThenBy` was meant | High |
| **EFD030** | Query returned after its `DbContext` is disposed, so the caller's enumeration throws | High |
| **EFD031** | LINQ composed over a stored-procedure call in `FromSqlRaw`, which EF Core can't compose and throws at runtime | High |
| **EFD032** | Change to an entity loaded with `AsNoTracking`, then `SaveChanges`, which silently saves nothing | High |
| **EFD033** | `DbContext` taken by a singleton or hosted service, which shares one context across requests | High |
| **EFD034** | `Database.EnsureCreated()` on a context that has migrations, which bypasses the migration history | High |
| **EFD035** | Model snapshot column that SQL Server can't index (`nvarchar(max)`), or a `decimal` left at `decimal(18,2)` | High / Advisory |
| **EFD036** | Query filter whose columns lead no index in the model snapshot, which may scan the table | Advisory |
| **EFD037** | Entities materialized into a local when the method reads only a few of their columns | Advisory |
| **EFD038** | `ExecuteUpdate` or `ExecuteDelete` after entities of the same type were loaded with tracking, which leaves them stale | High / Medium |

Each rule has a reference page in [`docs/rules/`](docs/rules/) with what triggers it, what deliberately doesn't, the remediation, and how to suppress it. [Rule boundaries](docs/rules/README.md) summarizes how far each rule follows your code.

## Documentation

- [Usage](docs/usage.md): commands, options, exit codes, JSON output, installation, the analyzer package, and the trust boundary
- [Suppressing findings](docs/suppression.md): pragmas, `.editorconfig`, and `SuppressMessage`
- [Rules](docs/rules/): one page per rule, and the [rule boundaries](docs/rules/README.md)
- [Roadmap](docs/roadmap.md): candidate rules, priorities, and the quality bar every rule meets
- [Development](docs/development.md): building, testing, and how the repository is organized
- [Changelog](CHANGELOG.md)

## Principles

- **Evidence over guesses:** every finding explains what matched, and where.
- **Precision over rule count:** a few trusted rules beat dozens of noisy warnings.
- **Context-aware guidance:** remediation names the legitimate exceptions.
- **Local first:** no telemetry, no network calls, no source upload.

## Contributing

Bug reports, especially false positives, and pull requests are welcome. Start with [`CONTRIBUTING.md`](CONTRIBUTING.md). To report a vulnerability, see [`SECURITY.md`](SECURITY.md).

## License

EFDoctor is licensed under the [Apache License, Version 2.0](LICENSE). Copyright 2026 Nemanja Markovic; see [`NOTICE`](NOTICE).
