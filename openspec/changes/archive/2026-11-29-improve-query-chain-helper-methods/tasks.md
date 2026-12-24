# Tasks

## 1. Implementation

- [x] 1.1 Add `EfQueryHelpers`, and follow a composing helper in `TryAnalyzeSourceCore` when `followComposedLocals` is set.
- [x] 1.2 Add chain-proof tests for both helper shapes and the rejected ones.
- [x] 1.3 Add rule tests: EFD010 follows a helper, and EFD005 doesn't.

## 2. Docs and validation

- [x] 2.1 Update the CHANGELOG and the rule-boundaries page.
- [x] 2.2 Re-run the corpus, compare it with `dev`, triage the new findings, and record them.
- [x] 2.3 Sync the spec, run the full `dotnet test`, and run `openspec validate improve-query-chain-helper-methods --strict`.
