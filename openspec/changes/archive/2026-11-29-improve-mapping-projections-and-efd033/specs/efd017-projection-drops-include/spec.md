# Spec Delta

## ADDED Requirements

### Requirement: Report includes before a mapping projection
EFD017 SHALL report AutoMapper's `ProjectTo<T>` or Mapster's `ProjectToType<T>`, as the shared chain proof recognizes them, when its proven source chain contains a resolved `Include` or `ThenInclude` and `T` is not the source's element type. The evidence SHALL name the library, the destination type, and the include paths.

#### Scenario: Include before a mapping projection
- **WHEN** `context.Parents.Include(p => p.Owner)` is projected with `ProjectTo<ParentDto>(configuration)`, `mapper.ProjectTo<ParentDto>(…)`, or `ProjectToType<ParentDto>()`
- **THEN** EFD017 reports the projection call

#### Scenario: Mapping projection to the entity type or without includes
- **WHEN** the projection's destination is the source's own entity type, or the source chain has no include
- **THEN** EFD017 does not report
