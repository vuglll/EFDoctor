# Tasks

## 1. Code fix

- [x] 1.1 Add `RemoveUpdateCodeFixProvider` for EFD026. Verify that it builds.
- [x] 1.2 Add `RemoveUpdateCodeFixTests`: the three statement forms, a kept comment, Fix All, a used value, and an `if` without braces. Verify that they pass.

## 2. Docs and validation

- [x] 2.1 Add a "Code fix" section to `docs/rules/EFD026.md`, and update the roadmap's code-fix list and the CHANGELOG.
- [x] 2.2 Sync the spec, run the full `dotnet test`, and run `openspec validate add-code-fix-efd026 --strict`.
