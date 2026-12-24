# Spec Delta

## ADDED Requirements

### Requirement: Join a model snapshot from another project in a CLI scan
The `efdoctor` CLI SHALL read the model snapshots of every C# project in a scan, and SHALL pass each project the snapshots of the other projects through the global analyzer option `efdoctor.snapshot_indexes`. EFD036 SHALL judge a query against its own compilation's snapshots first, then against the passed snapshots, with the same rules for leading columns, base types, and inconclusive coverage.

#### Scenario: Snapshot passed from another project
- **WHEN** a compilation has no model snapshot, and the option passes a snapshot that maps the query's entity
- **THEN** EFD036 reports a filter whose columns lead none of that snapshot's indexes or keys, and names that snapshot in the evidence

#### Scenario: Snapshot in another project of the scan
- **WHEN** the CLI scans a migrations project that holds the model snapshot together with the data project it references, which queries the entity on an unindexed column
- **THEN** EFD036 reports the query in the data project, though the data project analyzed alone reports nothing
