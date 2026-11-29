# Proposal

## Why

EFD037 reports entities materialized into a local when the method reads only a few of their columns. It accepts a closed list of uses, so a result filtered, ordered, or reduced to one element before its columns are read ended the analysis. The validation log names this the obvious next step for recall.

## What Changes

- The result of `Where`, `OrderBy`, `OrderByDescending`, `ThenBy`, `ThenByDescending`, `Skip`, or `Take` over the local is followed. It must itself be used in a supported way, and the operators' lambdas count as reads.
- The element returned by `First`, `FirstOrDefault`, `Single`, `SingleOrDefault`, `Last`, or `LastOrDefault` is followed, directly or through a local it initializes, when it's only read for counted properties.
- An operator given a delegate rather than a lambda, or whose result is returned, materialized again, or passed on, still keeps EFD037 silent.

## Capabilities

### Modified Capabilities

- `efd037-entity-over-fetch`: the supported uses, and the "Unsupported use of the local" scenario.

## Impact

- **Code:** `EntityOverFetchAnalyzer.ResultUsage`.
- **Tests:** new operator cases. Three old negatives that used `Where`, `OrderBy`, and `First().Id` are now positives.
- **Docs:** `docs/rules/EFD037.md`, the CHANGELOG, and `validation/FINDINGS.md`.
- **Validation:** re-run the corpus, and triage the new findings.
