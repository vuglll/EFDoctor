# Spec Delta

## ADDED Requirements

### Requirement: Check MinBy and MaxBy key selectors
EFD028 SHALL check the key selector of `MinBy`, `MaxBy`, `MinByAsync`, and `MaxByAsync` on a proven EF Core query as it checks the key selector of `OrderBy`. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: Application method in a key selector
- **WHEN** a project on EF Core 11 calls `await db.Orders.MaxByAsync(o => Score(o))`, and `Score` is a method of the application
- **THEN** EFD028 reports the `Score` call

#### Scenario: Mapped property as the key
- **WHEN** the call is `db.Orders.MaxByAsync(o => o.Total)`
- **THEN** EFD028 does not report
