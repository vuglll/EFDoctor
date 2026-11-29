# Proposal

## Why

The last recall items from validation for 0.8.0:
- Mapster's `ProjectToType<T>` is the same kind of projection as AutoMapper's `ProjectTo<T>`, which the chain proof already follows.
- EF Core ignores an `Include` when the query ends in a projection. A mapping library's projection is one, so an `Include` before `ProjectTo` or `ProjectToType` is always dropped. EFD017 reported that only for `Select`.
- EFD033 reported a singleton that takes the `DbContext` directly, but not one that takes a repository that takes it, the usual layered shape.

## What Changes

- The chain proof follows Mapster's `ProjectToType<TDestination>` in the `Mapster` namespace as a projection, recorded as `Mapster.ProjectToType`. EFD002, EFD026, EFD032, and EFD038 treat it as they treat `ProjectTo`.
- EFD017 reports an `Include` or `ThenInclude` before `ProjectTo` or `ProjectToType` into a type other than the source's entity type.
- EFD033 reports, at medium confidence, a singleton or hosted service whose every public constructor takes a service whose implementations in the compilation all take the context. A dependency registered as a singleton itself isn't followed, because that registration is reported on its own.

## Capabilities

### Modified Capabilities

- `query-chain-local-tracking`: Mapster's `ProjectToType`.
- `efd017-projection-drops-include`: includes before a mapping projection.
- `efd033-singleton-captures-context`: a context captured through one dependency.

## Impact

- **Code:** `EfQueryOperationAnalysis`, the four projection-sensitive rules, `ProjectionDropsIncludeAnalyzer`, and `SingletonCapturesContextAnalyzer`.
- **Tests:** a Mapster stub and chain-proof test, EFD017 mapping tests, and EFD033 dependency tests.
- **Docs:** the EFD017 and EFD033 pages, the CHANGELOG, and `validation/FINDINGS.md`.
