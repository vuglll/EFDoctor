# Spec Delta

## ADDED Requirements

### Requirement: Follow Mapster ProjectToType as a projection
The shared EF Core query-chain proof SHALL continue through Mapster's `ProjectToType<TDestination>`, declared in the `Mapster` namespace, with an `IQueryable` first parameter and an `IQueryable<TDestination>` result, as it does through AutoMapper's `ProjectTo`. It SHALL record `Mapster.ProjectToType`, and the rules that skip a `ProjectTo` result SHALL skip it too.

#### Scenario: Mapster ProjectToType
- **WHEN** a method calls `context.Items.Where(i => i.Active).ProjectToType<ItemDto>().ToList()`
- **THEN** the proof traces the query to the `DbSet` origin, and the proven operations are `Queryable.Where -> Mapster.ProjectToType`
