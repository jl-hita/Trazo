# Relative hypertrophic stimulus: what a percentage means and how it is assigned

Status: **research and documentation, nothing approved.** This document defines a way to read the muscle contributions of the decimal proposal (edition 7, registry version 9) as percentages of relative stimulus. It changes no coefficient, no priority and no engine rule, and it is not read by the engine. The percentages it describes are the contributions of the proposal multiplied by 100; they are not a second scale. The estimates are in [HYPERTROPHIC-EXERCISE-PRIORITIES.md](HYPERTROPHIC-EXERCISE-PRIORITIES.md) and [proposal/STIMULUS-ESTIMATES-V1.json](proposal/STIMULUS-ESTIMATES-V1.json); their evaluation is in [HYPERTROPHIC-STIMULUS-EVALUATION.md](HYPERTROPHIC-STIMULUS-EVALUATION.md).

## 1. The question, and whether a percentage can answer it

The question to answer is: *if I want to develop this muscle, which exercises of the catalog should I consider first, and how much stimulus does each give it?*

A percentage can answer the second half if, and only if, it is defined against a reference and if the definition does not promise more than the evidence can carry. The definition below is the weakest one that still answers the question. A stronger one (a percentage of growth, or a percentage of a best exercise) was considered and rejected, for the reasons in section 6.

## 2. Definition

> **The relative stimulus of an exercise for a muscle is the stimulus that one working set of the exercise gives that muscle, expressed as a fraction of the stimulus that one working set of direct work for that same muscle gives it.**

* **Reference (100 %).** One *direct set*: a working set of an exercise in which the muscle is a prime mover, taken close to failure (roughly 0 to 3 repetitions in reserve), through a useful range of motion, with controlled technique and a load the muscle can be progressed with. The reference is a class of sets, not a single best exercise: the seated leg curl, the prone leg curl and the hip thrust are each direct work for the muscle they train.
* **The percentage is a share of a set, not a share of the growth.** It does not say that a set of the exercise makes the muscle grow by that percentage, and two exercises with the same percentage do not produce the same adaptation. It says how much of one direct set the set of this exercise is worth *for this muscle*.
* **It is the number the engine already uses.** The weekly volume of a muscle is the sum, over the sets of the plan, of the sets of each exercise times its contribution to that muscle. A percentage of 50 means a set counts as half an effective set for the muscle. This is the only operational meaning of the percentage: it is how a set is counted toward the weekly volume.
* **Percentages of one exercise do not add up.** The stimulus an exercise gives one muscle is not taken from the stimulus it gives another. A set of a squat can be 100 % of a direct set for the quadriceps and also 100 % for the gluteus; the percentages are not shares of a total.

### 2.1. What the levels mean

| Level | Meaning | Typical case | Counting |
|---|---|---|---|
| 100 % | The muscle is a prime mover and the set is worth a full direct set for it | The curl for the elbow flexors; the leg extension for the quadriceps | One effective set |
| 70 % | The muscle is loaded hard but a part of the set's stimulus goes to what limits the exercise, or the exercise is a variant of direct work that gives the muscle somewhat less | A wide variant of a press for the chest triceps share; a close variant of direct work | About two thirds of an effective set |
| 50 % | The muscle works through a large part of the movement but is not the prime mover, or shares the load with a muscle that is | Elbow flexors in a row (one trial found about half of a curl); the triceps in a press | Half an effective set |
| 30 % | A real but smaller participation: the muscle contributes and is loaded, and other muscles limit the set | Posterior deltoid in a horizontal pull; the hamstrings in a squat | A third of an effective set |
| 10 % | A minor participation: the muscle is involved but loaded little | A stabiliser | A tenth of an effective set |
| 0 % | No stimulus is attributed. It means *none assigned*, not *demonstrated to be none* | A muscle the exercise does not use | No credit |

The five levels in the table are anchor points for reading the scale; the in-between values (60, 80, 90, 40, 20) are used when the evidence or the anatomy puts the exercise between two anchors. The wording of each level states a participation; a value in the table is **not** derived from the anchor wording, it is assigned by the procedure in section 5 and only described by the wording.

### 2.2. Percentage of stimulus against percentage of growth

* A stimulus percentage compares *sets*. A growth percentage compares *outcomes* (thickness or volume after weeks of training) and depends on the person, the volume, the training age, the measurement and the muscle.
* A paired trial that gives the growth of one exercise as a fraction of the growth of another (one trial found +5.2 % for a row and +11.1 % for a curl, a ratio of 0.47) is an **observation of one design**. It informs the band of the percentage; it is not the percentage. The trial's population, sets, proximity to failure, duration, measure and muscle region all differ from the use of the number.

### 2.3. Execution assumed

The percentage is for a set executed as the exercise is intended: a full or useful range, controlled tempo, a stable position, and a load near the muscle's limit. A person can degrade this and the realised stimulus falls below the percentage; the percentage does not follow the person.

| Factor | Effect on the realised stimulus | Where it is modelled |
|---|---|---|
| Proximity to failure | A set far from failure gives less stimulus for any muscle | Not in the percentage; it is the prescription (reps in reserve) |
| Range of motion | A truncated range loads the muscle at fewer lengths; the effect depends on the muscle and the exercise | The percentage assumes a useful range; the length effect is the intrinsic potential (dimension B) |
| Technique and momentum | Momentum moves load away from the muscle | Not in the percentage; a technique variant is another exercise (for example the push press) |
| Stability | An unstable exercise can limit the load the muscle reaches | The intrinsic potential (dimension B) and the person's tolerance |
| Load | The load the muscle can be progressed with decides whether the exercise can be overloaded | The intrinsic potential (dimension B) |

## 3. Scale and precision

* The proposal uses eleven values, 0.0 to 1.0 in steps of 0.1. The percentage is the same value times 100: 0, 10, 20, ... 100. **No intermediate decimal and no extra precision is introduced.**
* The steps are coarser than the evidence in most relations. The percentage is a *label of a band*, not a measurement: a value of 50 means "about half, not clearly different from 40 or 60". A change of one step is only justified when the evidence excludes the inherited value (the F12.3 rule).
* Every estimate carries, besides the value:
  * the **plausible interval** the F12.3 rule gives the relation (from the class of participation and the evidence), shown as `low-high %`. It is a range of values that the evidence cannot tell apart, not a confidence interval of an estimate;
  * the **foundation** (Solid, Reasonable, Weak, Insufficient) and the **confidence** derived from it (High, Medium, Low, Very low);
  * the **support**: *Supported* when the foundation is Solid or Reasonable (a traceable link to a source graded Moderate or High), *Provisional* when the value is the inherited working value and the evidence does not demonstrate it;
  * the **evidence** (the sources linked to the relation, with a mark for the ones read as abstract only) and the **conditions** (population and design of the sources, in the registry).
* A provisional estimate is a working value with a wide interval. It is shown so that the table is complete and useful; it is not offered as a finding, and **the absence of direct evidence does not lower it**.

## 4. The four dimensions that are kept apart

| Dimension | Question | Where it lives | Changes with |
|---|---|---|---|
| A. Relative contribution | How much of a direct set is a set of this exercise worth for this muscle? | The decimal proposal (the percentage) | Anatomy, mechanics, hypertrophy trials of the exercise or its neighbours |
| B. Intrinsic hypertrophic potential | How effective is this exercise at growing this muscle, set for set, once the muscle is loaded? | The priority tier of the candidate set (High, Medium, Low, NotEvaluated) | Muscle length at which the muscle is loaded, resistance profile, loadability, stability; trials that compare exercises |
| C. Usefulness inside a programme | What does this exercise do for *this* plan: the fatigue it costs, the time, the muscles it already covers? | The generator, at planning time | The plan, the person, the week |
| D. Selection preferences and constraints | Is the exercise eligible and preferred for this person (equipment, limitations, tolerance, continuity, variety)? | The selection rule and its hard constraints | The person and the history |

**No global score mixes the four.** A score would hide which of the four moved, and each dimension is justified by different evidence: a stimulus percentage is justified by participation, a priority by length and loadability, a programme by a context and a preference by a person. A high contribution can sit with a Medium priority (the standing calf raise at 100 % and the seated calf raise at 100 % with different tiers), a moderate contribution can sit across many muscles (a row at 50 % for the elbow flexors and 100 % for the upper back), and a low-contribution muscle can still be a necessary secondary. The tables in the priorities document therefore show the percentage and the tier in two columns and a *role* made from the two by a fixed, visible reading; the role is not a score and is not used by anything.

## 5. How a percentage is assigned

1. **Inherit.** Every relation starts from the value the catalog has (the legacy value). The proposal changes a value only where the F12.3 rule allows it: the foundation is Solid or Reasonable, the link is traceable to a source graded Moderate or High, and the inherited value lies outside the plausible interval of the evidence. Otherwise the value is *kept*, and says so.
2. **Class of participation.** The relation is a Principal (bands 70 to 100), a Relevant synergist (50 to 60), a Marginal (10 to 40) or Unknown participant. Surface EMG alone never declares a Principal; EMG shows that the muscle is excited, not that it grows.
3. **Evidence by type.** Hypertrophy trials (direct or in a near exercise) can place the percentage in a band. EMG, biomechanics and anatomy can support *participation* and the class; they never become a percentage of hypertrophy. A trial of a whole programme is **not attributed** to one exercise of it.
4. **Extrapolation.** The distance between the studied exercise and the exercise estimated is named (E1 same exercise; E2 another variant; E3 same joint configuration with another implement; E4 same muscle with another mechanical function; E5 another exercise for the same muscle). The category is a label of distance; it is not a weight and not a level of evidence.
5. **Intervals and no invented precision.** If the evidence does not discriminate one step from its neighbour, the inherited value is kept with its interval.
6. **NotEvaluated and provisional.** If there is no basis for a value, the estimate is the inherited working value flagged Provisional, or the priority is NotEvaluated; a number is not made up to complete a table.

### Worked examples (the sixth round)

| Relation | Evidence | Value and why |
|---|---|---|
| Elbow flexors in the one-arm dumbbell row | Mannarino 2021: row +5.2 %, curl +11.1 % elbow flexor thickness, same arm, equal sets to failure, 10 untrained men (abstract) | **50 %** (interval 30 to 70). The ratio 0.47 sits in the band of 50; it does not support 60 or 70, and it is one small trial. |
| Elbow flexors in the lat pulldown | Gentil 2015: pulldown +6.1 %, curl +5.8 %, 29 untrained men (parallel groups) | **50 %** kept (interval 30 to 90). The result is compatible with 50 and with much more; the interval is wide on the upper side and a future review should look there first. |
| Hamstrings in the sliding leg curl | Maeo 2021 trained machine curls (seated +14 %, prone +9 %); none trained a sliding curl | **100 %** kept, Provisional. The difference between the seated and prone curl is a difference in *intrinsic potential* (dimension B), not in how much of a hamstring set the exercise is; the 80 % of the 2026-12-20 reference has no measure behind it. |
| Gluteus in the Romanian deadlift | EMG, biomechanics; a programme with a stiff-leg deadlift grew the gluteus +6 % but cannot be attributed to it | **100 %** kept as an inference of *participation*, with the interval 80 to 100 and the note that the magnitude is not measured. |
| Calves in the knee-extended raises | Kinoshita 2023 and two leg-press calf-raise trials | **100 %** kept (Supported for the machine and leg-press raises, E3 for the barbell, Smith and one-leg raises). The growth ratio of the trial is not used as a coefficient. |

## 6. What was considered and rejected

* **A percentage of growth.** Not defensible: no trial measures the growth of one muscle from one set of each exercise in a comparable way, and growth depends on the person and the volume.
* **A percentage of the best exercise** (the best exercise for the muscle is 100 %, every other is a fraction). It would mix dimension A with dimension B: a prone leg curl would be about 65 % because it grew less than the seated curl, although the hamstrings are its prime mover. It would also move every value when a better exercise is found, and it needs a ranking the evidence cannot give.
* **A single index** of contribution, priority and programme fit. See section 4.
* **More precision** (decimals, 5-point steps). The evidence does not support it.

## 7. Limits

* **The catalogue only uses two values today.** Every relation in the current set is 0.5 or 1.0 (274 relations above zero: 205 at 100 % and 69 at 50 %). The finer levels of the scale (70, 30, 10 and the in-between ones) are defined so that a future, evidenced change can use them; none is used or proposed here, and none is approved.
* The evidence is mostly in untrained young adults, over 8 to 12 weeks, measured by ultrasound thickness or MRI volume of one muscle or region; it is a thin base for a trained person, a long block, or a muscle region.
* Many relations are inherited and provisional. The table says so row by row.
* A percentage is a property of an exercise and a muscle, not of a person. Fatigue, technique and proximity to failure make the realised stimulus differ.
* The model has one group per muscle region it knows (for example Deltoids and UpperBack); a head or a region has no estimate of its own.
* Whether a percentage (or an interval and confidence) should be stored by the engine, or served by the API, is a schema and contract question. It is **not implemented here**; it would need an optional per-relation interval and confidence field in the contribution set, a validator and a migration, and an owner decision.

## 8. Update of the seventh round

* The **role** shown next to an estimate is a function of the intrinsic priority tier alone (High = Priority, Medium = Alternative, Low = Lower priority, NotEvaluated, no cell = Not graded). It never reads the percentage; version 1 of the classification did, and version 2 ([HYPERTROPHIC-EXERCISE-PRIORITIES-V2.md](HYPERTROPHIC-EXERCISE-PRIORITIES-V2.md)) corrects it. A test checks that the same percentage carries every role.
* The interval shown is a **judgement range** (the band the F12.3 rule gives the class, widened to what the evidence cannot tell apart), never a statistical interval; no relation has an empirical one.
* A zero in the catalogue means *none assigned*. Version 2 tells apart: no contribution (reasoned), not evaluated, marginal participation indicated by the registry but none assigned, exercise not evaluated, registry relation without a catalogue value, and relation not included.
* Why the catalogue uses two values, and where a finer scale could be informative: [research/SCALE-DIAGNOSTIC.md](research/SCALE-DIAGNOSTIC.md).

## 9. Update of the eighth round

* The percentage is read as an **equivalent-set weight** against a reference family of the muscle, never as a percentage of growth; the definition, the reference, the comparability rules and the interval vocabulary are in [HYPERTROPHIC-CALIBRATION-FRAMEWORK.md](HYPERTROPHIC-CALIBRATION-FRAMEWORK.md); the eleven values in [HYPERTROPHIC-COEFFICIENT-RUBRIC.md](HYPERTROPHIC-COEFFICIENT-RUBRIC.md); the priority audit in [HYPERTROPHIC-PRIORITY-AUDIT.md](HYPERTROPHIC-PRIORITY-AUDIT.md).
* The **calibration state** A to E is an auxiliary classification of every positive relation (2, 99, 51, 38 and 83 relations) independent of the class, the inference category, the foundation and the priority tier.
* A zero in the catalogue means *none assigned*; the representation of *participation present, magnitude not estimated* is a proposal that needs a schema change.
