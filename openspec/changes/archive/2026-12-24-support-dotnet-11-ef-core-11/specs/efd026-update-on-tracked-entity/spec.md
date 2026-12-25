# Spec Delta

## ADDED Requirements

### Requirement: Recognize an entity loaded with MinBy or MaxBy
EFD026 SHALL treat `MinBy` and `MaxBy`, and their awaited async forms, as single-entity loads, like `First`. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: Update after MaxByAsync
- **WHEN** `var order = await db.Orders.MaxByAsync(o => o.Total); order.Status = 2; db.Update(order);`
- **THEN** EFD026 reports the `Update` call

#### Scenario: MaxBy with a comparer
- **WHEN** the entity is loaded with a `MaxBy` overload that takes a comparer
- **THEN** EFD026 does not report
