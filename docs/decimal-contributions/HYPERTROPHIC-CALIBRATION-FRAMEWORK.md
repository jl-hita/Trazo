# Calibration framework for the relative hypertrophic stimulus of an exercise

Status: **research and method, nothing approved.** Registry version 10, proposal edition 8; no coefficient, schema, engine rule, API or Android screen changes. The numbers quoted come from the generated files [research/AUDIT-TABLES.md](research/AUDIT-TABLES.md) and [proposal/CALIBRATION-AUDIT.json](proposal/CALIBRATION-AUDIT.json). Companion documents: [HYPERTROPHIC-COEFFICIENT-RUBRIC.md](HYPERTROPHIC-COEFFICIENT-RUBRIC.md), [HYPERTROPHIC-PRIORITY-AUDIT.md](HYPERTROPHIC-PRIORITY-AUDIT.md), [HYPERTROPHIC-STIMULUS-METHODOLOGY.md](HYPERTROPHIC-STIMULUS-METHODOLOGY.md), [research/RESEARCH-V9.md](research/RESEARCH-V9.md).

## 1. Where the model really stands

The infrastructure admits a contribution from 0.0 to 1.0 per (exercise, muscle). The audit of the 273 positive relations of the active catalogue with the **calibration state**, an auxiliary classification independent of the class of participation, the inference categories, the foundation and the priority tier:

| State | Meaning | Relations |
|---|---|---:|
| A | Quantitatively supported: the exercise itself was measured against a comparator and a ratio exists (imprecise) | 2 |
| B | Relative estimate reasoned from evidence of sufficient foundation, without calibration against a direct reference | 99 |
| C | Participation shown by indirect evidence or another dimension; hypertrophic magnitude uncertain | 51 |
| D | Inherited provisional value, reasoned from anatomy or from sources not graded for the relation | 38 |
| E | Not evaluable: no evidence located | 83 |

The figures of the seventh-round report are confirmed against the registry: **101 relations with a sufficient foundation** (2 + 99 = A and B; 9 Solid, 92 Reasonable), **172 provisional** (51 + 38 + 83), **204 relations at 1.0 and 69 at 0.5**, the 0.5 of every one of them being a secondary role of the catalogue. The two state-A relations are the single-arm dumbbell row and the lat pulldown for the elbow flexors (Mannarino 2021, one-arm row against curl; Gentil 2015, pulldown against curl); even they are imprecise: the ranges do not separate tenths.

Where the uncertainty concentrates (relations without a calibrated estimate, states C, D and E, as a share of the group's relations):

* **Lats: 26 of 26 are state E.** The dorsal is the most uncertain large group: no relation has evidence located, although the pulldown and the row are its reference exercises. The pulldown growth measured in Gentil 2015 is the elbow flexors', not the lats'.
* **Upper back: 26 of 26** (7 C, 4 D, 15 E). Abdominals 13 of 13, obliques, erectors, abductors, hip flexors, tibialis anterior, rotator cuff and forearms: all provisional, 29 relations in groups with 1 to 13 relations each.
* **Deltoids 78 %, triceps 62 %, hamstrings 61 %, glutes 47 %, quadriceps 45 %**.
* The best-calibrated groups: **adductors** (13 of 14 B), **chest** (12 of 18 B), **biceps** (18 of 31 B and the two A), **calves** (5 of 8 B).

**Coherence of the ranges.** For 14 provisional relations the inherited value (100 %) lies **above** the judgement range of its class: nine core relations (plank, side plank, dead bug, leg and knee raises, Pallof press for the abdominals and obliques), the face pull and the band pull-apart for the deltoids, the two seated calf raises (range 50 to 90 %) and the sumo deadlift for the adductors (range 20 to 80 %); the list is in [research/AUDIT-TABLES.md](research/AUDIT-TABLES.md). The rule moves a value only when the foundation is sufficient, and none of the 14 has it, so none moves; they are the clearest case of a value that the registry says is probably overstated and cannot yet correct.

## 2. What a percentage can mean

The methodology so far read the percentage as *the stimulus one set of the exercise gives the muscle relative to one set of direct work for that muscle*. The nine questions of the brief, answered one by one:

| # | Question | Answer |
|---|---|---|
| 1 | Does it make sense that a set of an exercise gives a share of a direct set? | As a **counting convention** yes; as a measured physiological quantity it has no direct support. The meta-regression the field uses codes indirect sets as 1, 0.5 or 0 *by convention* and found the 0.5 scheme fitted hypertrophy best (Pelland, REF-0001, partial text); nobody fitted the 0.5, and no sensitivity analysis over other weights turned up in the search of this round |
| 2 | Can the equivalence be estimated from longitudinal studies? | Only as a **ratio of growth** between two exercises in the same muscle with the same sets, which is a ratio of outcomes and not of stimuli; it holds in the dose range of the trial |
| 3 | Which designs compare exercises? | Within-participant (one leg or arm each, or contralateral) with the muscle measured by MRI or ultrasound; between-group trials only when groups are large. Two relations in the registry have a ratio at all (state A) |
| 4 | What goes wrong when studies are compared? | Different populations, loads, volumes, failure, ranges, measurement sites and tools; between-study ratios inherit all of that. Comparing the biceps growth of a row trial (Mannarino, within-participant, 0.47) with the one of a pulldown trial (Gentil, between groups, 1.05) is not a comparison of exercises |
| 5 | How do proximity to failure, range, muscle length and resistance act? | They change the stimulus of the *same* exercise as much as the exercise does; a coefficient is therefore conditional on a standard way of doing the set (near failure, full controlled range, the usual load), which the future rubric names |
| 6 | Does the equivalence vary between people? | Very probably: responses to the same training vary by an amount larger than the differences between most exercises in the trials; a coefficient is an average of an unknown distribution |
| 7 | Can the coefficient and growth be non-linear? | Yes: dose-response of volume is curved with diminishing returns, and the same relative weight does not give proportional growth at 4 and at 20 sets; the fractional-counting model of the meta-regression is a convention within a range of weekly sets |
| 8 | Participation, stimulus, measured growth? | Three different things. **Participation**: the muscle is loaded in the movement (EMG, mechanics, anatomy). **Stimulus**: the share of the set's mechanical tension that reaches the muscle at a level that drives growth (never observed). **Measured growth**: the outcome of a trial. The registry records evidence on the three; the coefficient belongs to the second and is estimated from the first and the third |
| 9 | Can percentages be compared between exercises without direct comparison studies? | Only as an ordering within the class and the reference, at the resolution of the range; see section 4 |

### 2.1 Definition adopted

> **Equivalent-set weight.** For an exercise *e* and a muscle group *m*, the weight *c(e, m)* in [0, 1] is TRAZO's operational estimate of how much one hard set of *e*, taken close to failure through a full controlled range with a usual load, should count toward the weekly set total of *m* when the total is expressed in sets of the reference family of *m* (section 3). It is a counting convention calibrated against growth ratios where they exist, with a plausible range and a stated foundation.

It is **not**: a percentage of muscle growth; a measured ratio of stimuli; additive in a physiological sense (the weekly effective sets, the sum of weight times sets, is an *index of operational volume* for planning and comparison, not a prediction of hypertrophy); comparable between muscles.

Practical reading: **a 50 % in TRAZO is a weight of 0.5**: the planner counts a set of that exercise as half a set of the muscle's reference work, because the best reading of the evidence is that its stimulus for that muscle is of that order and clearly smaller than the reference. It does not mean the muscle will grow half as much, and the range around it (30 to 70 % for a supported relation) is the honest resolution.

Where the current wording says "percentage of the stimulus of a direct set", read it as above. The term *percentage of muscle growth* must not be used.

## 3. What 100 % is

There is **no universal reference set**. The reference is defined **per muscle group** as a *reference family*: the exercises that load the muscle as the intended prime mover and whose set ends because that muscle approaches failure. A relation at 1.0 means "counts as a set of the family", which is not the same as "equal to the best exercise".

| Group | Reference family (proposal) | Why |
|---|---|---|
| Biceps | Curls (standing or incline, barbell or dumbbell, cable) | The comparator of both quantified trials is the curl |
| Triceps | Overhead and pushdown extensions | Single-joint, the comparators of the trials (Maeo 2023) |
| Chest | Horizontal and incline presses and flies | No isolation separable from the press; the family is the primary-mover family |
| Lats | Vertical and horizontal pulls | No trial isolates the lats; the pulldown and the row are the family |
| Deltoids | Per portion: lateral raise (lateral), press (anterior), reverse fly or face pull (posterior) | The portions behave as different muscles; **the references are not summed** |
| Quadriceps | Squat, leg press, leg extension | Kinoshita 2026 compared them directly |
| Hamstrings | Per head: leg curls for the knee-flexor heads, hip hinges for the hip-extensor heads | Head-specific responses are documented (REF-0042 and the hamstring sheets) |
| Glutes | Squat, hip thrust, lunge family | Plotkin 2023 |
| Calves | Standing and seated raises (gastrocnemius and soleus separately) | Seated reference by owner decision |
| Upper back, adductors, abdominals, minor groups | **Not defined**: no trial isolates them; the family is assumed, with the largest uncertainty | State E or D |

Multi-portion muscles: where the portions behave differently (deltoids, hamstring heads, glutes, upper back, adductors) a coefficient refers to a portion of the group and the group's total is a convention, not a measurement. A contribution to the upper back is never a statement that every structure of it receives the same stimulus.

## 4. What can be compared

| Comparison | Valid? | Condition |
|---|---|---|
| Two exercises, same muscle, same reference family | **Yes, as an ordering** | Only when the difference of the central values exceeds both ranges; below that the order is not informative |
| Two variants of the same pattern (dumbbell, barbell, machine) | Yes, **as equal unless a trial says otherwise** | Equal values are the honest default; a difference needs a within-participant trial |
| Two exercises of different families, same muscle | **Weakly** | Valid only through the shared reference; never stronger than the weakest relation |
| Two muscles of the same exercise | **No** as stimuli | Bench press 100 % chest and 50 % triceps means the planner counts a set as one chest set and half a triceps set; it is not a statement that the chest grows twice as much |
| Two different muscle groups | **No** | The 100 % of each group refers to a different reference |
| Effective weekly sets across groups | **No** | The index is per group |

## 5. Calibrating the scale

The rubric of the eleven values and the criteria that separate neighbouring tenths are in [HYPERTROPHIC-COEFFICIENT-RUBRIC.md](HYPERTROPHIC-COEFFICIENT-RUBRIC.md). The result that matters here: with the designs the literature offers, the evidence resolves differences of **about 0.25 or more**, not 0.1. In practice the scale is justified at **five levels** (0, about 0.25, 0.5, about 0.75, 1.0) with the tenths between them as storage resolution only; the audit finds, besides the 0 of the reasoned absence of participation, **two values justified today: 0.5 (69 relations, 33 of them supported) and 1.0 (204, 68 supported)** as representatives of a *relevant synergist* and of a *prime mover*; no other tenth has a calibration (states A and B support the level, not the tenth).

## 6. Intervals and confidence

| Kind | What it is | Where it exists today |
|---|---|---|
| Statistical interval | A confidence or credible interval of the ratio computed from the data | **None** in the registry; the one reconstruction made (the pulldown, 0.3 to no upper limit) used an assumed within-participant correlation and is a judgement |
| Observed range | The spread of the results of the studies that measured it | Rows and pulldown (state A); a range of two or three studies, not an interval |
| Extrapolation range | How far a result is carried to an exercise that was not tested (E1 to E5 vocabulary) | The registry's flags; documentary |
| Judgement range | The band the F12.3 rule gives the class of participation, widened to what the evidence cannot tell apart | All 273 relations; it is the only one shown |

Rules: a judgement range is never called a confidence interval; **no interval is shown for the relations without evidence** (states D and E carry none, not a wide one); a central value is shown with **the resolution the evidence supports** (±0.25 when only the level is supported). A future screen (no Android or API change in this delivery) would read, for example: *Row, biceps: about 50 % of a curl set · judgement range 30 to 70 % · low confidence · reasoned (state B)*, or *Y-raise, upper back: not estimated · no evidence located (state E)*; never *47.3 %*, never a bar without its range, and never a zero for what is not known.

## 7. Contribution, class of participation, calibration state, priority

Four separate things stay separate and each has its own evidence and test:

* **Class of participation** (Principal, Relevant synergist, Marginal, Not involved, Unknown): what the muscle does in the exercise.
* **Contribution** (the weight): how much a set counts.
* **Calibration state** (A to E): how far the weight has been calibrated.
* **Priority tier** (High, Medium, Low, Not evaluated): the intrinsic hypertrophic potential of the exercise for the muscle, from a rule set that does not read the contribution. Findings and tests in [HYPERTROPHIC-PRIORITY-AUDIT.md](HYPERTROPHIC-PRIORITY-AUDIT.md).

No class is translated into a number, no number into a tier, and EMG is never converted into a coefficient.

## 8. Integrated proposal

| # | Question | Proposal |
|---|---|---|
| 1 | What does each coefficient mean? | The equivalent-set weight of section 2.1 against the reference family of section 3, at the resolution of the level |
| 2 | How is it assigned? | By the rubric: participation, whether the muscle ends the set, and evidence of growth relative to the reference; a tenth only when a ratio with an interval narrower than the step exists |
| 3 | Which evidence separates tenths? | A within-participant ratio whose standard error is below half a tenth; at 10 to 30 participants the standard error is 0.08 to 0.13, which separates levels and not tenths (rubric, section 3) |
| 4 | How is uncertainty shown? | Central value, judgement range, confidence, foundation, calibration state; no interval when nothing supports it |
| 5 | How is independence from priority kept? | Four dimensions, separate records and tests (section 7) |
| 6 | How is the effective volume read? | An index of operational volume per group, in sets of the reference family; targets of weekly volume are expressed in that unit, and **changing a coefficient without reviewing the targets double-counts** |
| 7 | How are decisions versioned? | Registry version and proposal edition with hashes, historical copies kept, decision log; no value moves without a registered decision |
| 8 | How are estimates reviewed? | At every research round and when a source with a ratio, a change of state, or a new family appears; a value moves only when the evidence excludes the inherited one |

Does the current model need ...?

* **A. A more precise documentary rubric:** yes (this delivery).
* **B. A separation between participation and magnitude:** **yes, and it is the most important finding.** The 42 relations of marginal participation with none assigned show that a number cannot say *participates, magnitude unknown*; the zero says something else, and assigning any tenth changes 118 to 120 of the 134 plans (research/DELTOIDS-UPPERBACK-REVIEW.md). The engine needs a value for "not estimated" distinct from 0.
* **C. A reference by muscle group:** yes, as documented in section 3; a schema field naming the family is the follow-up.
* **D. Persisted intervals in the registry:** yes: lower, upper, kind of interval, calibration state and resolution per relation; today they are derived by rule at every generation.
* **E. Other:** declare a **resolution** per relation (0.5, 0.25 or 0.1) instead of implying a tenth everywhere.

The eleven-value scale is therefore **adequate as a storage format, not as a statement of knowledge**. What it cannot represent honestly today is the absence of an estimate and the width of the evidence; the proposal is to keep the decimals for compatibility and add what is missing. This requires schema, engine and display changes that are **documented but not implemented here**.

## 9. What changed in this delivery

Nothing numeric: the 134-scenario evaluation of edition 8 stands, and the new what-ifs (EVALUATION-V9) are experiments. The reason is the same as before: no relation has evidence that excludes its inherited value by a tenth. What this delivery adds is the audit, the definitions, the rubric, the findings on the marginal relations, the adductors and the priority classification, and tests that keep the four dimensions apart.
