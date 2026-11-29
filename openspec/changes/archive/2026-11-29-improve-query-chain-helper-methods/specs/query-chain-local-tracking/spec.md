# Spec Delta

## ADDED Requirements

### Requirement: Follow a composing helper in the origin proof
The origin proof SHALL follow a call to a static method in the same compilation that takes and returns `IQueryable<T>` for the same `T`, when every value it returns composes its first parameter through a self-composed local's operators, directly, through conditional expressions, or through locals. It SHALL trace the call to the first argument's origin and record `helper '<name>'`, without the helper's operations. Only origin-proof rules SHALL follow it.

#### Scenario: Composing helper is followed by the origin proof
- **WHEN** a query calls `WhereIf(condition, predicate)`, defined as `condition ? query.Where(predicate) : query`, or a helper that returns a local initialized with `query.Where(…)`, and is then executed
- **THEN** an origin-proof rule traces it to the `DbSet` origin, with `helper '<name>'` in the proven operations, and the full chain proof does not

#### Scenario: Helper that replaces or reshapes the query is not followed
- **WHEN** a helper returns a different query, or projects its parameter with `Select`
- **THEN** the origin proof does not follow it

#### Scenario: Rules that report an absence do not follow a helper
- **WHEN** a query passes through a composing helper and is materialized with no bound
- **THEN** EFD005 does not report it, while EFD010 reports a synchronous materializer of the same query in an `async` method
