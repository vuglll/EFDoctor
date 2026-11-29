# Proposal

## Why

EFD036 joins a query's filter columns with the indexes in the model snapshot of the same project. Most real applications keep migrations, and so the snapshot, in a separate project: on the validation corpus, Bitwarden, Jellyfin, eShop's Ordering service, and Ardalis's template do. EFD036 is silent there.

## What Changes

- The `efdoctor` CLI reads the model snapshots of every project in a scan, and passes each project the snapshots of the other projects, through the global analyzer option `efdoctor.snapshot_indexes`. It's the same approach as the split-query default.
- EFD036 judges a query against its own compilation's snapshots first, then the passed ones.
- The option is internal to the CLI. In the analyzer package, a snapshot in another project still isn't seen.

## Capabilities

### Modified Capabilities

- `efd036-unindexed-predicate-column`: adds a requirement for snapshots from other projects in a CLI scan.

## Impact

- **Code:** a new `EfSnapshotIndexes` helper in the analyzers, `UnindexedPredicateColumnAnalyzer`, `CliAnalyzerOptions`, and `WorkspaceAnalyzer`.
- **Tests:** an analyzer test that passes a collected snapshot, and a two-project CLI fixture, `Workspace.SnapshotData` and `Workspace.SnapshotMigrations`.
- **Docs:** `docs/rules/EFD036.md`, the CHANGELOG, the roadmap, and `validation/FINDINGS.md`.
- **Validation:** re-run the corpus, and triage the new EFD036 findings. EFD036 is advisory.
