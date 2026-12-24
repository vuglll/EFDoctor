# Roadmap

EFDoctor finds EF Core performance and correctness problems that survive code review. It runs locally, and every finding carries its evidence, a confidence level, and a remediation. This page lists what is shipped, what could come next, and how a rule earns its place.

Nothing below is a promise. A candidate becomes a rule only when it passes the quality bar.

## Principles

- **Precision over rule count.** A few trusted rules beat dozens of noisy ones. A noisy rule is the fastest way to lose the trust of experienced developers.
- **Evidence over guesses.** Every finding shows what matched, where, and why it matters.
- **Context-aware guidance.** Remediation names the legitimate exceptions.
- **Local first.** Source code and database information never leave the machine.

## Shipped

| Area | Rules |
|---|---|
| Round trips and batching | EFD001 `SaveChanges` in a loop, EFD013 load-modify-save that could be `ExecuteUpdate`/`ExecuteDelete` |
| Query shape | EFD002 result used only to test existence, EFD004 premature materialization, EFD005 unbounded materialization, EFD006 cartesian `Include`, EFD019 materialize-then-reduce, EFD020 repeated enumeration, EFD025 redundant `Include`, EFD037 entities loaded for a few columns (advisory), EFD015 key list loaded only to filter another query (advisory), EFD024 `Include`d collection filtered in memory (advisory), EFD026 `Update` on an entity the context already tracks (advisory) |
| Correctness | EFD014 unordered pagination, EFD017 `Include` dropped by `Select`, EFD022 untranslatable `StringComparison`, EFD028 method of the application in a query filter or ordering, EFD029 `OrderBy` that discards an earlier ordering, EFD031 LINQ composed over a stored-procedure call, EFD032 change to an `AsNoTracking` entity that is never saved, EFD034 `EnsureCreated` on a context that uses migrations, EFD038 bulk operation that leaves tracked entities stale |
| Async and lifetime | EFD010 sync database call in async code, EFD011 blocking on EF async, EFD018 unawaited EF task, EFD021 static `DbContext`, EFD027 concurrent operations on one `DbContext`, EFD030 query returned after its `DbContext` is disposed, EFD033 `DbContext` captured by a singleton, EFD016 `CancellationToken` not passed (advisory) |
| Safety | EFD012 raw SQL built from interpolation or concatenation |
| Indexing and sargability | EFD003 foreign key without an index (SQL Server, PostgreSQL), EFD009 `ToLower`/`ToUpper` on a column, EFD023 leading-wildcard search (advisory), EFD035 indexed `nvarchar(max)` and defaulted `decimal` in the model snapshot, EFD036 query filter on a column without an index (advisory) |

Each rule's contract is in `openspec/specs/`, and its reference page is in [`docs/rules/`](rules/). Every rule ships in both the `efdoctor` tool and the `EFDoctor.Analyzers` package.

## The quality bar

Every rule defines:

1. **Trigger:** the exact syntax, semantic model, or EF metadata that produces a finding.
2. **Non-trigger:** legitimate variants that must not be reported.
3. **Evidence:** the file, line, and expression or model element, and why it matched.
4. **Impact:** the likely database or application cost, without claiming a measured impact.
5. **Remediation:** a safe suggestion, plus the cases where it does not apply.
6. **Confidence:** high, medium, or advisory.
7. **Tests:** positive, negative, edge-case, and regression fixtures.

A rule ships only when:

- it has at least ten positive and ten negative fixtures, with no known false positive among the negatives;
- it reaches at least 90% precision on a corpus of real EF Core projects, where advisory findings don't count as high-confidence results;
- every finding points to actionable evidence, not just a generic best practice;
- an intentional finding can be suppressed with a documented mechanism.

The corpus and the harness that measures precision are in [`validation/`](../validation/).

## Candidate rules

Value, static detectability, and false-positive risk are estimates. Rules marked advisory would ship at advisory confidence to protect trust.

| ID | Candidate | Value | Detectability | False-positive risk | Tier |
|---|---|---|---|---|---|
| EFD007 | Read-only query that appears to need `AsNoTracking` | Medium | Low-Medium | High | Held back |
| EFD008 | Lazy loading or navigation access in a loop (N+1) | High | Low-Medium | High | Held back |

### Why this order

- **EFD007 and EFD008** are valuable but depend on context the analyzer can't see, so they would be noisy. They stay held back until there's a precise formulation.

## Cross-cutting work

These improve existing rules rather than adding new ones:

- **Code fixes.** `EFDoctor.Analyzers` ships quick-action fixes for EFD002, EFD004, EFD010, EFD019, EFD026, and EFD029.
- **Validation.** Keep growing the corpus, and triage every finding against the 90% precision bar.
- **Recall for 0.8.0.** Gaps the validation corpus found:
  - EFD036 reads model snapshots from other projects in a CLI scan, since most applications keep migrations in a separate project;
  - the chain proof follows a simple `IQueryable` extension method in the same solution that only composes the query, such as Kavita's `WhereIf`;
  - EFD037 follows a result through `Where`, `OrderBy`, or `First` before its columns are read;
  - Mapster's `ProjectToType` as a projection, EFD017 for an `Include` dropped by `ProjectTo`, and EFD033 one dependency deep, as eShop's `GracePeriodManagerService` needs.
- **.NET 11 and EF Core 11 for 0.9.0.** The suite runs against EF Core 10 and 11 in CI, the CLI is tested with the .NET 11 SDK, the rules recognize EF Core 11's `MinBy` and `MaxBy`, and the validation corpus includes projects on EF Core 11.
- **EFD001 retry loops bounded by the `catch`.** `for (var attempt = 1; ; attempt++)` with `catch (…) when (attempt < Max)` is a retry loop too, but EFD001 reports the save in it. Jellyfin's `DisplayPreferencesManager` has one, and it's the corpus's only false positive.
- **Package icon and social preview.** Both NuGet packages share one `icon.png`, `src/EFDoctor.Cli/Package/icon.png`. Design a clearer icon that reads at NuGet's small sizes, and consider a separate mark for `EFDoctor.Analyzers`. Upload a GitHub social preview image (1280×640) with the name, the tagline, and a diagnostic, so links to the repository show more than the default card.

## Path to 1.0

1.0 is a promise that rule IDs, default severities, option names, and output stay stable within 1.x. It needs:

1. **A compatibility policy** that says what counts as breaking: rule IDs, default severities and confidences, analyzer option names (`efdoctor.*`), the JSON report schema (`schemaVersion`), and CLI exit codes.
2. **A defined precision gate.** The quality bar's 90% applies to detection precision: how often a rule identified its shape correctly. Strict precision, how often a finding is worth acting on, is reported but isn't the gate.
3. **A complete, triaged corpus.** Every corpus project runs completely, and no finding is left `TODO`.
4. **Support for the current EF Core.** The suite runs against EF Core 10 and 11.
5. **Outside use.** Issues and false-positive reports from users other than the maintainer.

The plan is three steps:
- **0.8:** the recall items under cross-cutting work, and a fully triaged corpus.
- **0.9:** .NET 11 and EF Core 11, and nothing else.
- **1.0:** the compatibility policy and fixes only, once nothing breaking has come up on 0.9.

The held-back candidate rules and live SQL Server checks can ship in 1.x as new rules.

## Possibly later

- **Optional live SQL Server checks**, read-only and local:
  - implicit conversions that prevent index seeks;
  - missing-index evidence from `sys.dm_db_missing_index_details`;
  - Query Store evidence of highly variable query cost;
  - repeated high-cost queries.

  DMV suggestions would be presented as evidence, not automatic recommendations.

## Out of scope

- Automatic fixes applied by the CLI
- Dapper or raw ADO.NET analysis
- Query plan visualization
- Hosted services, source uploads, and telemetry
