# Proposal

## Why

EFD001 has one known false positive on the validation corpus: a retry loop around a single save, in ErsatzTV's `MediaSourceRepository`:

```csharp
var success = false;
var attempts = 0;
while (!success && attempts < 3)
{
    try
    {
        await dbContext.SaveChangesAsync();
        success = true;
    }
    catch (DbUpdateException)
    {
        attempts++;
    }
}
```

The loop saves the same changes again only when a save fails, a fixed number of times at most. That isn't the per-item round trip EFD001 warns about, and the remediation, "save once after the loop", doesn't apply. It's the last open item in the validation log's next steps.

## What Changes

- A `while`, `do`/`while`, or `for` loop is a **retry loop** for a save when all of these hold:
  - the save is in the `try` block of a `try` statement with at least one `catch` clause, and that `try` is in the loop's body;
  - the loop ends once the save succeeds: the save is in a `return` statement, or a later statement of the same `try` block is `break;`, a `return`, or `flag = true;` for a `bool` local whose negation (`!flag` or `flag == false`) is a top-level `&&` term of the loop's condition;
  - the loop is bounded by an attempt counter: a local incremented in the loop is compared with a compile-time integer constant in the loop's condition, in a `catch` clause's `when` filter, or in an `if` inside a `catch` clause that rethrows or throws.
- EFD001 doesn't treat a retry loop as a loop. As with a loop over an option value, it looks for an enclosing supported loop, so a retry loop inside a per-item loop is still reported.
- `foreach` and `await foreach` are never retry loops.
- **Not covered:** a bound that isn't a compile-time constant, such as a `maxRetries` parameter, and retries through a library such as Polly or EF Core's execution strategy. Those are reported as before, or, for a delegate, are already outside the rule's lambda boundary.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `efd001-detection`: "Recognize supported loop execution scopes" excludes a bounded retry loop around the save, and adds scenarios for it.

## Impact

- **Code:** `SaveChangesInLoopAnalyzer.FindEnclosingLoop` skips a retry loop, through a new syntactic and semantic check.
- **Tests:** positive retry shapes (the ErsatzTV `while`, a `for` with `break`, a `while (true)` that rethrows after the limit, a `do`/`while`), and negative near-misses (no `try`, no exit on success, a non-constant bound, a `foreach`, a retry loop inside a per-item loop).
- **Docs:** `docs/rules/EFD001.md`, the CHANGELOG, and `validation/FINDINGS.md`.
- **Validation:** re-run the corpus, and compare it with `dev`. ErsatzTV's retry-loop finding should be the only change.
