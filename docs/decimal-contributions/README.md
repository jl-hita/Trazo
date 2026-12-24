# Decimal muscle contributions (study and proposal)

| File | What it is |
|---|---|
| [PROPOSAL.md](PROPOSAL.md) | Technical proposal: diagnosis, map of restrictions and consumers, representation, changes by project, history, evaluation, tests, risks, delivery sequence, acceptance criteria, decisions |
| [FUNCTIONAL.md](FUNCTIONAL.md) | The same in plain language |
| [EVALUATION-V1.txt](EVALUATION-V1.txt) | Reproducible evaluation produced by `DecimalContributionStudyTests` (hypothetical values, isolated, deterministic; the last line is its own SHA-256) |

Code: `tests/Trazo.UnitTests/EngineConfig/DecimalContributions/DecimalContributionStudy.cs` (test project only; no product code is changed).

State (24-12-2026): **Designed and Evaluated. Not Implemented, not Approved, not Activated.** The study reads the catalog seed and builds in-memory copies; it changes no catalog row, set, configuration or migration.

Regenerate the report: `TRAZO_DECIMAL_WRITE=1 dotnet test tests/Trazo.UnitTests --filter FullyQualifiedName~DecimalContributionStudyTests`.
Compare two independent runs: set `TRAZO_DECIMAL_OUT` to a path in each run and compare the files byte for byte.
