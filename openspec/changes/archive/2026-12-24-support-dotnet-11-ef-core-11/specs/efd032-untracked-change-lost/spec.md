# Spec Delta

## ADDED Requirements

### Requirement: Recognize an entity loaded with MinBy or MaxBy
EFD032 SHALL treat `MinBy` and `MaxBy`, and their awaited async forms, as single-entity loads, like `First`. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: Untracked entity from MaxByAsync
- **WHEN** `var order = await db.Orders.AsNoTracking().MaxByAsync(o => o.Total); order.Status = 2; await db.SaveChangesAsync();`
- **THEN** EFD032 reports the change

#### Scenario: MaxBy with a comparer
- **WHEN** the entity is loaded with a `MaxBy` overload that takes a comparer
- **THEN** EFD032 does not report
