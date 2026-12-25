# Decimal muscle contributions (study and proposal)

| File | What it is |
|---|---|
| [PROPOSAL.md](PROPOSAL.md) | Technical proposal: diagnosis, map of restrictions and consumers, representation, changes by project, history, evaluation, tests, risks, delivery sequence, acceptance criteria, decisions |
| [FUNCTIONAL.md](FUNCTIONAL.md) | The same in plain language |
| [proposal/COEFFICIENTS-V1.md](proposal/COEFFICIENTS-V1.md) | The decimal coefficient proposal: one record per relation of the evidence registry (`COEFFICIENTS-V1.json`), statuses, distribution of evidence and confidence, what has been read. A PROPOSAL, nothing approved |
| [PROPOSAL-EVALUATION.md](PROPOSAL-EVALUATION.md) | Evaluation of the proposal with the real generator (variants A to E, sensitivity to one tenth) and the experimental set `proposal/candidate/`; nothing approved |
| [research/RESEARCH-V3.md](research/RESEARCH-V3.md) | Second research round of 2026-12-25: the five pending sources, the seated dumbbell calf raise decision, upper back, shoulder press; registry version 5, proposal edition 3 (`proposal/COEFFICIENTS-V3.*`), evaluation `proposal/EVALUATION-V3.txt`, [inventory V2](research/PRIORITY-INVENTORY-V2.md), updated [relation sheets](research/RELATION-SHEETS.md); nothing approved |
| [research/RESEARCH-V4.md](research/RESEARCH-V4.md) | Third research round of 2026-12-25: Lanza 2024, the meaning of UpperBack, the seated machine calf raise under F12.3, proposal edition 4 (no proposed change) and its evaluation |
| [research/UPPERBACK-DEFINITION.md](research/UPPERBACK-DEFINITION.md) | Definition of `UpperBack` (approved by the owner on 2026-12-25) |
| [research/RESEARCH-V5.md](research/RESEARCH-V5.md) | Fourth research round of 2026-12-25: the owner's decisions applied, the upper back by structure, Calves, registry consistency, proposal edition 5 and its evaluation |
| [HYPERTROPHIC-STIMULUS-METHODOLOGY.md](HYPERTROPHIC-STIMULUS-METHODOLOGY.md), [HYPERTROPHIC-EXERCISE-PRIORITIES.md](HYPERTROPHIC-EXERCISE-PRIORITIES.md), [HYPERTROPHIC-STIMULUS-EVALUATION.md](HYPERTROPHIC-STIMULUS-EVALUATION.md) | Sixth round of 2026-12-26: what a stimulus percentage means, the generated classification of exercises by muscle group (`proposal/STIMULUS-ESTIMATES-V1.json`) and its evaluation |
| [research/RESEARCH-V7.md](research/RESEARCH-V7.md), [research/ROWS-BICEPS-REVIEW.md](research/ROWS-BICEPS-REVIEW.md), [research/SLIDING-LEG-CURL-REVIEW.md](research/SLIDING-LEG-CURL-REVIEW.md), [research/RDL-GLUTES-REVIEW.md](research/RDL-GLUTES-REVIEW.md), [research/CALVES-E3-REVIEW.md](research/CALVES-E3-REVIEW.md) | Sixth research round: registry version 9, proposal edition 7 (`proposal/COEFFICIENTS-V7.*`, no change) and its evaluation `proposal/EVALUATION-V7.txt` |
| [research/RESEARCH-V6.md](research/RESEARCH-V6.md) | Fifth research round of 2026-12-25: the 28 inferences without a link decided one by one, the evidence priority, registry version 8, proposal edition 6 (`proposal/COEFFICIENTS-V6.*`, no change) and its evaluation (`proposal/EVALUATION-V6.txt`) |
| [research/INFERENCE-QUALITY-REVIEW.md](research/INFERENCE-QUALITY-REVIEW.md), [research/EVIDENCE-PRIORITY-REVIEW.md](research/EVIDENCE-PRIORITY-REVIEW.md) | Decision and reasons for each of the 30 reviewed relations with the global quality analysis; the abstract-only sources ranked by impact, what was read and why the rest was not |
| [research/UPPERBACK-EVIDENCE.md](research/UPPERBACK-EVIDENCE.md), [research/CALVES-REGIONAL.md](research/CALVES-REGIONAL.md), [research/REGISTRY-CONSISTENCY.md](research/REGISTRY-CONSISTENCY.md) | Evidence by structure for the five upper-back relations; the regional study of Calves (recommendation B); the consistency review of the registry |
| [proposal/COEFFICIENTS-V5.md](proposal/COEFFICIENTS-V5.md), [proposal/EVALUATION-V5.txt](proposal/EVALUATION-V5.txt), [proposal/WITHDRAWN-VALUES.md](proposal/WITHDRAWN-VALUES.md) | Proposal edition 5, its evaluation on the 134 scenarios and the ledger of withdrawn values |
| [research/EXTRAPOLATION-CATEGORIES.md](research/EXTRAPOLATION-CATEGORIES.md) | Vocabulary for extrapolating between exercises and apparatus (approved as vocabulary on 2026-12-25; documentation only) |
| [proposal/COEFFICIENTS-V4.md](proposal/COEFFICIENTS-V4.md), [proposal/EVALUATION-V4.txt](proposal/EVALUATION-V4.txt) | Proposal edition 4 and its evaluation on the 134 scenarios |
| [research/RESEARCH-V2.md](research/RESEARCH-V2.md) | Research of 2026-12-25: registry version 4, proposal edition 2, evaluation `proposal/EVALUATION-V2.txt`; [priority inventory](research/PRIORITY-INVENTORY.md) of the 35 relations that move the generator most, [sources review](research/SOURCES-REVIEW.md), [43 relation sheets](research/RELATION-SHEETS.md); nothing approved |
| [SHADOW-AND-ROLLBACK.md](SHADOW-AND-ROLLBACK.md) | The procedure, not executed, to evaluate a decimal set in shadow and roll it back; what is missing (policy, approvals) and the decisions for the owner |
| [REVIEW.md](REVIEW.md) | Integrated review of #428 to #432, history of prescriptions, V-X before and after, exact integration plan (not authorised); evaluation `review/` |
| [DELIVERY-3.md](DELIVERY-3.md) | Delivery 3 (implemented): the catalog column admits the tenths, role apart from size, no migration; evaluation `delivery-3/` |
| [DELIVERY-2.md](DELIVERY-2.md) | Delivery 2 (implemented): V-X, relation states, role apart from size, one validation definition; evaluation `delivery-2/` |
| [DELIVERY-1.md](DELIVERY-1.md) | Delivery 1 (implemented): named contribution predicates, decisions D-1, D-2, D-3, evaluation `delivery-1/` |
| [EVALUATION-V1.txt](EVALUATION-V1.txt) | Reproducible evaluation produced by `DecimalContributionStudyTests` (hypothetical values, isolated, deterministic; the last line is its own SHA-256) |

Code: `tests/Trazo.UnitTests/EngineConfig/DecimalContributions/DecimalContributionStudy.cs` (test project only; no product code is changed).

State (25-12-2026: the chain #428 to #435 is integrated in `main`; research of 25-12 adds registry version 4 and proposal edition 2, edition 1 kept as it was; 24-12-2026): proposal **Designed and Evaluated**; delivery 1 (named predicates) **Implemented and Tested**. No decimal coefficient approved, no set published, sealed or activated. The study reads the catalog seed and builds in-memory copies; it changes no catalog row, set, configuration or migration.

Regenerate the report: `TRAZO_DECIMAL_WRITE=1 dotnet test tests/Trazo.UnitTests --filter FullyQualifiedName~DecimalContributionStudyTests`.
Compare two independent runs: set `TRAZO_DECIMAL_OUT` to a path in each run and compare the files byte for byte.
