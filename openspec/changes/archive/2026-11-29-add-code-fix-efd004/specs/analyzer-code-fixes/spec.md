# Spec Delta

## ADDED Requirements

### Requirement: Move a client-side operator into the query
The EFD004 fix SHALL move the operator that EFD004 found immediately after the reported materializer to before it, keeping the operator's arguments, the materializer's arguments, and an `await`. It SHALL NOT be offered for the static call form, or where the materialized result type could break the code: an ordering followed by `ThenBy` or `ThenByDescending` or converted to `IOrderedEnumerable<T>`, or a result that initializes a `var` local that is assigned again.

#### Scenario: Synchronous operator moved
- **WHEN** EFD004 reports `ToList()` in `db.Orders.ToList().Where(o => o.Open)`, or `ToArray()` in `db.Orders.ToArray().Select(o => o.Id)`
- **THEN** the fix produces `db.Orders.Where(o => o.Open).ToList()`, or `db.Orders.Select(o => o.Id).ToArray()`

#### Scenario: Awaited operator moved
- **WHEN** EFD004 reports `ToListAsync(token)` in `(await db.Orders.ToListAsync(token)).Take(10)`
- **THEN** the fix produces `await db.Orders.Take(10).ToListAsync(token)`, in parentheses when the expression continues

#### Scenario: Type change could break the code
- **WHEN** the ordering is followed by `ThenBy`, the result is converted to `IOrderedEnumerable<T>`, the result initializes a `var` local assigned again later, or the call uses the static form
- **THEN** the fix is not offered
