# Spec Delta

## ADDED Requirements

### Requirement: Count MinBy and MaxBy as executions
EFD020 SHALL count `MinBy`, `MaxBy`, `MinByAsync`, and `MaxByAsync` on a query local as executions. The key selector is not a predicate, so the call is still an execution of the same query. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: MaxByAsync and ToListAsync
- **WHEN** a query local is used by both `await q.MaxByAsync(o => o.Total)` and `await q.ToListAsync()`
- **THEN** EFD020 reports the local

#### Scenario: MaxBy on EF Core 10
- **WHEN** the project uses EF Core 10, and a query local is used once by `ToList` and once by `MaxBy`
- **THEN** EFD020 does not report
