# Spec Delta

## ADDED Requirements

### Requirement: Report a context captured through one dependency
EFD033 SHALL report, at medium confidence, a singleton or hosted-service registration whose implementation takes no context directly, when every public constructor takes a service, a source class or a source interface with at least one implementation, whose implementations in the compilation all take a context in every public constructor. A service or implementation registered as a singleton SHALL NOT be followed.

#### Scenario: Context captured through a dependency
- **WHEN** `AddHostedService<RepositoryWorker>()` registers a worker that takes `IOrderRepository`, whose only implementation takes `ShopContext`
- **THEN** EFD033 reports the registration at medium confidence, naming the dependency, its implementation, and the context

#### Scenario: Dependency registered as a singleton
- **WHEN** the repository is itself registered with `AddSingleton`
- **THEN** EFD033 reports only the repository's registration, at high confidence
