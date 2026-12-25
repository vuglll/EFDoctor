# Spec Delta

## ADDED Requirements

### Requirement: Report synchronous MinBy and MaxBy
EFD010 SHALL treat `MinBy` and `MaxBy` on a proven EF Core query as synchronous terminals, with `MinByAsync` and `MaxByAsync` as their counterparts. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: MaxBy in an async method
- **WHEN** an `async` method calls `db.Orders.MaxBy(o => o.Total)` in a project on EF Core 11
- **THEN** EFD010 reports the call and names `MaxByAsync`

#### Scenario: MaxBy without an async counterpart
- **WHEN** the project uses EF Core 10, or the call passes a comparer
- **THEN** EFD010 does not report
