# Design

## Context

`SaveChangesInLoopAnalyzer.FindEnclosingLoop` walks up from the save to the innermost supported loop, skipping a `foreach` over an option type, and stops at a lambda, local function, or member. `SavesOncePerBatch` then decides whether that loop is a batch loop. The analyzer is syntax-first, with the semantic model used for types and symbols. See proposal.md for motivation.

## Goals / Non-Goals

**Goals:**
- Recognize the common hand-written retry shapes around one save, with a narrow, explainable test.
- Keep a retry loop nested in a per-item loop reported.

**Non-Goals:**
- Data-flow proof that the loop runs at most N times. The test is structural, like the batch-loop checks.
- Polly, `IExecutionStrategy.ExecuteAsync`, or other delegate-based retries. The save is then in a lambda, which already ends the search.
- Non-constant bounds, such as a parameter or a configuration value.

## Decisions

### A retry loop is skipped, not exempted

**Decision:** `FindEnclosingLoop` treats a retry loop like a loop over an option value: it isn't the enclosing loop, and the walk continues outward.

**Why:** A retry loop runs the save once per attempt for the same unit of work, so it adds no per-item round trips. An enclosing per-item loop still does, and should still be reported. This reuses the existing shape and its tests.

### Three structural conditions, all required

**Decision:** `IsRetryLoop(loop, save, model)` requires:
1. **Guarded save:** the nearest `try` statement whose `try` block contains the save has a `catch` clause, and the nearest loop around that `try` is this loop.
2. **Exit on success:** the save's statement is a `return`, or a later statement in that `try` block, directly in it, is `break;`, a `return`, or `flag = true;`. For the flag, `flag` must be a `bool` local whose `!flag` or `flag == false` is a top-level `&&` term of the loop's condition.
3. **Constant bound:** some local, incremented in the loop by the existing `IsIncrementedWithin` (`++`, `--`, `+=`, `-=`), is compared with `<`, `<=`, `>`, or `>=` against an expression with a constant integer value (`model.GetConstantValue`). The comparison may be in the loop's condition, in a `catch` clause's `when` filter, or in the condition of an `if` inside a `catch` clause whose statement contains a `throw`.

**Why:** Each condition alone appears in per-item loops: a `try`/`catch` per item, a `break` on a found item, a counter. Together they describe "try the same save until it works, a few times". A per-item loop with all three would have to stop after its first successful save, and so it would save once.

**Alternatives considered:**
- Matching the variable names (`attempt`, `retry`). Rejected: name-based, and it misses `i`.
- Requiring a `DbUpdateException` catch. Rejected: retries also catch `DbUpdateConcurrencyException`, `SqlException`, or `Exception`. The catch type doesn't change the round-trip shape.

## Risks / Trade-offs

- **[Risk] A per-item loop that stops at its first successful save is treated as a retry.** → It saves once, so EFD001 wouldn't apply anyway.
- **[Trade-off] `while (attempts < maxRetries)` with a non-constant bound is still reported.** → That keeps the check conservative. Users can suppress the finding with a justification, and the corpus has no such case.
