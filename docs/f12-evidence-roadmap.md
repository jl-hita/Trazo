# F12: from evidence to a reviewed coefficient set

Status after F12.2 (the registry exists; nothing is approved, nothing is activated).

## Flow

```
sources  ->  evidence links  ->  inference per relation  ->  coefficient proposal  ->  review  ->  immutable candidate set  ->  comparison with set 1  ->  separate publish / activate decision
 (F12.2)       (F12.2)              (F12.2)                     (F12.3, rule)         (F12.5)         (F12.3)                   (F12.4)                        (F12.6, owner)
```

Each arrow is a step that can be reviewed and refused. No step is automatic and none can skip the previous one.

* **Evidence to inference.** A class and a foundation, by the rules in `docs/muscle-evidence-registry/README.md`. Longitudinal hypertrophy outweighs isolated EMG; EMG alone never declares a principal role; absence of evidence is `AbsentNotLocated`, never zero.
* **Inference to coefficient proposal (F12.3).** An explicit rule maps a class and a foundation to a permitted band, and says which value inside the band the relation takes and why. The validator accepts any tenth in [0, 1] (`docs/muscle-contribution-scale.md`); that is a permission, not a recommendation, so a relation with an `Insufficient` foundation gets no proposal and keeps set 1's value unchanged. The proposal references the inference id and version.
* **Review (F12.5).** Each proposed change against set 1 is accepted or refused by a reviewer, recorded by name and date.
* **Candidate set (F12.3).** Versioned and immutable like every set (`engine_contribution_sets`): new content, new hash. Never set 1, never published or activated by this phase.
* **Comparison (F12.4).** The candidate against set 1 on the real engine: plans, volumes and selection (the same sequential evaluator). Reports are new files; historical reports and their hashes stay as they are.
* **Publication and activation (F12.6).** A separate decision of the owner, under the F9 operating procedure and D-28.

## State (registry version 3, proposal set version 1)

Update 25-12-2026: the chain #428 to #435 is integrated in `main`. Research on the 35 relations that move the generator most produced registry version 4 (98 sources, 380 evidence links, 25 revised inferences) and proposal edition 2 (two proposed changes instead of one, both of the seated calf raise family); no relation reached a sufficient foundation that did not have one, 355 of 479 remain provisional and all sixteen high-sensitivity relations below the threshold remain below it. Nothing is approved. See `docs/decimal-contributions/research/RESEARCH-V2.md`.

Update 25-12-2026 (second round): registry version 5 (100 sources, 387 evidence links) and proposal edition 3 (one proposed change: the seated machine calf raise; the seated dumbbell calf raise is held at the legacy 1.0). Five pending sources looked up again (three read in part, two abstract only); no longitudinal trial was found for the upper back or the shoulder press; all sixteen high-sensitivity relations below the threshold remain below it. Nothing is approved. See `docs/decimal-contributions/research/RESEARCH-V3.md`.

Update 25-12-2026 (third round): registry version 6 (109 sources, 400 evidence links) and proposal edition 4: no proposed change. Lanza 2024 could be read only as an abstract; the 19 links of bench press variants are now `Indirect`; both seated calf raises have a `Weak` foundation because 0.7 is not supported by the trial (about 0.4 of the standing change for the whole triceps surae); `UpperBack` has a proposed definition and an extrapolation vocabulary is proposed, both pending the owner. See `docs/decimal-contributions/research/RESEARCH-V4.md`. No real coefficient changed.

Update 25-12-2026 (fourth round): registry version 7 (110 sources) and proposal edition 5: no proposed change. The owner approved the definition of `UpperBack` (option A), the keeping of the inherited 1.0 for both seated calf raises (0.7 withdrawn, 0.4 not adopted) and the extrapolation vocabulary (documentation only). The seated cable row returns to Unknown / Insufficient; 28 relations with a Reasonable foundation and no evidence link are labelled; a ledger of withdrawn values and protection tests for the historical registries were added. Open: F12.5 needs a reviewer; per-link grading of 76 abstract-only sources; F12.6 (publication and activation) is the owner's decision. See `docs/decimal-contributions/research/RESEARCH-V5.md`. No real coefficient changed.

Update 26-12-2026 (eighth round, F12.15): calibration of the model. Registry version 10 and edition 8 unchanged. Audit of the 273 positive relations (states A to E: 2, 99, 51, 38, 83), the percentage defined as an equivalent-set weight against a reference family per muscle, a rubric of the eleven values (the evidence resolves levels, not tenths), the review of the 42 marginal relations of deltoids and upper back and of the 11 adductor relations (no value moves), an audit of the priority classification of the twenty groups and what-ifs on the generator. The needs that cannot be met without schema, engine or display changes are documented as proposals. Nothing is approved, published, sealed or activated.

Update 26-12-2026 (ninth round, F12.16): integrated model. Registry version 10 and edition 8 unchanged. Participation, magnitude and resolution are separate types with a tested validator; 15 reference families (none Established); a companion relation-estimate set bound by hash to the numeric set (the numeric set and its hash do not change); candidate hypertrophic potential P2-candidate-1 (inert); 14 inherited values decided one by one (11 not estimable, 3 kept flagged); consumers of the coefficients audited; the adapter reproduces the legacy set exactly; evaluation of the 134 scenarios in five variants. Nothing is connected, approved, published, sealed or activated. See [decimal-contributions/INTEGRATED-MODEL.md](decimal-contributions/INTEGRATED-MODEL.md) and [decimal-contributions/research/RESEARCH-V10.md](decimal-contributions/research/RESEARCH-V10.md).

Update 26-12-2026 (tenth round, F12.17): shadow evaluator and calibration of the catalogue. Registry version 10 and edition 8 unchanged. A pure shadow evaluator in the inert candidate layer reads the numeric set and the companion side by side over the 462 relations of the 153 active exercises (table with participation, magnitude, resolution, evidence kind, reference, potential and the reason for each difference); the synergist alternative differs from P2 in three relations; intrinsic potential and programmatic need are separate fields; policy C is the transition and B the destination for the 11 relations without a magnitude; ten criteria for a reference (none of the 15 families is established); a matrix for the recalibration of the weekly targets; 134 scenarios in eleven variants reproduced byte for byte in two processes. Nothing connected or approved. See [decimal-contributions/SHADOW-EVALUATOR.md](decimal-contributions/SHADOW-EVALUATOR.md) and decisions D-105 to D-112.

Update 26-12-2026 (twelfth round, F12.19): coherent volume and consumers ready for relations without a magnitude. Registry version 10 and edition 8 unchanged; no coefficient, target or priority changed. The relation state "takes part, magnitude not estimated" exists in the product as a separate optional field (null by default, absent from stored JSON), read by the eight consumers without a number, a zero or a list default (two real gaps found and fixed: the feedback mapper and the allocator's primary volume); a breakdown of the volume into direct sets, credited secondary volume, total equivalent and exposure without magnitude, equal to the engine's one definition in 148 scenarios; the change of volume between two recorded prescriptions with the stored author (reuses the vocabulary of the Premium explanations design, #447, which is a separate pull request on main). B by state equals B by removal in 148 of 148 plans. T1 ready; T2, T4 and T7 not ready; C stays and has no expiry. Biceps and triceps credits unchanged, by family. Open: D-129 (how a configuration states the state), D-132 (whether the statistics show the parts). See docs/decimal-contributions/VOLUME-COHERENCE-F12-19.md and research/RESEARCH-V13.md.

Update 27-12-2026 (thirteenth round, F12.20): declaration and performed volume. No coefficient, target, priority, unit or configuration in force changed; policy C stays with no expiry; nothing activated. A contribution set can now declare, per muscle of an exercise and without a number, "does not participate", "participates, magnitude not estimated" or "participation unknown" (`states`, backed by the companion; closed reader; a number and a declaration for the same muscle are refused; a set without declarations keeps its text and hash). The volume response carries the parts (direct, credited secondary, not estimable, unknown) as nullable fields. Two caller gaps found by following the data to the response: recovery and statistics never received the state; both fixed. The volume really performed is computed from the persisted log by a pure service (no migration). Criteria: T1 met, T2 partially (inherited values are not marked, the apps do not show the parts), T3/T5/T6 met, T4 pending (arm targets), T7 partially. See `docs/decimal-contributions/DECLARATION-AND-PERFORMED-VOLUME-F12-20.md`.

Update 26-12-2026 (eleventh round, F12.18): integrated manifest and real shadow evaluation. Registry version 10 and edition 8 unchanged. Manifest schema 2 with a reader and validator (checks M00 to M16, no fallback on failure); read-only comparison between the current configuration and the candidate over a snapshot of the real catalogue (467 relations; policies A and C without numeric differences, policy B with 11, all potentially problematic); candidate potential P2-candidate-2 (High 47 to 36); biceps and triceps volume study (64 % and 81 % secondary credit; no target or coefficient changed); C to B transition conditions T1 to T7 (not complete); reference protocol with an empty approvals register. Nothing is approved, published, sealed or activated. See `docs/decimal-contributions/INTEGRATED-MANIFEST-V2.md`.

Update 26-12-2026 (seventh round): registry version 10 and proposal edition 8: no proposed change. Gentil 2013 and 2015 resolved as two papers counted as one body of evidence; the pulldown family stays at 0.5 (a separate 0.6 proposal is prepared, not applied); the two-value scale is diagnosed; version 2 of the classification and an evaluation with a one-tenth scan are added. Nothing is approved, published, sealed or activated.

Update 26-12-2026 (sixth round): registry version 9 (121 sources) and proposal edition 7: no proposed change. Elbow flexors of the rows, closed-chain hamstring curls, Romanian deadlifts for the glutes and calf raises reviewed one by one; a stimulus-percentage methodology and a classification of exercises by muscle group are added as research documents (`docs/decimal-contributions/HYPERTROPHIC-*.md`). Nothing is approved, published, sealed or activated.

Update 25-12-2026 (fifth round): registry version 8 (117 sources) and proposal edition 6: no proposed change. The 28 inferences with a Reasonable foundation and no evidence link are decided one by one (17 lowered to Weak, 11 kept with links found in this round); no Solid or Reasonable foundation lacks a Direct or Indirect link; no class and no value moved; the 134 plans of edition 6 are the plans of edition 5. Nothing is approved, published, sealed or activated. See `docs/decimal-contributions/research/RESEARCH-V6.md`.

| Phase | State | What exists | What is not done |
|---|---|---|---|
| F12.0, F12.1 | Completed | Decimal scale contract and validator. | - |
| F12.2 | Completed | Registry: 94 sources, 366 evidence links, 479 inferences; validator and 13 tests; coverage reports. | Per-link grading by reading each abstract-only source. |
| F12.3 | Implemented, research scope | Rule F12.3-1 (`ProposalRules`), proposals, source grading, review approvals; 12 tests. Result: 1 proposed change, 2 pending review, 121 retained, 348 not eligible, 7 not evaluable. | Nothing is approved. The value inside a plausible range is chosen by reasoning, not computed. |
| F12.4 | Implemented as comparison and simulation; semantics attributed apart from coefficients (A2, B2, C2 in `EVALUATION.txt`) | Comparison with set 1, sensitivity by size of change, isolated selector simulation (`EVALUATION.txt`). | Comparison on the real, active engine and on real histories (needs approved values). |
| F12.5 | Prepared | Coherence checks (family spread, exercises with several changes, traceability to graded sources); reviewer approval record bound to the proposal hash. | The review itself: it needs a reviewer. |
| F12.6 | Started: primary-muscle semantics implemented (item 2 below) | `PrimaryMuscleRole`: the primary role is read from the catalog's primary list, not from a coefficient of exactly 1.0; consumers wired: candidate build, objective validator (V-O09, V-O10), hamstring protection in session fitting. Tests prove the same groups and the same candidate hash for set 1, and correct decimal behaviour (0.7, 0.8 stay primary; synergists, marginal and non-participating relations never become primary). | Evaluated in `primary-role/EVALUATION-V1.txt` (see `docs/primary-muscle-role.md`). Blocking decimals in production: the catalog scale (0.25 steps) and the metadata validator (primary = whole set) need an owner decision. Construction of a candidate from approved values, shadow evaluation on real histories, rollback preparation: need approved values. Nothing is built, sealed, published or activated. |

F12 is **not complete**.

## F12.3 rule

* Foundation Solid or Reasonable is the minimum to modify a value (the owner's threshold); Weak and Insufficient never do. Unknown is not zero and absence of evidence is not evidence of absence.
* Even then a value changes only if the legacy value lies outside the plausible range of the evidence; inside the range the evidence cannot distinguish it from its neighbours, so the legacy value is retained.
* A change needs evidence traceable to a source graded Moderate or High; otherwise it is `PendingReview`.
* A proposed value is a tenth in [0, 1] and inside the band of its class: Principal 0.7 to 1.0, RelevantSynergist 0.5 to 0.6, Marginal 0.1 to 0.4, NotInvolved 0.0. A class is a band, not a value.
* Four things stay apart: legacy value, proposal, approved value (`approvals.json`, tied to the proposal hash), activated value (an engine configuration; never here).

## What the comparison found

* The 2026-12-20 proposal differs from set 1 in 124 relations; the rule lets 1 through (`seated-calf-raise` / Calves 1.0 to 0.7, supported by the within-participant trial of Kinoshita 2023, one small untrained trial); 6 more with an eligible foundation stay at the legacy value because it lies inside the plausible range; 116 are blocked by the foundation threshold (52 of them in the deltoids, all Weak).
* No relation with an eligible foundation contradicts the class of its legacy value.
* **Engine finding for F12.6:** the planning code treats a contribution of exactly 1.0 as the primary muscle. The 2026-12-20 proposal would take 48 relations out of 1.0; simulated in isolation, 93 % of the blocks would pick a different exercise list. The rule's single change alone changes no block (the calf is covered by other exercises). A decimal set therefore cannot be activated until the engine's definition of "primary" is decided: that is an engineering and owner decision, not a data one.

## Before F12.6 (publication and activation)

1. A reviewer approves, rejects or defers each proposal (`approvals.json`), with name and date.
2. DONE (this change, owner direction accepted 24-12-2026): "primary" no longer means `== 1.0`. It is the catalog's primary list restricted to relations that take part; `Consistency` reports a primary below 0.7 or a non-primary at 0.7 or above instead of absorbing it. Set 1 is unchanged (same groups for every active exercise, candidate hash `98e588ae...`). Consumers that mean quantity (volume, delivery, the half-set relevance threshold in superset pairing and program generation) keep reading the coefficient on purpose.
3. A candidate set is built from legacy plus approved values, immutable and with its own hash, compared on the real engine (F12.4) and on real histories.
4. The owner decides publication and activation under the F9 operating procedure (D-28). None is authorised.

## Decisions that remain with the owner

* Size threshold for relevant changes: none is adopted; `PROPOSALS.md` shows 0.1, 0.2, 0.3 and 0.5.
* Whether the 6 relations held at the legacy value should be searched further.

## Registry version 3 (source access)

`REF-0047` (Maeo 2021, 20 untrained adults, 12 weeks, seated vs prone curl, within-participant) and `REF-0005` (Krause Neto 2025, systematic review, 12 studies, 318 participants) were read as partial open-access text and are now `PartialText`. `RX-0002` duplicated `REF-0039` and was removed. No class, relation or link changed. `REF-0009` (Lanza 2024) is not open access and stays abstract-only. 262 links from abstract-only sources are still ungraded individually; the next ones by impact are `REF-0004` (squat depth, 32 links), `REF-0009` (bench press, 20), `REF-0001` (dose-response, 8), `REF-0022` (squat alignment, 8), `REF-0015`/`REF-0016` (deltoid EMG, 5 each).

## History of versions

Registry version 1 (24-12-2026, PR 426) is the proposal of 2026-12-20 restated; version 2 (same day) adds the changes listed in the manifest (`supersedes`). A later version keeps the ids, bumps `registryVersion` and records the reason here; git keeps the older files.
