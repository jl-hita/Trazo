# Research of 2026-12-25, second round: pending sources, upper back, deltoids and the consolidated proposal

Registry version 5 and the decimal proposal, edition 3. [RESEARCH-V2.md](RESEARCH-V2.md) stays as the record of the first round. Everything here is a proposal for review: **no real coefficient, set or configuration was changed, nothing was published, sealed, activated or deployed, and the priority model was not touched.**

Base: `main` at `6f30fdd1` (the chain #428 to #435 integrated by merge commits). This round is built on the branch of PR #436 (`feature/evidence-priority-research`, `f3e0fd5`), which is still open; it adds files and does not alter that PR. Editions 1 and 2 of every report are kept as they were (`proposal/COEFFICIENTS-V1.*`, `COEFFICIENTS-V2.*`, `EVALUATION-V2.txt`); the registry of version 3 and of version 4 and their generated reports are under `docs/muscle-evidence-registry/history/`.

One difference with the brief: the bibliographic data of the sources are in `docs/muscle-evidence-registry/sources.json`; there is no `research/sources.json`.

## What was done

1. Looked up again, by exact reference, the five sources with an open copy that could not be retrieved: three were read in part, two remain abstract only ([SOURCES-REVIEW.md](SOURCES-REVIEW.md), second round).
2. Decided the seated dumbbell calf raise (below).
3. Searched again for the upper back (five relations) and the shoulder press: one new kind of evidence (surface EMG of the seated row), no longitudinal trial.
4. Reviewed the other sensitive relations (biceps in pulls, triceps in presses, deadlifts, Bulgarian split squat) against their sheets and searched for what could resolve their open uncertainty.
5. Registry version 5, proposal edition 3, evaluation `proposal/EVALUATION-V3.txt`, inventory `PRIORITY-INVENTORY-V2.*`, sheets [RELATION-SHEETS.md](RELATION-SHEETS.md) (updated).

## 1. The five pending sources

| Source | Text now | Does it change an inference? |
|---|---|---|
| REF-0012 Morin 2025 (J Appl Physiol) | Partial (author's version, HAL) | Yes: it is the same trial as REF-0039; the two Direct links per Romanian deadlift relation counted one trial twice. REF-0012 is Indirect now (EMG is its main outcome) |
| REF-0043 Lazarczuk 2024 | Partial (open version of record) | Yes: a secondary analysis of the 45-degree hip extension trial, outcomes tendon geometry and regional area; Indirect for the Romanian deadlift relations |
| REF-0023 Zabaleta-Korta 2021 | Partial (Zenodo) | Information, and a Direct link for the Smith machine squat; the abstract's claim that exercise selection shaped the regional pattern rests on within-group significances (the groups did not differ in any region) |
| REF-0030 Burke 2024 | Abstract only (repository security page, not bypassed) | No |
| REF-0011 Bourne 2017 | Abstract only (no copy reachable without an institutional sign-in) | No; what Lazarczuk says of it is recorded in the source note |

Consequence for the Romanian deadlift relations (51 and 30 plans): the Direct evidence is one trial of the stiff-leg deadlift (REF-0039, 12 untrained people in that group, whole-hamstring volume +7.0 %, semimembranosus +11.2 %, biceps femoris not significant) plus an Indirect 45-degree hip extension trial. The foundation Reasonable is kept and recorded as the most fragile of the sufficient foundations that rest on a proxy exercise; if the owner prefers to treat the stiff-leg deadlift as Indirect for the Romanian deadlift, both relations become Weak and the 1.0 stays (it sits inside the plausible range 0.8 to 1.0, so no value would change either way).

## 2. The seated dumbbell calf raise: decision

**Decision: the proposal 1.0 to 0.7 is withdrawn; the legacy 1.0 stays as a provisional working value.** The link to the seated machine calf raise of Kinoshita 2023 (full text) stays in the registry as Indirect evidence, and the review records it with the flag `extrapolation-held`: an Indirect link the review judged too far to move a value. The rule, the thresholds and the other relations are untouched; a test shows that without the flag the rule would propose the change and that the flag is the only reason it does not.

Three levels, kept apart:

| Level | Reading | Basis |
|---|---|---|
| Functional equivalence | Yes, strong | Seated, knee flexed to about 90 degrees, hip flexed, ankle plantar flexion against a vertical load carried on the thighs: the same joint action with the gastrocnemius shortened and the soleus the main plantar flexor. Reasoning from anatomy and mechanics, not a measurement |
| Mechanical similarity | High but not identical | The load line is the same (vertical, through the femurs); differences are practical: a dumbbell on the knees is limited in load and stability, the foot platform and range of motion are chosen by the lifter, and progression is in dumbbell steps. No study compares them |
| Equivalence of growth | Not demonstrated | No study measures the dumbbell variant; none was found by a search for seated calf raise with dumbbell, free weight or machine and for soleus or calf thickness with a seated position |

What the one trial gives: in 14 untrained adults (7 women, 7 men) a within-participant comparison of muscle volume, one leg standing and the other seated, with no control group, found that the seated calf raise grew the lateral and medial gastrocnemius little (+1.7 % and +0.6 %) and the soleus as much as standing (+2.9 % against +2.1 %), where standing grew the gastrocnemius by +12.4 % and +9.2 %. That supports that a seated set is not worth a full set of the calf group; it does not measure how much less. The value 0.7 is the reference value of 2026-12-20, a judgement, not a measurement: the same holds for the machine variant, whose 0.7 stays in the proposal because the exact exercise was tested (a Direct link, the rule's own rule).

Assessment of 0.7 for the dumbbell variant: a reasonable hypothesis, insufficient to move a value. It is not withdrawn for lack of reason but because the rule asks a source that studied the relation, and a loading-device change is where the machine and the free weight can differ in range, load and stability, the variables that decide how much tension the soleus receives. A new category of extrapolation ("same configuration, other equipment") is suggested for the owner to decide, together with the evidence it would need (a trial or a replication with the variant); none was added to the rule.

## 3. Upper back

**Composition.** The catalog has one group, `UpperBack` ("Espalda alta"), not divided into muscles; its documentation names the target of the rows only as "la espalda alta" and does not list which muscles it stands for. The review therefore reads it as what the literature names: the trapezius (upper, middle, lower), the rhomboids and, for some exercises, the posterior deltoid, which has its own catalog group (Deltoids). No estimate was transferred from the latissimus (a separate group, `Lats`).

**Searches.** Trials of hypertrophy measured on the trapezius, rhomboids or the other scapular muscles after rowing, a face pull, a prone or incline Y raise, shrugs or a row variant: none was found in Europe PMC or OpenAlex. What exists: the review of Pedrosa 2026 says that the trapezius (like the pectoral and the latissimus) has not been investigated for muscle length and range of motion, and the meta-regression of Pelland 2026 lists the trapezius area only as an indirect outcome of the lat pulldown and the seated row (no direct exercise).

**What was found.** Two surface EMG studies of the seated row (RX-0009, RX-0010; 14 trained men each): the upper, middle and lower trapezius, the posterior and lateral deltoid and the latissimus are excited in the exercise; a wide grip raises the trapezius and lateral deltoid, a narrow grip the latissimus; fixing the scapulae changes single muscles and phases and not the global excitation. This is **EMG: it shows that the muscles are loaded, not that they grow, and cannot set a class or a coefficient.**

| Relation | Plans (0.1) | Class and foundation | What supports it | Inference | Conclusion |
|---|---|---|---|---|---|
| seated-cable-row / UpperBack | 62 | Unknown, Insufficient | Two EMG studies of the exercise; anatomy | The scapular retractors work in a row; how much a set counts for them is not measured | D |
| barbell-row / UpperBack | 46 | Unknown, Insufficient | Nothing located for this exercise; the row pattern is shared with the seated row, not equivalent (hip hinge, no scapular support, load path) | Extrapolation from the seated row is not accepted: the studies do not include the barbell row | D |
| single-arm-db-row / UpperBack | 35 | Unknown, Insufficient | Nothing located | Unilateral rowing adds trunk rotation demands; no basis for a value | D |
| incline-bench-y-raise / UpperBack | 52 | Unknown, Insufficient | Nothing located for a Y raise | Practice literature names the lower trapezius; the registry has no source for it | D |
| face-pull / UpperBack | 22 | Principal, Weak | Anatomy only; no EMG linked | The face pull is a horizontal abduction and external rotation with scapular retraction: a different exercise from a row, with other muscles in front | D |

None of the five reaches a sufficient foundation, none changes class and the legacy values stay. The conclusion is not that the values are right or wrong: the evidence cannot resolve any of them. The seated row, the barbell row and the single-arm row are not assumed to load the same structures equally, and the face pull and the Y raise are not assumed to be rows.

## 4. Shoulder press and the deltoids

**Representation.** The catalog has one group, `Deltoids` ("Hombros"). Its functions (anterior, lateral, posterior) are a coverage question with no coefficient, as documented; no division was invented here. The owner has stated that the anterior and posterior deltoid are not selection requirements and the lateral deltoid is; no selection rule is proposed.

**Evidence by head.**

| Head | Evidence for a press | Level |
|---|---|---|
| Anterior | The bench press grew it in untrained men (Lanza 2024, abstract only, MRI); the surface EMG of overhead presses shows it excited alike across variants (Coratella 2022, read); the meta-regression classes the barbell shoulder press as a direct anterior deltoid exercise (Pelland 2026, by the authors' classification) | Indirect and EMG; no trial of an overhead press |
| Lateral | The bench press did **not** enlarge the middle deltoid (Lanza 2024); lateral raises did (Larsen 2025, full text, with cable and dumbbell equal); EMG puts the lateral head as a stabiliser of the press path | No trial for presses; the contribution is an inference |
| Posterior | Biomechanics only | None |

No trial of any overhead press measures any head of the deltoid. EMG excitation is not participation in growth and growth of the bench press anterior deltoid is not growth with an overhead press, so the Indirect link added (Lanza 2024 for dumbbell-shoulder-press and ohp / Deltoids) leaves class Principal and foundation Weak. Two further facts decide the sensitivity: the legacy 1.0 lies inside the plausible range 0.6 to 1.0, so even a Reasonable foundation could not move it by the rule, and the group value mixes a head that a press loads strongly with two it loads partly. Conclusion D: the value stays provisional; what would resolve it is a trial of an overhead press measuring the three heads, which was not found.

## 5. Other sensitive relations

| Relation (plans) | Reviewed | Result |
|---|---|---|
| chin-ups / Biceps (53), pull-up / Biceps (42) | Their sheets, the Gentil 2013 abstract, the search for trials of a pull-up that measure the elbow flexors | No new evidence. Chin-ups: class Principal against a legacy 0.5; raising the foundation would make a Contradiction, so it was not raised. Conclusion C |
| dumbbell-shoulder-press / Triceps (50), ohp / Triceps (31) | The bench press trial (Lanza 2024) grew the triceps; Pelland 2026 found half a set for the triceps from presses fits best | Class Unknown to RelevantSynergist and foundation Insufficient to Weak, consistent with the legacy 0.5: an improvement of the record, still provisional (D) |
| deadlift / Hamstrings (41), deadlift / Glutes (28) | New search for a trial of the conventional deadlift measuring the hamstrings or the gluteus; Kassiano 2024 (read) and Morin 2025 (read) are of the stiff-leg version, and Kassiano's both groups trained the deadlift | Nothing new; search notes recorded. D |
| hammer-curl / Biceps (28) | Search for a hammer curl or neutral grip trial | Nothing located; D |
| bulgarian-split-squat / Glutes (32) | Wang 2026 measured the vastus lateralis only; search for a split squat measuring the gluteus | Nothing new; D |

## 6. The decimal proposal, edition 3

Same rule, same thresholds as editions 1 and 2. **The rule proposes one change (seated-calf-raise / Calves 1.0 to 0.7, the machine, tested directly); edition 2 proposed two.** The difference is the withdrawn seated dumbbell calf raise.

| | Edition 1 | Edition 2 | Edition 3 |
|---|---|---|---|
| Inherited kept with support / provisional / pending evidence / not evaluable / proposed change | 121 / 217 / 133 / 7 / 1 | 121 / 217 / 132 / 7 / 2 | 121 / 217 / 133 / 7 / 1 |
| Foundation sufficient | 124 | 124 | 124 |
| Confidence Low / Very low | 104 / 251 | 105 / 250 | 107 / 248 |
| Values the rule moves | 1 | 2 | 1 |

Four relation records changed between editions 2 and 3: the two press / Triceps relations (record improved, value 0.5 unchanged), the seated cable row (EMG now linked; still Insufficient) and the seated dumbbell calf raise (proposal withdrawn). No relation reached a sufficient foundation that did not have one; the Weak and Insufficient relations are 355 of 479 as before. Registry version 5: sources 100 (22 read in part, 8 in full, 67 by abstract), evidence links 387, inferences 479; class Principal 97, RelevantSynergist 59, Marginal 50, NotInvolved 15, Unknown 258; foundation Solid 9, Reasonable 115, Weak 107, Insufficient 248.

**Proposed values (edition 3, unchanged by this review where not listed): seated-calf-raise / Calves 0.7 only.**
**Withdrawn: seated-dumbbell-calf-raise / Calves 0.7 (held; legacy 1.0 kept).**

## 7. Evaluation with the real generator (134 scenarios)

| Variant | Relations changed | Plans differing from A | of which selection only | Effective sets per week | Plans unexplained | V-X effect |
|---|---|---|---|---|---|---|
| A legacy | 0 | 0 | 0 | 105.52 | 0 | 0 |
| P1 edition 1 | 7 | 53 | 4 | 105.30 | 0 | 0 |
| P2 edition 2 | 8 | 61 | 8 | 105.24 | 0 | 0 |
| P3 edition 3 | 7 | 53 | 4 | 105.30 | 0 | 0 |
| P4 conservative (rule's own proposal, edition 3) | 1 | 0 | 0 | 105.52 | 0 | 0 |

* P3 is, relation for relation and plan for plan, P1: the same set hash (`46e37219b56c8a1d`); P2 differs from them in 37 plans, all because of the withdrawn seated dumbbell calf raise. Hashes: A `1f18485ab8a3b807`, P2 `084d684004109f4a`, P4 `05a1433edfff249e`.
* Cover (10.52 muscles), hinge exercises (8.00), accessories, supersets and hamstring primaries are as in A or marginally different; no plan is unexplained and the V-X effect is 0: the changed values are of relations the lists already name, so the effect is of the coefficients alone and not of the lists, the role of a primary muscle or another layer.
* P4 changes no plan of the 134: the machine seated calf raise is not selected in these scenarios.
* The evaluation text is identical in two independent processes; edition 3's JSON and Markdown too.
* **The scenarios are synthetic: they show how the selector and the counting react to a set, not that any variant improves hypertrophy or has been validated with users; more cover or volume is not demonstrated hypertrophy.** No coefficient was chosen to make plans look better.

The sensitivity of edition 1 (the legacy set moved a tenth at a time) is unchanged: it depends on the generator and the legacy set, not on the registry.

## 8. Decisions that need the owner

1. Confirm the withdrawal of the seated dumbbell calf raise 0.7 or require a trial of that variant first; and whether to create a category of extrapolation ("same configuration, other equipment") and with which evidence.
2. Whether the stiff-leg deadlift counts as Direct evidence for the Romanian deadlift relations (kept now, with the proxy written in the registry), or as Indirect.
3. What `UpperBack` stands for: the catalog does not say, and the evidence for it has to be sought per muscle.
4. Whether to read by hand the two abstract-only sources with a legal copy (REF-0030, REF-0011) and to request the three closed ones (REF-0004, REF-0009, REF-0022) through a library; REF-0009 (Lanza 2024) matters most: it underlies the pressing relations of the pectoral, the anterior deltoid and the triceps.
5. Whether the pressing sets count as half a set for the triceps and the deltoid as a convention of the meta-regression (a decision on the accounting, not on the evidence).

## 9. Limits

Three sources were read in part, two remain abstract only and three are closed. The searches covered Europe PMC and OpenAlex; Google Scholar and the publishers' own engines were not usable and the supplementary data of the meta-regressions were not consulted, so a trial of the upper back or a press that those data contain could have been missed. Some hits were screened by title and abstract line only (listed in the sources review). The EMG evidence is acute excitation. The simulation is of the selector on synthetic scenarios.

## Reproduction

`dotnet test --filter "FullyQualifiedName~EvidenceRegistry|FullyQualifiedName~DecimalContributions"` compares each generated file with a fresh run. `TRAZO_DECIMALPROPOSAL3_WRITE=1`, `TRAZO_PROPOSALEVAL3_WRITE=1`, `TRAZO_F122_WRITE_REPORT=1`, `TRAZO_F123_WRITE=1` and `TRAZO_F126_WRITE=1` regenerate them; the registry change itself is the diff of `docs/muscle-evidence-registry/*.json` against `history/registry-v4`.
