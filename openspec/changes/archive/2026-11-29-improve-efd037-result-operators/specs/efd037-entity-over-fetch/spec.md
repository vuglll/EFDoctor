# Spec Delta

## MODIFIED Requirements

### Requirement: Detect materialized entities of which only scalar properties are read
EFD037 SHALL analyze a semantically resolved `Enumerable.ToList`, `Enumerable.ToArray`, or awaited EF Core `ToListAsync` or `ToArrayAsync` whose source is proven to originate from an EF Core `DbSet<TEntity>` or `DbContext.Set<TEntity>()`, whose element type is `TEntity`, and whose value initializes a local variable. It SHALL report the materializer when every reference to that local in the containing method is a supported use, every reference to an element is the instance of a read of a counted property, and the properties read meet the threshold.

The supported uses of the local are:

- the collection of a `foreach` statement with a single loop variable;
- the source of `Enumerable.Select` with a one-parameter selector lambda;
- the source of `Enumerable.Any`, `All`, `Count`, `Sum`, `Min`, `Max`, or `Average` with a one-parameter lambda;
- the source of `Enumerable.Any` or `Enumerable.Count` with no lambda, or the instance of `List<T>.Count` or an array's `Length`;
- an index read that is itself the instance of a property read.
- the source of `Enumerable.Where`, `OrderBy`, `OrderByDescending`, `ThenBy`, `ThenByDescending`, `Skip`, or `Take`, when each lambda argument has one parameter, no argument is another delegate, and the operator's result is itself a supported use;
- the source of `Enumerable.First`, `FirstOrDefault`, `Single`, `SingleOrDefault`, `Last`, or `LastOrDefault`, under the same lambda conditions, when the returned element is the instance of a counted-property read, or initializes a local whose every reference is.

An element is a `foreach` loop variable, a lambda parameter, an indexed value of the local, or the result of an element operator above.

#### Scenario: Result projected in memory
- **WHEN** `var orders = await db.Orders.Where(o => o.CustomerId == id).ToListAsync();` is followed only by `orders.Select(o => new OrderSummary(o.Id, o.Total))`, and `Order` has eight counted properties
- **THEN** EFD037 reports the `ToListAsync` invocation

#### Scenario: Result read in a foreach loop
- **WHEN** the local is used only as the collection of a `foreach` whose body reads two counted properties of the loop variable
- **THEN** EFD037 reports the materializer

#### Scenario: Synchronous and array materializers
- **WHEN** the local is initialized by `ToList()`, `ToArray()`, or an awaited `ToArrayAsync()`
- **THEN** EFD037 reports each the same way

#### Scenario: Lambda reducers
- **WHEN** the local is used only by `Any`, `All`, `Count`, `Sum`, `Min`, `Max`, or `Average` with a lambda that reads counted properties
- **THEN** EFD037 reports the materializer

#### Scenario: Element read by index
- **WHEN** the local is used only as `orders[0].Total`
- **THEN** EFD037 reports the materializer

#### Scenario: Several uses combined
- **WHEN** the local is read by a `foreach`, by `Select`, and by `Count`, and the properties read across all uses meet the threshold
- **THEN** EFD037 reports once, and the evidence names every property read

#### Scenario: Query composed through a local
- **WHEN** the query is held in a statically determined `IQueryable` local before it is materialized into the result local
- **THEN** EFD037 reports the materializer

#### Scenario: Result filtered, ordered, or reduced to one element
- **WHEN** `var orders = db.Orders.ToList();` is used only as `orders.Where(o => o.Total > 10).Select(o => o.Id)`, `orders.OrderBy(o => o.Total).Take(5).Select(o => o.Id)`, or `orders.First(o => o.Id == id).Total`
- **THEN** EFD037 reports the materializer, counting the properties read in the operators' lambdas

### Requirement: Stay silent when an entity may be needed whole
EFD037 MUST NOT report when any reference to the local or to an element is outside the supported uses, including when an entity or the local is returned, passed as an argument, assigned or stored, captured into another collection, compared, or has a member written; when a navigation, collection, uncounted property, method, or field of an element is used; when the local is reassigned; when the query projects with `Select` or loads navigations with `Include` or `ThenInclude`; or when the source is not a proven EF Core query.

#### Scenario: Entity returned or passed on
- **WHEN** the local or an element is returned from the method or passed to another method
- **THEN** EFD037 does not report

#### Scenario: Entity stored
- **WHEN** the local or an element is assigned to a field, a property, another local, or added to a collection
- **THEN** EFD037 does not report

#### Scenario: Entity modified
- **WHEN** a property of an element is assigned, incremented, or passed by reference
- **THEN** EFD037 does not report

#### Scenario: Navigation or uncounted member used
- **WHEN** the method reads a navigation, a collection, an uncounted property, or calls a method on an element
- **THEN** EFD037 does not report

#### Scenario: Unsupported use of the local
- **WHEN** the local is reassigned, or a `Where`, ordering, paging, or element operator's result is returned, materialized again, passed on, or used outside the supported uses, or the operator is given a delegate rather than a lambda
- **THEN** EFD037 does not report

#### Scenario: Query already shaped
- **WHEN** the query projects with `Select` before it is materialized, or uses `Include` or `ThenInclude`
- **THEN** EFD037 does not report

#### Scenario: Unproven source
- **WHEN** the materialized collection does not originate from a proven EF Core query, or EF Core is not referenced
- **THEN** EFD037 does not report
