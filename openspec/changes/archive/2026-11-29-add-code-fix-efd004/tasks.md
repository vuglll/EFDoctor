# Tasks

## 1. Code fix

- [x] 1.1 Add `MoveIntoQueryCodeFixProvider` for EFD004, and verify that it builds.
- [x] 1.2 Add `MoveIntoQueryCodeFixTests` for each scenario, and Fix All. Verify that they pass and that each fixed source compiles.

## 2. Docs and validation

- [x] 2.1 Update `docs/rules/EFD004.md`, the roadmap, the README, and the CHANGELOG.
- [x] 2.2 Sync the spec, run the full `dotnet test`, and run `openspec validate add-code-fix-efd004 --strict`.
