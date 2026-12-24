# Spec Delta

## ADDED Requirements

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
