# Integrated calibration manifest, shadow evaluation over the real configuration and volume recalibration (F12.18)

Status: **implemented, validated in shadow, inert**. A reader and validator for a configuration manifest of schema 2 exist and work on a verified snapshot of the real configuration; a read-only comparison between the current configuration and the integrated candidate runs over it; the candidate potential carries the cap decided in the previous round; the secondary credit of biceps and triceps has been studied with the real generator; the conditions of the move from the transition policy to the destination policy are checkable and say it is not ready; and the protocol for calling a reference established is in code. Nothing is connected to the generator, published, sealed, activated or approved. Registry version 10 and proposal edition 8 are unchanged.

Generated evidence (reproducible, hashes below): [proposal/SHADOW-REAL-REPORT.txt](proposal/SHADOW-REAL-REPORT.txt), [proposal/COMPARISON-V12.tsv](proposal/COMPARISON-V12.tsv) (467 lines, one per relation), [proposal/EVALUATION-V12.txt](proposal/EVALUATION-V12.txt), the empty [proposal/REFERENCE-APPROVALS.tsv](proposal/REFERENCE-APPROVALS.tsv). Decisions D-113 to D-121 are in [research/RESEARCH-V12.md](research/RESEARCH-V12.md). The previous round is [SHADOW-EVALUATOR.md](SHADOW-EVALUATOR.md); the model is [INTEGRATED-MODEL.md](INTEGRATED-MODEL.md).

| Fingerprint | Value |
|---|---|
| Numeric set of configuration 1 (legacy capture of the effective catalogue, 155 rows, 191 explicit zeros) | `caafb98f4ffe5745` |
| The same set as the study reads it (positive values only) | `1f18485ab8a3b807` |
| Numeric set without the 11 relations that have no estimable magnitude (policy B) | `6fb80ade64d88a10` |
| Priority model 0 / selection rule 0 | `ce613643ff65d11a` / `d667a3a166a81adf` |
| Companion set (462 relations, 15 references), bound to the numeric set | `2c7122bf31bfee4d` |
| Manifest, schema 1, configuration 1 (current) | `caa9dafac5e73646` |
| Manifest, schema 2, candidate (adds the companion, nothing else) | `8fcf9385c36bfd3e` |
| Comparison fingerprint, policies A and C / policy B | `e7298258d7b3865a` / `0ad40a5dbd0c8d0a` |

---

# Part A. Functional level

## A1. What problem this solves

Until now the scientific model (who participates, how much is known about how much, with what evidence) lived next to the numbers the generator reads, with nothing that tied the two together. A change to one could drift from the other without anyone noticing, and a missing number could be read as a zero. This round adds a way to describe a whole configuration, numbers and scientific states together, to check that its parts belong together, to read it back exactly as it was sealed and to compare it with the configuration in force, without any of it reaching the generator.

## A2. The integrated manifest, in plain terms

A manifest is the identity card of a configuration. Schema 1 (the one in force) names a set of numbers, a priority model and a selection rule. Schema 2 names the same three and a fourth part, the **companion**: the scientific description of the numbers. Every part is named with the fingerprint of its sealed content, so a name that points at something else, or at something that was altered after sealing, is caught.

Reading a manifest of schema 1 gives exactly what it always gave: nothing newer is applied to a historical configuration. The candidate of this round names the same numbers, the same priority model and the same selection rule as the current configuration and adds the companion; that is why the comparison below finds that priority and selection are not a cause of any difference.

## A3. What the reader checks

Sixteen checks, each with a code: the schema is supported; the numeric set, priority model and selection rule exist and have the fingerprint the manifest names; the companion reference is complete, exists, has the fingerprint the manifest names, has not been altered since sealing, is written in the supported schema, can be read back to the exact text it was sealed with, passes its own validation, is bound to this numeric set and only holds exercises the catalogue has; the numbers and the scientific states tell the same story; and a source that fails is reported as a failure. If any check fails the reading **exposes nothing**: there is no half configuration and no substitute. A caller that needs a configuration gets an exception that names every error; it never silently receives the current one.

The check that the numbers and the states agree is the one that protects against reading a missing number as a zero: a relation with a number must carry the same number; a muscle reasoned as not involved must not carry one; an explicit zero must not contradict a participation that is shown; a number nobody declared is refused; and a relation that participates without an estimable magnitude may keep its historical number only as a **reported fallback**. On the real snapshot, 9 relations are in that situation and 2 more have an unknown participation and a historical number; all 11 are reported, none is an error.

## A4. The comparison in shadow

The comparison puts the current reading next to the candidate and says, for each of the 467 relations: the number in each, the state in each, whether the difference is in the number or in what the number means, which dimension is the cause (contribution, participation, magnitude and resolution, potential, volume policy), and whether it is expected, potentially problematic or not evaluable. It compares; it does not choose.

Result over the real snapshot, under the three policies for the 11 relations without a magnitude:

| | A: old consumers keep the number | B: no number in volume | C: transition, marked fallback |
|---|---|---|---|
| Relations whose number differs | 0 | 11 (all potentially problematic: a number that existed is gone) | 0 |
| Relations that say something the current reading cannot (participation unknown or without a magnitude, not involved) | 198 | 189 (and 11 more that also change the number: 2 only the number, 9 number and meaning) | 198 |
| Relations not evaluable | 176 | 174 | 176 |
| Relations that only gain a label (resolution, evidence) | 264 | 262 | 264 |

A larger number of credited series is **not** read as an improvement anywhere in these reports: a difference is a statement about what the generator does, not about whether it does it better.

## A5. How to read the reports

* `SHADOW-REAL-REPORT.txt`: the source and its limits, the two readings and their findings, the comparison under each policy (the 11 numeric differences are listed in full), the semantic differences by muscle group, the potential traces (the 11 capped), the three synergist cases and the reference protocol.
* `COMPARISON-V12.tsv`: one line per relation with the number under each policy, the kind, the causes, the assessment under B and C, the potential in the active and in the candidate rule and the reason.
* `EVALUATION-V12.txt`: the 134 scenarios in eight variants, the arm study, the three readings of the same plans and the conditions of the transition.

## A6. How participation, magnitude, evidence, potential and priority are kept apart

Participation says what the muscle does in the exercise. Magnitude is how big the contribution is when that is known; resolution is how far it is known. Evidence is what supports it, with its type and confidence. Hypertrophic potential is the intrinsic potential of the exercise for the muscle and reads no number. Intrinsic priority is the potential seen as a priority label; programmatic need is what the plan lacks. They are different fields in different types and no code path combines them into one score; a test checks that the potential has no field that could carry a magnitude.

## A7. Direct and secondary series

A set counts as **direct** for a muscle when the muscle is a primary of the exercise, and as **secondary** when it is credited through another role. The weekly volume of the generator is the sum of sets times the credit. In the plans of the 134 scenarios the biceps get 2.64 direct sets and 5.07 secondary effective sets per week (64 % of its volume is secondary) and the triceps 2.25 and 6.68 (81 %). 60 of 134 plans have no direct biceps set and 67 no direct triceps set. The credit is the same for every secondary relation (0.5, from the role), whatever the family.

## A8. Biceps and triceps: what the evidence says and what is proposed

* **Rows.** A direct trial found the one-arm dumbbell row grew the elbow flexors about half as much as the curl (+5.16 % against +11.06 %, 10 untrained men, 8 weeks). The credit of 0.5 for rows is consistent with it.
* **Pulldowns.** A direct trial found the wide-grip pulldown grew the elbow flexors as much as the curl (+6.10 % against +5.83 %, 29 untrained men, 10 weeks). The ratio is about 1.0, outside the judgement range [0.3 to 0.9] the candidate records. One trial, untrained men, the whole elbow flexor group as endpoint: not enough to change a coefficient, enough to flag the range and to evaluate the consequence.
* **Presses and dips for the triceps.** A direct trial shows the bench press grows the triceps; no trial compares it with an extension at matched sets. The magnitude stays provisional.
* **Not all rows, pulldowns or presses are equal and the code does not assume it**: inside each family the report counts how many relations rest on a direct comparison, a reasoned estimate or an inherited number. For the biceps, 1 of 9 pulldown and pull-up relations and 1 of 15 row relations rest on a direct comparison; the rest are extrapolated or inherited.
* **Double counting.** A set that loads the lats fully and the biceps at half is not a duplicated set: each muscle receives its own dose. The risk is different: targets that were written for direct sets are met with secondary credit. With the current plans, 72 % of the arm volume is secondary and the targets are met in 92 % of the cases; counting direct sets only, they would be met in 18 %; counting direct sets plus the secondary credit that is a reasoned estimate, in 61 %.
* **Stress tests** (not proposals): removing the secondary arm credit changes 120 of 134 plans, adds 95 exercises and cuts the plans with no direct set from 127 to 32; halving it changes 120 plans; giving the whole pulldown family 1.0 changes 89 plans and raises the unmet targets from 90 to 98. The plans depend heavily on this credit.
* **Policies compared**: A current (reference); B destination (the 11 relations without a number: 94 plans change, none because of the arms); C transition (the plans of A, the 11 marked); D the pulldown credit at the ratio of its trial (1.0; 17 plans change, 3 exercises leave, none enters, direct sets fall 2.45 to 2.41; a candidate under review, not adopted).
* **Recommendation.** Keep the weekly targets and the coefficients as they are. Report the arm volume in three parts (direct sets, secondary credit that is a reasoned estimate, secondary credit that is inherited) so a target is read against what supports it. Review the pulldown credit when a second comparison exists. If a future unit change is made, the continuity ratios for the plans of today are 0.73 (direct plus reasoned secondary) and 0.29 (direct only): a target in either unit would have to be multiplied by them to demand the same of the same plans. They are not physiological targets.

## A9. The transition from C to B

C keeps the historical number of the 11 relations as a marked fallback and reproduces every plan; B removes it and changes 94 of 134 plans. B is the honest destination and C stays the policy until **all** of these are ready (no calendar date is involved):

| | Condition | Today |
|---|---|---|
| T1 | every consumer admits "participates, magnitude not estimated" | **not ready**: the eight consumers read one number per muscle |
| T2 | statistics distinguish observed, estimated, inherited and not estimable values | **not ready** |
| T3 | the historical projection stays reproducible | ready |
| T4 | the biceps and triceps targets are recalibrated and evaluated | **not ready**: proposal only |
| T5 | compatibility with historical configurations is tested | ready |
| T6 | a complete comparison of the results exists | ready |
| T7 | the transition is reversible and traceable | **not ready**: no mechanism |

The eight consumers are the selection and series generation, the need slots, the weekly targets and balancing, the adaptation and learning from feedback, the recovery advisor, the load metrics (statistics), the catalogue to candidate mapping and the contribution keeper. None of them has the vocabulary of the candidate layer, so any of them would read a missing number as zero. The transition is **not complete** and the reports say so.

## A10. What makes a reference established

A reference family is **provisional** when its unit, its defining exercises and its limitations are stated. It is **established** only when, in addition: the longitudinal hypertrophy evidence, its quality and consistency, the comparability of the protocols, an uncertainty derived from data and the applicability to the catalogue are met; the family is coherent with the biomechanics and function of the muscle; the scope of its extrapolation to other exercises is stated; and the owner of the model has approved this exact reference and version, in a register that records who, when and where the decision is written. No number of studies is required and an approval cannot establish what the criteria do not support. The register is empty: nothing is approved and no approval is simulated.

State of the 15: 8 provisional (chest, lats, lateral deltoid, biceps, triceps, quadriceps, hamstrings, glutes), 7 not established (upper back, deltoids as a group, calves, abdominals, obliques, adductors, forearms). The provisional ones lack the same five things (longitudinal evidence that compares the reference with another exercise at equal sets, quality and consistency, comparable protocols, an uncertainty derived from data and catalogue applicability); the seven lack an anatomical definition and reference exercises as well.

## A11. What stays provisional and why

The magnitude of every relation that is not a reasoned estimate; the 11 relations without a magnitude; the potential of 84 relations that cannot be evaluated; the three synergist cases (below); all 15 references; the weekly targets. The reasons are in the evidence, not in the model: no reference is established, the trials are few and mostly in untrained men, and several are known only from the abstract.

## A12. The three synergist cases

| Case | Direct evidence | Decision |
|---|---|---|
| Biceps in the one-arm row | a direct comparison found it clearly **lower** than the curl | stays Medium; the first alternative (High) is not supported |
| Biceps in the lat pulldown | a direct comparison found **no difference** from the curl; one trial, untrained men | evidence that could justify High; not adopted for one trial; kept as a variant (rule P2-alt-synergist-2) |
| Triceps in the bench press | a direct trial shows growth; no comparison with an extension | unresolved; stays Medium until a comparison exists |

The cap decided before, which limits to Medium the 11 relations whose High rested on a reasoning no registry evidence supports, is now implemented in the candidate potential (rule P2-candidate-2): High falls from 47 to 36. No number and no relation of the product changes.

## A13. What a future activation would need

1. Owner approval of the transition policy and of the references used.
2. A store for manifests of schema 2 and companions in the product, with the reader of this round behind the existing shadow comparison, run on the real database in read-only mode.
3. Every consumer of the stimulus able to carry "participates, magnitude not estimated", and statistics able to say what kind of value they hold (T1, T2).
4. A recalibration of the arm targets, evaluated, and the review of the pulldown credit (T4).
5. A reversible activation with its trace (T7), a verified disposable database for the publication, sealing and rollback path, and the production protections untouched.

---

# Part B. Technical level

## B1. Components (all in `src/Trazo.Training/Calibration/`, inert)

| File | Responsibility |
|---|---|
| `IntegratedManifest.cs` | `IntegratedManifest` (schema 2: configuration id, `ComponentRef` for numeric set, priority model and selection rule, optional `CompanionRef` with id, version, schema and hash; canonical text and SHA-256), `ICalibrationComponentSource`, `SnapshotComponentSource` (immutable), `IntegratedConfigReader` (checks M00 to M16), `IntegratedConfigReading` (`ReadingMode` LegacyNumericOnly / Integrated / Failed; `RequireValid()` throws, never substitutes) |
| `RelationEstimateSet.cs` | adds `Parse(canonicalText)`: reads a stored companion back; writing the result again gives the same text and hash; a text that is not a companion throws `FormatException` |
| `ConfigComparison.cs` | `ConfigComparer.Compare` (kind: Identical, Annotation, Semantic, Numeric, NumericAndSemantic; causes; assessment), `ComparisonResult` (refused when either reading failed), `PotentialTrace`, `HypertrophicPotentialCandidate2` (P2-candidate-2) |
| `PotentialAlternative.cs` | `HypertrophicPotentialAlternative2` (P2-alt-synergist-2) and `ComparativeOutcome` |
| `ReferenceProtocol.cs` | `ReferenceProtocol.Evaluate` (technical status, final status, approval state), `OwnerApproval`, `ParseRegister`, `TransitionAssessment` (T1 to T7), `ConsumerReadiness` |

The test side (`tests/.../DecimalContributions/`) feeds them: `ManifestFixture` builds the snapshot with the product's own `EngineLegacyCapture` over the 155 rows of the seed catalogue; `ShadowRealReport` and `ProposalEvaluationV12` write the reports; `TwelfthRoundTests` holds 15 tests.

## B2. The reader

`IntegratedConfigReader.Read(manifest, source)` is a pure function of its two arguments. Order: schema (M01), numeric set (M02, M03), priority model (M04), selection rule (M05), catalogue integrity of the numeric set (M15), then, if a companion is named: complete reference (M06), existence (M07), stored hash equals the declared one (M08), text hashes to the stored hash (M09), schema (M10), parse and exact round trip (M11), companion validators (M12), binding to the numeric set (M13), catalogue integrity of the companion (M15), coherence between numbers and states (M14). Any exception of the source is reported as M16. A legacy manifest (schema 1) reads as `LegacyNumericOnly` and a schema 1 manifest that names a companion is refused.

## B3. Why the source is a snapshot

The real configuration is stored in the database, which is not reachable from the evaluation environment (the container runtime does not start here), and no credential was used or requested. The snapshot is what the product's own capture function produces from the effective catalogue: the 155 rows of the seed, 153 active, with 191 explicit zeros the study set omitted. Its fingerprint is `caafb98f4ffe5745`, and the positive part is exactly the study set (`1f18485ab8a3b807`). The limitation is stated in the report: any change made in the database after the seed is not seen. The reader depends only on `ICalibrationComponentSource`, so a database reader can be added later without touching it; a source scan in the tests keeps I/O, environment, database and network references out of the layer.

## B4. The comparison

Per relation (exercise and muscle over the union of the numeric set and the companion): the current number is the value above zero in the numeric set or absent; the candidate number is what the accounting of the policy gives (`VolumeAccounting`, with the generator's view). `Numeric` means the number the consumers see differs; `Semantic` means the candidate says something the current reading cannot; `Annotation` means the same number with its resolution and evidence. A number that disappears or appears is potentially problematic; participation unknown or without magnitude is not evaluable; potential differences carry the cause `Potential`. A failed reading on either side refuses the comparison with its own findings.

## B5. The potential

P2-candidate-2 = P2-candidate-1 plus: a High with insufficient registry evidence (kind `Insufficient`) and growth evidence not direct is Medium. It reads no number; the trace carries the active tier, the P2 level, the candidate level, the reason, the evidence kind, the confidence, the foundation and the rule version.

## B6. The evaluation

The 134 scenarios run on the real generator for eight numeric sets (A, real capture, B, D and three stress tests; C is A). A, the real capture and C give A's plans; B changes 94 (45 hypertrophy, 49 strength). Volume, coverage and unmet targets are read in the legacy units for every variant so that plans are compared on one scale. No plan differs without an exercise whose number changed.

## B7. Reproducibility

Every report is written under an invariant culture and compared byte for byte with the committed file; a test regenerates them under `es-ES` and compares. Two independent processes (one of them with invariant globalization) produced identical files (md5 below).

| File | md5 |
|---|---|
| SHADOW-REAL-REPORT.txt | `d7068e487c3012023f04b5c367c2de5f` |
| COMPARISON-V12.tsv | `ef711c7dd95d7944942b41670b810655` |
| EVALUATION-V12.txt | `d1fcce3b65e5f1b97b5f792a171b22e4` |

## B8. Scientific limitations

EMG is not growth and no coefficient was derived from it; the trials are mostly in untrained men and several are known only from the abstract; the endpoint of the arm trials is the whole elbow flexor group; the sensitivity variants are stress tests; the thresholds of the double-counting reading in the previous round are indicative; the 134 scenarios are a battery of the generator, not a population of users.

## B9. Owner decisions pending

1. Whether C stays as the policy until T1 to T7 are ready (D-118).
2. Whether the pulldown credit is reviewed now or when a second comparison exists (D-116, D-117).
3. Whether the arm targets are recalibrated in a reporting unit and which (D-117).
4. Whether the candidate rule P2-candidate-2 replaces P2-candidate-1 (D-115).
5. Approval of any reference (D-119): the register is empty.
