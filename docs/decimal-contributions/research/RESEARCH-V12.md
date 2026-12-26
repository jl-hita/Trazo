# Research round 11 (F12.18): decisions D-113 to D-121

Registry version 10 and proposal edition 8 are unchanged. Nothing is approved, published, sealed or activated. Evidence for every decision: [../INTEGRATED-MANIFEST-V2.md](../INTEGRATED-MANIFEST-V2.md) and the reports in [../proposal/](../proposal/) (`SHADOW-REAL-REPORT.txt`, `COMPARISON-V12.tsv`, `EVALUATION-V12.txt`).

| Id | Decision | Reason | Status |
|---|---|---|---|
| D-113 | The integrated manifest has schema 2: schema 1 plus an optional companion named by id, version, schema and hash. A schema 1 manifest is read as it was written; one that names a companion is refused. | A configuration must be one verifiable unit, and a historical configuration must read exactly as before. | Implemented, inert |
| D-114 | A reading that fails exposes no component and never falls back to another configuration; the comparison refuses a failed side. | A fallback to the current configuration would hide the failure and make a candidate look equal to it. | Implemented |
| D-115 | The candidate potential rule is P2-candidate-2: P2-candidate-1 plus the cap of a High resting on insufficient registry evidence to Medium (11 relations; High 47 to 36). The numbers do not change. | A potential label is a statement about knowledge; it cannot be higher than what supports it. Owner approval to replace P2-candidate-1 is pending. | Candidate only |
| D-116 | Synergist cases: biceps in the one-arm row stays Medium (a direct comparison found it lower than the curl); biceps in the pulldown and triceps in the bench press stay Medium in the candidate and both alternatives are kept as shadow variants (rules P2-alt-synergist-1 and 2). | One trial for the pulldown, untrained men, whole-group endpoint; no comparison at all for the bench press. EMG is not turned into a coefficient. | Variants kept |
| D-117 | No weekly target and no coefficient of biceps or triceps changes. The arm volume is to be reported in three parts (direct, reasoned secondary, inherited secondary); continuity ratios 0.73 and 0.29 are reporting-unit figures, not physiological targets. The pulldown credit (0.5; trial ratio about 1.0, outside its range) is a candidate for review when a second comparison exists (variant D: 17 plans change). | 72 % of the arm volume in the plans is secondary credit and 47 % of arm muscle-plans have no direct set; the plans depend heavily on that credit, so changing it is a decision of its own. | Proposal |
| D-118 | The move from policy C to policy B is conditioned on seven verifiable criteria (T1 to T7), with no calendar expiry. Today it is not complete: T1, T2, T4 and T7 are not ready. C stays the policy. | B changes 94 of 134 plans and no consumer admits "participates, magnitude not estimated"; a consumer that reads an absence as a zero must block completion. | Implemented as a check |
| D-119 | A reference is established only with the ten criteria met, biomechanical coherence, a stated extrapolation scope and an explicit owner approval naming reference, version, who, when and where; no study count is required; the approvals register is empty. | The approval cannot establish what the criteria do not support, and none can be implied. | Implemented, no approval exists |
| D-120 | The real configuration is evaluated from a snapshot built with the product's own capture function over the 155 rows of the seed catalogue (numeric set `caafb98f4ffe5745`, 191 explicit zeros), not from the database. | The database is not reachable from the evaluation environment and no credential was used or requested; the limitation is stated in the report. | Limitation documented |
| D-121 | Differences are classified as expected, potentially problematic or not evaluable and never as better or worse; a difference in the number of credited series is not an improvement. | The comparison describes what the generator would do, not whether it would do it well. | Implemented |

## Facts established in this round

* 467 relations compared; policies A and C: no numeric difference; policy B: 11 numeric differences, all potentially problematic (a number of 1.0 disappears), 94 of 134 plans change.
* The reading of the real snapshot has 0 errors and 2 warnings (two relations with unknown participation that keep a historical number); 9 relations with participation and no estimable magnitude are reported as fallback.
* Biceps and triceps: 64 % and 81 % of their effective volume is secondary credit; the secondary credit is 0.5 in every family, whatever the evidence behind it.
* References: 15, 8 provisional, 7 not established, 0 approved.

## Open for the owner

Replace P2-candidate-1 by P2-candidate-2 (D-115); review the pulldown credit now or after a second comparison (D-117); the reporting unit of the arm volume (D-117); keep C until T1 to T7 are ready (D-118); any approval of a reference (D-119).
