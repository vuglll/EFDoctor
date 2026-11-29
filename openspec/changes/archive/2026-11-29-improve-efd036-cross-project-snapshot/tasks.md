# Tasks

## 1. Implementation

- [x] 1.1 Add `EfSnapshotIndexes` to collect, serialize, and read snapshot indexes, and use the passed snapshots in EFD036.
- [x] 1.2 Collect the snapshots in `WorkspaceAnalyzer`, and pass each project the others' through `CliAnalyzerOptions`.
- [x] 1.3 Add the analyzer test and the two-project CLI fixture and test.

## 2. Docs and validation

- [x] 2.1 Update `docs/rules/EFD036.md`, the CHANGELOG, and the roadmap.
- [x] 2.2 Re-run the corpus, compare it with `dev`, triage the new findings, and record them in `validation/FINDINGS.md` and `SUMMARY.md`.
- [x] 2.3 Sync the spec, run the full `dotnet test`, and run `openspec validate improve-efd036-cross-project-snapshot --strict`.
