# Proposal

## Why

EFD004 reports a query materialized before a filter, projection, ordering, or paging step that SQL could run, such as `db.Orders.ToList().Where(o => o.Open)`. The remediation is mechanical: move the step before the materializer. It's the last code-fix candidate on the roadmap.

## What Changes

- A new code fix for EFD004, **Move into the query**, moves the immediate operator before the reported materializer:
  - `source.ToList().Where(p)` becomes `source.Where(p).ToList()`, and likewise for `ToArray`, `Select`, `OrderBy`, `OrderByDescending`, `Skip`, and `Take`;
  - `(await source.ToListAsync(token)).Where(p)` becomes `await source.Where(p).ToListAsync(token)`, parenthesized when the expression continues.
- The result becomes the materialized `List<T>` or `T[]` instead of `IEnumerable<T>`. The fix isn't offered where that type change could break the code: an ordering followed by `ThenBy` or `ThenByDescending`, or converted to `IOrderedEnumerable<T>`, or a result that initializes a `var` local assigned again later.
- It isn't offered for the static form, `Enumerable.Where(source.ToList(), p)`.
- With several operators after the materializer, the fix moves the first one, and EFD004 then reports the next.

## Capabilities

### Modified Capabilities

- `analyzer-code-fixes`: adds the requirement for the EFD004 fix.

## Impact

- **Code:** `MoveIntoQueryCodeFixProvider` in `EFDoctor.CodeFixes`.
- **Tests:** `MoveIntoQueryCodeFixTests`.
- **Docs:** a "Code fix" section in `docs/rules/EFD004.md`, the roadmap, the README's quick-action list, and the CHANGELOG.
