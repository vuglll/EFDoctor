# Tasks

## 1. Analyzer

- [x] 1.1 Add `IsRetryLoop` to `SaveChangesInLoopAnalyzer`, and skip a retry loop in `FindEnclosingLoop`. Verify that it builds and that the existing EFD001 tests pass.
- [x] 1.2 Add tests tagged with the new scenarios:
  - not reported: the ErsatzTV flag loop, a `for` with `break`, a loop whose `try` returns the save, a `while (true)` with a `when` filter on a `const` bound, and a catch that rethrows after the limit;
  - reported: no `try`, no exit on success, a parameter bound, a `foreach`, and a retry loop inside a per-item `foreach`.
- [x] 1.3 Run the full `dotnet test`, and verify that it passes after the spec sync.

## 2. Docs and validation

- [x] 2.1 Update `docs/rules/EFD001.md` and the CHANGELOG.
- [x] 2.2 Re-run the corpus, compare it with `dev`, and record the result in `validation/FINDINGS.md` and `SUMMARY.md`. Verify that the ErsatzTV retry-loop finding is gone and that nothing else changed.
- [x] 2.3 Run `openspec validate improve-efd001-retry-loop --strict`.

## Workflow follow-up

- Archive the change, push a branch, and open a PR into `dev`.
