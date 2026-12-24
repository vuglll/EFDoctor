# Spec Delta

## MODIFIED Requirements

### Requirement: Run the test suite in continuous integration
The repository SHALL include a GitHub Actions workflow that restores, builds, and runs the full test suite on every pull request and on every push to `main`. It SHALL test on Linux with the .NET 10 SDK and, in a separate job, with the .NET 11 SDK and EF Core 11. It SHALL also test on Windows for pull requests into `main`, for pushes to `main`, and nightly.

#### Scenario: Pull request
- **WHEN** a pull request is opened or updated
- **THEN** the workflow builds the solution with warnings as errors and runs every test project on Linux, and also on Windows when the pull request targets `main`

#### Scenario: Required check name is stable
- **WHEN** the Windows job or the .NET 11 job is added
- **THEN** the Linux job that uses the .NET 10 SDK keeps the check name `build-and-test`, which branch protection requires

#### Scenario: EF Core 11 tests
- **WHEN** the .NET 11 job runs
- **THEN** the analyzer tests run against both EF Core 10 and EF Core 11, the CLI tests use the .NET 11 SDK, and the job fails if that SDK is missing

## ADDED Requirements

### Requirement: Test releases with .NET 11
The release workflow SHALL run the test suite with the .NET 11 SDK and EF Core 11 before it publishes, and SHALL NOT publish when any of those tests fails.

#### Scenario: Failing .NET 11 test
- **WHEN** a version tag is pushed and a test fails only with EF Core 11 or the .NET 11 SDK
- **THEN** the workflow fails, and nothing is published

### Requirement: Build and test with the .NET 10 SDK alone
A contributor who has only the .NET 10 SDK SHALL be able to restore, build, and test the solution. Tests that need the .NET 11 SDK SHALL be reported as skipped unless the contributor asks for them.

#### Scenario: Only the .NET 10 SDK is installed
- **WHEN** a contributor runs the documented restore, build, and test commands without the .NET 11 SDK
- **THEN** the build succeeds, the tests pass, and the tests that need the .NET 11 SDK are shown as skipped
