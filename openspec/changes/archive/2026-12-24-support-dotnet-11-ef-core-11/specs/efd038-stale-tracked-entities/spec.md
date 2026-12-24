# Spec Delta

## ADDED Requirements

### Requirement: Recognize an entity loaded with MinBy or MaxBy
EFD038 SHALL treat `MinBy` and `MaxBy`, and their awaited async forms, as single-entity loads, like `First`. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: Bulk update after MaxByAsync
- **WHEN** an entity is loaded with `await db.Orders.MaxByAsync(o => o.Total)`, and `db.Orders.ExecuteUpdateAsync(...)` then runs on the same context
- **THEN** EFD038 reports the bulk operation

#### Scenario: MaxBy with a comparer
- **WHEN** the entity is loaded with a `MaxBy` overload that takes a comparer
- **THEN** EFD038 does not report
