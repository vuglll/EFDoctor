# Spec Delta

## ADDED Requirements

### Requirement: Recognize an entity loaded with MinBy or MaxBy
EFD024 SHALL treat `MinBy` and `MaxBy`, and their awaited async forms, as single-entity loads, like `First`. It SHALL do so only when the project's EF Core provides `MaxByAsync`, and SHALL NOT do so for an overload that takes a comparer.

#### Scenario: Include filtered after MaxByAsync
- **WHEN** `var blog = await db.Blogs.Include(b => b.Posts).MaxByAsync(b => b.Rating);` and the method only reads `blog.Posts.Where(p => p.Published)`
- **THEN** EFD024 reports the `Include`

#### Scenario: MaxBy with a comparer
- **WHEN** the entity is loaded with a `MaxBy` overload that takes a comparer
- **THEN** EFD024 does not report
