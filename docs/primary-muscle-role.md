# Primary muscle: a role, not a coefficient

Status (24-12-2026, F12.6, PR 428): **implemented, tested and evaluated; nothing approved, published, sealed or activated.** F12.6 is not complete.

## Rule

An exercise's primary muscles are the ones its catalog row lists as primary **and that take part** (contribution above zero). The coefficient is the quantity of work the muscle receives; it never decides the role. `PrimaryMuscleRole` (`src/Trazo.Application/EngineConfig/PrimaryMuscleRole.cs`) is the single place that says so. A catalog entry without its primary list is refused (V-O09); a set in which a listed primary counts below 0.7, or a non-primary counts 0.7 or more, is reported (V-O10) and not repaired.

For set 1 (values 0, 0.5, 1.0) the role gives exactly the muscles that counted 1.0, for every active exercise (205 primary relations before and after). Rowing (cardio) lists primaries that count nothing and has an empty role, as before.

## Consumers

| Consumer | Reads | Why |
|---|---|---|
| Objective candidate build (`ObjectiveCandidateBuilder`) and its validator (`EngineConfigValidator`, V-O06 inputs) | role | Which exercises may fill the hole of a muscle is a question about who the muscle's primary exercises are. |
| Hamstring protection in session fitting (`SessionTimeFit`) | role AND quantity | The exercise must be a hamstring primary; the sets it takes away are still weighted by the coefficient. |
| Volume, delivery, `LoadMetrics`, `RecoveryAdvisor`, `VolumeDelivery`, `PriorityDelivery` | coefficient | Quantity of work. |
| Half-set relevance threshold (`TrainingSupersetPairing`, `TrainingProgramGenerator` hamstring involvement) | coefficient | "Does the muscle take at least a relevant part of a set", not "is it primary". |
| Planner primary lists (`PrimaryMuscleGroups`, trace, user adjustments, technique planner) | catalog list | Already the role; untouched. |

## What the evaluation shows

`docs/muscle-evidence-registry/primary-role/EVALUATION-V1.txt` (SHA-256 inside; two independent processes wrote byte-identical copies, `ac8ff405...`) covers 155 catalog rows (153 active), 467 relations, 20 groups, by group, by exercise and by participation class, with eight isolated decimal scenarios. Findings:

* Set 1: 0 differences between the role and the reading before F12.6; 0 V-O10 problems; the candidate set hash stays `98e588ae...`. The 134-scenario sequential study report has the same SHA-256 before and after (`21e50fa9...`).
* 53 relations disagree with their registry class or band; every one has Weak or Insufficient foundation (`EvidenceInsufficient`), none has Solid or Reasonable. 10 of them are relations the registry calls RelevantSynergist and the catalog declares primary (all primary under the old reading too). None is repaired.
* Unknown stays unknown: 246 relations, 125 of them hold a legacy value of 0 that no step interprets. No NotInvolved relation rests on missing evidence.
* Isolated simulation (`proposals/EVALUATION.txt`): the semantics alone changes 0 blocks (A2 = A). The 2026-12-20 proposal as a whole changes 93.1 % of blocks under the old reading and 63.1 % under the role semantics: about 30 points of the earlier figure were the semantics, the rest are the coefficients. The F12.3 rule's one change (seated calf raise 1.0 to 0.7) changes 0 blocks either way.

## What blocks decimal primaries in production (not changed)

* `TrainingStimulus.Scale` is 0, 0.25, 0.5, 0.75, 1.0, not tenths, and `ExerciseMetadataValidator` requires a primary muscle to count a whole set. **Both guard only the catalog column**; a sealed set is checked by `EngineConfigValidator` V-C04, which already accepts the tenths, and reaches the engine through the provider without passing them (see [decimal-contributions/PROPOSAL.md](decimal-contributions/PROPOSAL.md)). What does block a decimal primary in production is three comparisons with a constant (`>= 1m`, `>= 0.5`) and the fact that a set cannot add a relation the catalog lists do not count; the proposal measures and resolves both.
* Construction of a decimal candidate set, shadow evaluation on real histories and rollback are not built.
