# efd036-unindexed-predicate-column Specification

## Purpose
Define advisory detection of an EF Core query predicate whose filter columns are not led by any index or key in the model snapshot of the same compilation.

## Requirements

### Requirement: Detect a predicate whose filter columns have no index
EFD036 SHALL consider every predicate lambda that EFD009 and EFD023 analyze: the predicate of a `Queryable` or EF Core async predicate operator over a proven EF Core query, including through query locals and self-composed query locals, whose parameter is the query's entity type.

Its filter columns SHALL be the properties `P` that appear in its top-level `&&` terms in one of these forms:
- `x.P == v`, or `v == x.P`;
- `x.P < v`, `x.P <= v`, `x.P > v`, or `x.P >= v`, either way round;
- `x.P.StartsWith(v)` on a `string` property;
- `c.Contains(x.P)`, where `c` is a local, parameter, or field collection.

Here `x` is the lambda's parameter, read directly. `P` is a simple mapped, non-`bool` property. `v` reads no lambda parameter.

The predicates traced to the same query origin are one query, and its filter columns are those of all its predicates. EFD036 SHALL report the query, once, when all of these hold:
- the compilation contains a model snapshot whose `BuildModel` maps the entity type;
- that entity's index and key coverage is conclusive;
- no filter column is the leading column of a `HasIndex`, `HasKey`, or `HasAlternateKey` property list of the entity or of any of its base types.

It SHALL anchor the finding on the first filter column's property access in the query's first predicate in source order, and report at compilation end.

#### Scenario: Equality on an unindexed column
- **WHEN** the snapshot maps `Order` with a key on `Id` and no other index, and a query filters `Where(o => o.Email == email)`
- **THEN** EFD036 reports `o.Email`

#### Scenario: Range, prefix, and membership filters
- **WHEN** the filter is `o.CreatedUtc >= since`, `o.Email.StartsWith(prefix)`, or `ids.Contains(o.CustomerNumber)` on an unindexed column
- **THEN** EFD036 reports the column

#### Scenario: Predicate terminal and stored query
- **WHEN** the filter is the predicate of `FirstOrDefaultAsync(o => o.Email == email)`, or of a `Where` over a query local
- **THEN** EFD036 reports the column

#### Scenario: Leading column of an index or key
- **WHEN** the column is the primary key, or leads a `HasIndex` or `HasAlternateKey` list of the entity or a base type
- **THEN** EFD036 does not report

#### Scenario: Another filter column is covered
- **WHEN** the predicate is `o.TenantId == tenant && o.Email == email`, and an index leads with `TenantId`
- **THEN** EFD036 does not report

#### Scenario: Indexed filter in another predicate of the query
- **WHEN** a query filters `Where(o => o.TenantId == tenant).Where(o => o.Email == email)`, or `Where(o => o.Id == id).AnyAsync(o => o.CreatedUtc >= since)`, and an index or key leads with `TenantId` or `Id`
- **THEN** EFD036 does not report

#### Scenario: Several unindexed predicates in one query
- **WHEN** a query filters `Where(o => o.Email == email).Where(o => o.CreatedUtc > since)`, and neither column leads an index
- **THEN** EFD036 reports once, at `o.Email`

#### Scenario: Separate queries stay separate
- **WHEN** one method runs a query filtered on an indexed column and another query on the same set filtered only on an unindexed one
- **THEN** EFD036 reports the second query

#### Scenario: Second column of a composite index
- **WHEN** the only index on the entity is `HasIndex("TenantId", "Email")`, and the predicate filters only on `Email`
- **THEN** EFD036 reports `o.Email`

#### Scenario: Outside the analyzable shapes
- **WHEN** the filter column is a `bool`, a navigation path such as `o.Customer.Email`, inside an `||`, compared with another column, or transformed such as `o.Email.ToLower()`
- **THEN** EFD036 does not report that term

#### Scenario: No snapshot or inconclusive coverage
- **WHEN** the compilation has no model snapshot that maps the entity, or the snapshot's coverage for it can't be read
- **THEN** EFD036 does not report

### Requirement: Produce advisory EFD036 findings
Each EFD036 finding SHALL have:
- rule title `Query filter on a column without an index`;
- `Performance` category, `Info` severity, and advisory confidence;
- documentation key `EFD036`;
- the message `No index in the model snapshot leads with '{entity}.{column}', which this query filters on`.

Evidence SHALL name the snapshot, the filter columns, and the entity's leading indexed columns. Impact SHALL explain that the database may scan the table, qualified by table size and selectivity. Remediation SHALL recommend adding `HasIndex` and a migration after checking the query plan, and SHALL name small tables and low-selectivity columns as reasons to suppress.

#### Scenario: Complete structured finding
- **WHEN** EFD036 reports a predicate
- **THEN** the finding has the title, category, severity, confidence, documentation key, message, evidence, impact, and remediation described above

### Requirement: Support standard suppression and existing reporting behavior
EFD036 SHALL use standard Roslyn suppression, and flow through the existing CLI, console and JSON output, and exit codes.

#### Scenario: Suppression
- **WHEN** a matching predicate is covered by `#pragma warning disable EFD036`, `[SuppressMessage("Performance", "EFD036")]`, or `dotnet_diagnostic.EFD036.severity = none`
- **THEN** the finding is excluded

#### Scenario: Console and JSON reporting
- **WHEN** a CLI scan of the EFD036 fixture project runs in console and JSON modes
- **THEN** both outputs contain only the expected unsuppressed EFD036 findings, with exact locations, JSON schema version `1`, and exit code `1`

### Requirement: Read generated model snapshots
EFD036 SHALL read index and key coverage from model snapshots that are generated code, marked `// <auto-generated />`, because EF Core generates every snapshot that way. It SHALL NOT collect predicates from generated code, and SHALL NOT report in it.

#### Scenario: Generated snapshot and generated queries
- **WHEN** the model snapshot is in a file marked `// <auto-generated />`, and a query in an ordinary file filters on an unindexed column
- **THEN** EFD036 reports the query, and does not report the same query when its own file is marked generated

### Requirement: Join a model snapshot from another project in a CLI scan
The `efdoctor` CLI SHALL read the model snapshots of every C# project in a scan, and SHALL pass each project the snapshots of the other projects through the global analyzer option `efdoctor.snapshot_indexes`. EFD036 SHALL judge a query against its own compilation's snapshots first, then against the passed snapshots, with the same rules for leading columns, base types, and inconclusive coverage.

#### Scenario: Snapshot passed from another project
- **WHEN** a compilation has no model snapshot, and the option passes a snapshot that maps the query's entity
- **THEN** EFD036 reports a filter whose columns lead none of that snapshot's indexes or keys, and names that snapshot in the evidence

#### Scenario: Snapshot in another project of the scan
- **WHEN** the CLI scans a migrations project that holds the model snapshot together with the data project it references, which queries the entity on an unindexed column
- **THEN** EFD036 reports the query in the data project, though the data project analyzed alone reports nothing

### Requirement: Recognize an index on a complex-type property
EFD036 SHALL treat a filter on a property nested in a complex type as indexed when an index or key in the model snapshot starts with that property's path, such as `Address.PostalCode`. A nested property that no index starts with SHALL NOT cause a finding by itself.

#### Scenario: Indexed complex-type property
- **WHEN** the snapshot has an index on `Address.PostalCode`, and a query filters with `c.Name == name && c.Address.PostalCode == code`, where `Name` has no index
- **THEN** EFD036 does not report

#### Scenario: Unindexed complex-type property
- **WHEN** a query filters only with `c.Address.City == city`, and no index starts with `Address.City`
- **THEN** EFD036 does not report

#### Scenario: Index does not start with the nested property
- **WHEN** the only index is on `Region` and then `Address.PostalCode`, and a query filters with `c.Name == name && c.Address.PostalCode == code`
- **THEN** EFD036 reports `Name`
