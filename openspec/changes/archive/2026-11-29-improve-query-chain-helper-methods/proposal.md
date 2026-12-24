# Proposal

## Why

Applications wrap common query composition in their own extension methods, such as Kavita's `WhereIf(this IQueryable<T> q, bool condition, …) => condition ? q.Where(…) : q` and its age-restriction filters. The chain proof stops at any method that isn't a `Queryable` or EF Core operator, so every rule is silent on queries that pass through one.

## What Changes

- The origin proof follows a call to a **composing helper**: a static method declared in the same compilation whose first parameter is `IQueryable<T>`, which returns `IQueryable<T>` with the same `T`, and whose every returned value composes that parameter through the element-preserving operators the origin proof already accepts. Returned values may go through conditional expressions and locals whose every write composes the parameter.
- The call is recorded as `helper '<name>'`. The operations inside the helper are unknown at the call site, as for a conditionally composed local, so they're not recorded.
- Only the rules that use the origin proof follow a helper: EFD004, EFD009, EFD010, EFD013, EFD019, EFD022, and EFD023. Rules that report an absence, such as EFD005's row bound, don't, because a helper may add that bound.
- A helper that replaces the query, projects it, or writes its parameter or locals through `ref`, `out`, or compound assignment isn't followed.

## Capabilities

### Modified Capabilities

- `query-chain-local-tracking`: adds a requirement for composing helpers.

## Impact

- **Code:** a new `EfQueryHelpers`, used by `EfQueryOperationAnalysis.TryAnalyzeSourceCore` behind `followComposedLocals`.
- **Tests:** chain-proof tests for both helper shapes and the rejected ones, and rule tests for EFD010 (follows) and EFD005 (doesn't).
- **Docs:** the CHANGELOG, `docs/rules/README.md` if it describes the boundary, and `validation/FINDINGS.md`.
- **Validation:** re-run the corpus, and triage the new findings.
