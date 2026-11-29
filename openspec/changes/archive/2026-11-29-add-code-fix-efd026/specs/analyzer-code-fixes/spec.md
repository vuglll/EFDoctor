# Spec Delta

## ADDED Requirements

### Requirement: Remove an Update call on a tracked entity
The EFD026 fix SHALL delete the expression statement that consists of the reported `Update` invocation, and keep the comments around it. It SHALL NOT be offered when the invocation's value is used, or when the statement is the embedded statement of an `if`, `else`, or loop rather than a statement in a block or switch section.

#### Scenario: Update statement removed
- **WHEN** EFD026 reports `db.Update(order);`, `db.Orders.Update(order);`, or `db.Update<Order>(order);`
- **THEN** the fix removes that statement, and the rest of the method is unchanged

#### Scenario: Update value used or statement not in a block
- **WHEN** EFD026 reports `var entry = db.Update(order);`, or `if (changed) db.Update(order);` without braces
- **THEN** the fix is not offered
