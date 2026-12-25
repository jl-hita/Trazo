# Research of 2026-12-25, third round: Lanza 2024, the meaning of `UpperBack`, the seated calf raise and the proposal edition 4

Registry version 6 and the decimal proposal, edition 4. [RESEARCH-V3.md](RESEARCH-V3.md) and [RESEARCH-V2.md](RESEARCH-V2.md) stay as the record of the earlier rounds. **No real coefficient, set or configuration was changed, nothing was published, sealed, activated or deployed, the priority model was not touched, and the thresholds, bands and eligibility of F12.3 are those of PR 428 to 435.**

Status of what is written here: *scientific decision* = a conclusion the evidence forces (it is in the registry); *proposal of the researcher* = a recommendation pending the owner; *owner's decision pending* = listed in section 9; *technical change implemented* = only documentation, registry data and tests.

## 0. Starting state (checked, not assumed)

| Item | Found |
|---|---|
| `main` | `6f30fdd1d5c1c68bf8b1c908ddeb506e9fb24275` (#428 to #435 integrated), unchanged |
| #436 | open, base `main`, head `f3e0fd50`, not touched |
| #437 | open, base `feature/evidence-priority-research`, head `62ff7423`, not touched; its CI was green |
| This round | branch `feature/evidence-priority-research-3` from #437 |
| #409 | open, head `c83394167aff1b93380d7dd4867fb6e78841df98`, intact |
| `deploy.yml` | `on: workflow_dispatch` only; last deployment 2026-12-20 |
| `Trazo-wt-families` | `git status --porcelain` MD5 `5ef0ab15c88e51a12c2a4720ac7e4b2a`, as expected |

Two differences with the brief, both corrected here: the registry of #437 was **version 5**, not 4 (version 4 is the one of #436); and the study of Kinoshita lasted **12 weeks** (the second-round narrative did not state the duration).

## 1. Lanza 2024 (REF-0009)

Full text **not obtainable** by legal means (closed; no repository copy; Europe PMC, OpenAlex and Semantic Scholar agree; the publisher's own host answered a related paper with a security check that was not bypassed). The **complete abstract** was read; the earlier registry text paraphrased part of it. Details, access log and the table of what the abstract says are in [SOURCES-REVIEW.md](SOURCES-REVIEW.md), third round.

What it gives: 24 men (13 trained, 11 controls), 10 weeks of bench press at 50-55 % of 1RM, MRI area. Pectoralis major, pectoralis minor, anterior deltoid and triceps grew more than in the controls (P ≤ 0.019); within the trained group the pectoralis major grew more than the pectoralis minor and the triceps (P ≤ 0.030) and every muscle more than the medial deltoid (P ≤ 0.016). Not read: figures, sizes of the changes, the implement.

Read with the care the brief asks for: the medial deltoid "not growing more than the control" is not evidence that it did not grow; and the differences between muscles are within one exercise.

Effect on the registry (all inside version 6):

* The three links of the bench press itself (Chest, Triceps, Deltoids) stay Direct. The Deltoids link is **partial**: the anterior head grew, the medial did not.
* **19 links to variants of the bench press** (dumbbell, incline, Smith, machine, paused, close-grip) were `Direct` and are now `Indirect`: the trial trained the bench press, and those are other exercises. Their class, foundation and value did not change; their evidence state did.
* The links to flys, dips and the incline-deltoid relations stay `NotEvaluated`; the overhead presses keep the `Indirect` links of version 5.
* Pectoral major > minor and triceps supports the existing classes (Chest Principal, Triceps RelevantSynergist at 0.5). **No value changes.** The coefficient of the triceps in a press is a counting convention that the meta-regression of Pelland 2026 supports at half a set; a tenth cannot be resolved by a trial of 13 men.

## 2. What `UpperBack` is

Full audit, options and recommendation in [UPPERBACK-DEFINITION.md](UPPERBACK-DEFINITION.md). Short form:

* **Today:** an enum value shown as "Espalda alta", one of six main planner targets and ten configurable priorities; defined nowhere. By use it already contains the upper trapezius (the shrugs have no other group), the middle and lower trapezius (Y-raise, face pull, rows) and, by anatomy, the rhomboids. The latissimus (`Lats`), the posterior deltoid (`Deltoids`), the serratus (`Serratus`) and the erectors (`ErectorSpinae`) are separate groups.
* **Proposal of the researcher (owner's decision pending): option A, keep the group and write its composition** (trapezius, all parts; rhomboids; levator scapulae as a minor associate), with the later option D (a functions layer like the deltoid's) as the way to say which part an exercise loads. B (exclude the upper trapezius) leaves the shrugs without a group; C (split) needs a migration of 26 exercises, a new priority and translations for no measurable gain, because no trial separates the parts.
* **Impact if approved:** documentation only. In the engine, selection and statistics nothing changes. The impact on the evaluation is zero by construction (no value changes), which was checked: the sets of the legacy variant and of the conservative variant have the same hash.

## 3. The five upper-back relations

Under the definition above (a table with the structures that receive a relevant share is in the definition document, section 5):

| Relation | Evidence by dimension | Registry v6 | Conclusion |
|---|---|---|---|
| seated-cable-row / UpperBack (62 plans) | EMG of the exercise itself: all three parts of the trapezius excited, more with a wide grip (Padovan 2026, two reports); hypertrophy: whole-programme upper trapezius area +10-14 % in 11 weeks with a seated row among the exercises (Rønnestad 2007; open dataset), not attributable to the row; anatomy | Unknown/Insufficient → **Principal/Weak** | D: loading shown; growth of the middle and lower trapezius and rhomboids not measured; value kept |
| incline-bench-y-raise / UpperBack (52) | EMG of prone and Y exercises (Ekstrom 2003; Adachi 2022; Hwang 2025): lower trapezius 46-63 % and rhomboid major 35-54 % of the maximal contraction, unloaded or with light loads; none is this exercise | Unknown/Insufficient | D |
| barbell-row / UpperBack (46) | EMG of a "prone barbell row" (Fischer 2025; support of the trunk not described) | Unknown/Insufficient | D |
| single-arm-db-row / UpperBack (35) | EMG of a one-arm row (Andersen 2012, women, implement not named) | Unknown/Insufficient | D |
| face-pull / UpperBack (22) | Anatomy only; a second search found no EMG or trial for the trapezius; a model for the posterior deltoid (Zhu 2025) | Principal/Weak | D |

Rules respected: EMG alone cannot declare a class (the validator enforces it; only the seated row, which has a hypertrophy link of a whole programme, moved, and to a Weak foundation); Unknown is not zero (every legacy value stays); no value of this group is proposed.

**Searches:** more databases than before (Europe PMC, OpenAlex, Semantic Scholar, the open dataset of the Pelland meta-regression), with terms for each muscle, exercise and measure. **No longitudinal trial that measures the middle or lower trapezius or the rhomboids after any exercise was found**; the statement is about those databases, not about the world. The meta-regression's "trapezius" row rests on one whole-programme trial (Rønnestad 2007) and its "anterior deltoid" row on one whole-programme study (Yue 2018): neither is a trial of an exercise.

## 4. The seated machine calf raise (the one change of edition 3)

The brief asked whether `seated-calf-raise / Calves 1.0 → 0.7` meets F12.3. I re-read the full text of Kinoshita 2023 (Frontiers in Physiology 2023, doi 10.3389/fphys.2023.1272106; PMC10753835).

**Data (verified in the text).** 14 untrained adults (7 women, 7 men, 23 ± 2 years); one leg trained standing (knee extended) and the other seated (knee flexed to 90°), on machines, 5 sets of 10 repetitions at 70 % of 1RM, 2 s up and 2 s down, twice a week for 12 weeks; muscle volume by MRI of each gastrocnemius head, the soleus and the whole triceps surae; no control group.

| Muscle | Standing | Seated | Between legs |
|---|---|---|---|
| Lateral gastrocnemius | +12.4 % | +1.7 % (not significant within the leg) | p = 0.001, d = 1.53 |
| Medial gastrocnemius | +9.2 % | +0.6 % (not significant within the leg) | p = 0.002, d = 1.58 |
| Soleus | +2.1 % | +2.9 % | p = 0.410, d = 0.2 |
| Whole triceps surae | +5.6 % | +2.1 % | p = 0.011, d = 0.88 |

**Questions of the brief.**

* *Was it read enough, are the data right?* Yes: full text, the numbers above are from the Results and the abstract.
* *Which muscles, can the effect be assigned to regions?* The three muscles of the triceps surae were measured separately. The effect is **not** uniform: the seated position barely trains the gastrocnemius and trains the soleus as much as standing. Per muscle the seated/standing ratio is about 0.14 (lateral), 0.07 (medial) and 1.4 (soleus).
* *Does it support 0.7?* **No.** For the group as a whole (what the catalog calls `Calves`), the ratio of the whole-triceps-surae changes is 2.1/5.6 ≈ **0.4**. 0.7 is the reference value of 2026-12-20, a reasoned figure inside a plausible range of 0.5 to 0.9; the trial does not measure it, and its point estimate is below that range.
* *Empirical or a choice inside the band?* A choice. Under F12.3 a value must lie inside the band of its class: the class `Principal` allows 0.7 to 1.0; the data point to the band of a `Marginal` relation (0.1 to 0.4). **Class and value are not coherent with each other nor with the data.** This is an inconsistency of the earlier editions that this round makes explicit.
* *Sample and no control group:* one within-participant trial of 14 untrained adults, unreplicated. The within-person design makes the comparison of the two legs strong (each person is his or her own control), which is why the direction is believed; the lack of a control group limits the claim that each leg grew in absolute terms, not the comparison of legs. The authors argue the repeatability of the measurement (coefficients of variation 9.8 %, 2.2 % and 1.8 % for the lateral gastrocnemius, medial gastrocnemius and soleus).
* *Extra evidence to raise confidence?* None found for the seated calf raise.
* *Applicable to the exact exercise of the catalog?* Yes for the machine; the exercise trained in the study is the exercise of the relation.

**Application of F12.3 (unchanged rule).** Eligibility needs a Solid or Reasonable foundation, a source graded Moderate or High and a value in the band of the class. The source is acceptable (a controlled MRI trial in a peer-reviewed journal, full text). The evidence is Direct. But the foundation the earlier editions gave the relation (`Reasonable`) was **inherited** from the confidence label of the 2026-12-20 proposal ("Per-link grading by reading each source is pending", registry README); after reading the source the foundation of **the value 0.7** is `Weak`: the direction is supported (less than standing, in the gastrocnemius), the magnitude is not, and the value of the group depends on how the catalog weighs the gastrocnemius and the soleus inside `Calves`, which it does not say.

**Decision: C. The value 0.7 is not justified and is withdrawn from the proposal.** The evidence is Direct and of acceptable quality; what fails is that it supports "less than standing", not "0.7". The registry (version 6) records it: foundation Reasonable → Weak, flag `magnitude-not-supported`, the full reasoning in the inference; the rule, unchanged, then proposes no change. Edition 4 therefore proposes **no change at all**.

**What the evidence does say, quantified for the owner (owner's decision pending).** The legacy 1.0 is above the plausible range and above what the trial measured. If the owner wanted the group value to follow the trial, the figure is about 0.4 for the whole triceps surae, which is in the Marginal band and below the reference range; or Calves could be weighed by muscle, or split into gastrocnemius and soleus, in which case the seated raise would be a full-value soleus exercise and a near-zero gastrocnemius exercise. The effect on the generator of the first option was measured as an experiment (variant X1, section 7): 37 of 134 plans change, the effective sets per week fall by 0.85, no plan is unexplained.

**Correction of the second round (stated openly).** To withdraw the seated dumbbell calf raise the second round added a condition to the helper of the eligibility rule in the tests (`Traceable` ignores an inference flagged `extrapolation-held`). That was a change in how the rule is applied, and the narrative said the rule was untouched. In this round both seated calf raises are held back **by their foundation** (Weak), the hold is no longer needed, and a test checks that no inference with a sufficient foundation carries it. The helper line stays only so that edition 3 and its report remain reproducible from the frozen registry of version 5; the owner may remove it.

## 5. Extrapolation between apparatus

Proposal of the researcher, in [EXTRAPOLATION-CATEGORIES.md](EXTRAPOLATION-CATEGORIES.md): keep three levels apart (functional equivalence, mechanical similarity, equivalence of growth) and label an `Indirect` link with a category (same pattern/another variant; same joint configuration/another implement; same muscle/another function; between exercises). It would solve the near-versus-far problem seen in the dumbbell calf raise and in the 19 bench press variants, it would not make an extrapolation eligible, and the minimum migration is an optional field on 82 `Indirect` links. **Not implemented**; no schema, rule or threshold changed.

## 6. The decimal proposal, edition 4

Rule, thresholds and bands: those of F12.3, unchanged.

| | Edition 1 | Edition 2 | Edition 3 | Edition 4 |
|---|---|---|---|---|
| Registry version | 3 | 4 | 5 | 6 |
| Kept with support / provisional / pending evidence / not evaluable / proposed change | 121 / 217 / 133 / 7 / 1 | 121 / 217 / 132 / 7 / 2 | 121 / 217 / 133 / 7 / 1 | 121 / 217 / 134 / 7 / **0** |
| Sufficient foundation | 124 | 124 | 124 | 122 |
| Confidence Medium / Low / Very low | 115 / 104 / 251 | 115 / 105 / 250 | 115 / 107 / 248 | 113 / 110 / 247 |
| Values the rule moves | 1 | 2 | 1 | **0** |

* **Proposed values: none.** **Withdrawn: seated-calf-raise / Calves 0.7 (edition 1 to 3) and seated-dumbbell-calf-raise / Calves 0.7 (edition 2).** **Kept: every legacy value** (provisional where the evidence is not sufficient; supported where it is). No change of UpperBack, no change of Lanza's relations.
* Thirty relation records differ from edition 3: 19 evidence states from the regraded Lanza links, the seated cable row and the other upper-back relations (new EMG links), the two calf raises (foundation), the standing calf raise (its trial is now linked as Direct). None changes a value.
* Registry version 6: sources 109 (23 partial, 8 full, 75 abstract, 2 metadata only, 1 not read), evidence links 400, inferences 479; class Principal 98, RelevantSynergist 59, Marginal 50, NotInvolved 15, Unknown 257; foundation Solid 9, Reasonable 113, Weak 110, Insufficient 247; the Weak and Insufficient relations are 357 of 479.

## 7. Evaluation with the real generator (134 scenarios)

[proposal/EVALUATION-V4.txt](../proposal/EVALUATION-V4.txt). Variants: A the legacy set; P1, P2, P3, P4 the "sufficient foundation only" values of editions 1 to 4; P5 the rule's own proposal of edition 4; X1 the experiment "both seated calf raises at 0.4" (not a proposal).

| Variant | Relations changed | Plans differing from A | Selection only | Effective sets per week | Cover | Hinges | Accessories | Supersets | Unexplained | V-X effect |
|---|---|---|---|---|---|---|---|---|---|---|
| A legacy | 0 | 0 | 0 | 105.52 | 10.52 | 8.00 | 40.78 | 0.00 | 0 | 0 |
| P1 edition 1 | 7 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P2 edition 2 | 8 | 61 | 8 | 105.24 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P3 edition 3 | 7 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P4 edition 4 | 6 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P5 conservative (edition 4) | 0 | 0 | 0 | 105.52 | 10.52 | 8.00 | 40.78 | 0.00 | 0 | 0 |
| X1 seated calves 0.4 | 2 | 37 | 4 | 104.67 | 10.52 | 8.00 | 40.78 | 0.00 | 0 | 0 |

* **Causes kept apart.** P4 and P1 and P3 differ by no plan (0 of 134): the six hamstring-curl and pushdown changes explain the 53 plans; the machine seated calf raise, which edition 3 changed, is **not selected in any of the 134 scenarios**, so withdrawing it moves nothing. P2 differs from P4 in 37 plans, all caused by the seated dumbbell calf raise (withdrawn since edition 3). X1 differs from A in 37 plans, all caused by the two seated calf raises (only the dumbbell variant is selected). The conservative variant P5 equals A: **the rule's own proposal moves no plan**.
* `UpperBack` definition: no value depends on it, so its effect on the plans is nil; the same hash of A and P5 (`1f18485ab8a3b807`) shows that edition 4's own proposal is the legacy set. Hashes: P1 `46e37219b56c8a1d`, P2 `084d684004109f4a`, P3 `46e37219b56c8a1d`, P4 `10bdf97506f16068`, X1 `8ff54068e24252cf`.
* Reproducibility: the report and the edition-4 files were produced in two independent processes and compared byte by byte (section 8).
* **The scenarios are synthetic: they show how the selector and the counting react to a set, not that any variant improves hypertrophy; a change in effective sets or cover is not demonstrated hypertrophy.** No value was chosen to make plans look better; the variant X1 is an experiment of a decision that belongs to the owner.

## 8. Tests and CI

* New: edition 4 reproducibility and content (zero proposed changes; both seated calf raises Weak; no sufficient foundation with the hold); evaluation V4 (deterministic, no unexplained plan, A moves nothing); a test of the definition document against the seed (the set of exercises that count `UpperBack` is the one the document lists, the shrugs and the Y-raise are the only exercises with that group alone, and the document says the definition is a proposal pending approval); the approval mechanics test now uses the frozen registry of version 5 because the rule proposes nothing in version 6.
* Frozen: `docs/muscle-evidence-registry/history/registry-v5/` (version 5 registry and its generated reports); versions 3 and 4 remain.
* Real coefficients: the seed and the engine code are not in the diff; the relations' legacy values equal the catalog's (existing validator).
* The results of the runs are in the pull request description and in the final report; a full suite was not claimed unless run.

## 9. Decisions that need the owner

1. **UpperBack:** approve option A (and say whether to start D), or choose B or C. Recommended: A.
2. **Seated calf raises:** keep 1.0 (edition 4), or weigh `Calves` by muscle, or split it, or adopt about 0.4 for the seated variants; the consequence of the last is in section 7 (37 plans, 0.85 effective sets per week). Recommended: keep 1.0 until `Calves` is decided as a group, and decide the group first.
3. **Extrapolation vocabulary:** adopt as documentation; add the optional field or not; retire the `extrapolation-held` helper line.
4. **Sources to obtain by hand** (no legal open copy found): Lanza 2024 (REF-0009: it underlies 43 evidence links of the pectoral, the triceps and the deltoid), Burke 2024, Bourne 2017, Kubo 2019, Chiu and Fry 2025.
5. The Romanian deadlift foundation (stiff-leg proxy), as in RESEARCH-V3.

## 10. Limits

Lanza 2024 was read as an abstract: tables, regional figures and effect sizes are missing. The upper-back evidence is EMG and anatomy from abstracts (one read in part); the whole-programme trapezius numbers come from a secondary dataset; there is no trial of rows, face pulls or Y-raises that measures a muscle of the group. The statement that none exists is limited to Europe PMC, OpenAlex, Semantic Scholar and the OSF dataset. The calf reasoning is one trial. The simulation is of the selector on synthetic scenarios.

## Reproduction

Env vars regenerate the files: `TRAZO_DECIMALPROPOSAL4_WRITE=1`, `TRAZO_PROPOSALEVAL4_WRITE=1`, `TRAZO_F122_WRITE_REPORT=1`, `TRAZO_F123_WRITE=1`, `TRAZO_F126_WRITE=1`; the `_OUT` variants write to another path to compare two processes. `dotnet test --filter "FullyQualifiedName~EvidenceRegistry|FullyQualifiedName~DecimalContributions"` checks every file against a fresh run.
