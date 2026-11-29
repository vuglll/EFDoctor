# Proposal

## Why

EFD026 reports `Update(entity)` on an entity the same method loaded with tracking from the same `DbContext`. Its remediation is mechanical: delete the call, because the change tracker already sees the changes, and `Update` only makes `SaveChanges` write every column. The roadmap lists it as a code-fix candidate. It's the simplest one left.

## What Changes

- A new code fix for EFD026, **Remove the Update call**, deletes the reported `Update(…)` call when it is a statement on its own, such as `db.Update(order);`, `db.Orders.Update(order);`, or `db.Update<Order>(order);`.
- It keeps the comments around the statement.
- It isn't offered when the call's result is used, as in `var entry = db.Update(order);`, or when the statement is the only body of an `if`, `else`, or loop without braces, where deleting it would change the code's structure.
- Fix All removes every reported call in the scope.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `analyzer-code-fixes`: adds the requirement for the EFD026 fix.

## Impact

- **Code:** a new `RemoveUpdateCodeFixProvider` in `EFDoctor.CodeFixes`.
- **Tests:** a new `RemoveUpdateCodeFixTests`.
- **Docs:** a "Code fix" section in `docs/rules/EFD026.md`, the roadmap's code-fix list, and the CHANGELOG.
