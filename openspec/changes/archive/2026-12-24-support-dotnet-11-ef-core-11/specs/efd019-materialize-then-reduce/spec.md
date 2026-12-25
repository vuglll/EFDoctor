# Spec Delta

## ADDED Requirements

### Requirement: Report MinBy and MaxBy after materialization
EFD019 SHALL support `Enumerable.MinBy` and `MaxBy` as reducers that return a single element, when the key selector reads a non-nullable mapped scalar property of the element. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: Materialize then MaxBy
- **WHEN** `db.Orders.ToList().MaxBy(o => o.Total)` appears in a project on EF Core 11, and `Total` is not nullable
- **THEN** EFD019 reports it

#### Scenario: Nullable key
- **WHEN** the key property is nullable, so that LINQ and the database may order nulls differently
- **THEN** EFD019 does not report

#### Scenario: MaxBy the query cannot translate
- **WHEN** the project uses EF Core 10, or the call passes a comparer
- **THEN** EFD019 does not report
