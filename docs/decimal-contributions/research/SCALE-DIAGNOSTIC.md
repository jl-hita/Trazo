# Why the catalogue uses only 0.5 and 1.0, and where a finer scale could really help

Status: research, nothing approved. Counts are of the 273 relations above zero of the active catalogue, read from [../proposal/STIMULUS-ESTIMATES-V2.json](../proposal/STIMULUS-ESTIMATES-V2.json) (registry version 10, edition 8); the sensitivity figures come from [../proposal/SENSITIVITY-V1.txt](../proposal/SENSITIVITY-V1.txt).

## 1. Why only two values

The catalogue sets **1.0 for every muscle an exercise lists as primary and 0.5 for every muscle it lists as secondary**, and nothing else: 204 relations at 100 % are all primary, 69 relations at 50 % are all secondary, with no exception (a test checks it). The pattern is that of a two-level role list, not of a measurement of each relation, and the evidence registry did not produce it; it inherits it. The finer values (0.7, 0.3, 0.1) exist in the F12.3 bands (Principal 0.7 to 1.0, relevant synergist 0.5 to 0.6, marginal 0.1 to 0.4) and no relation has had evidence strong enough to move to them.

## 2. What the evidence can distinguish

| Question | Relations | Reading |
|---|---:|---|
| Sufficient foundation (Solid or Reasonable) to keep the value | 101 (9 Solid, 92 Reasonable) | 68 at 100 %, 33 at 50 % |
| Inherited and provisional (Weak or Insufficient) | 172 | 136 at 100 %, 36 at 50 % |
| Evidence that could distinguish 0.5 from 0.6, 0.7 or 0.8 | 0 | No relation has a set-for-set ratio with a known dispersion. The two measured ratios (one-arm row against curl 0.47, pulldown against curl 1.05) have ranges of 0.3 or more |
| Only a broad category (a band of the rule) is defended | 101 | The supported relations are defended as "a prime mover" or "a relevant synergist", not as a tenth |
| No information to estimate a magnitude | 83 with no evidence located, 21 with sources not graded for the relation | The value is the inherited working value |

The judgement range of a supported relation is mostly 0.8 to 1.0 (57 of 101) or 0.3 to 0.7 (31 of 101); of the provisional ones 89 sit at 0.7 to 1.0. They are ranges of judgement, not statistical intervals.

## 3. Where intermediate decimals could be informative (and none is applied)

| Family | Relations | Why it is a candidate | Why no value moves |
|---|---:|---|---|
| Marginal participation with none assigned | 42 (34 deltoid, 8 upper back) | The registry's class says the muscle takes part (band 0.1 to 0.4) and the catalogue assigns 0: the anterior deltoid in presses, the posterior in rows, the upper back in vertical pulls | Foundation Weak; no trial gives a magnitude; the engine already applies a separate portion factor of 0.7 to the deltoid heads, which any value here would have to be reconciled with |
| Adductors in squats and leg presses | 11 | Direct longitudinal data: the adductors grow about as much as the quadriceps in the squat and leg press | There is no squat against direct adduction trial, so the ratio to a direct set is unknown; the upper side of the range deserves a trial |
| Pulldowns | 2 (and 6 pull-ups with E4 links) | The only direct ratio is 1.05 | Groups of 14 and 15; the range includes 0.5 |
| Elbow flexors in the rows | 16 | A within-subject ratio of 0.47 | One trial of ten untrained men, abstract only; it supports 0.5 |
| Triceps in presses | 22 (8 Reasonable) | Lanza 2024 shows the triceps grows with the bench press | The abstract gives no figures by muscle |

These are the places where one more trial would change the model most. They are listed so that the next search looks there, **not** to use more values for the sake of it.

## 4. Where the generator is sensitive to one tenth

The scan moves each relation with a sufficient foundation by one tenth, one at a time, on the 134 scenarios (135 variants). Of them 70 move no plan, 10 move one to four plans, 28 move five to fourteen, 12 move fifteen to twenty-nine and **15 move thirty or more**. The largest are `seated-dumbbell-lateral-raise` for the deltoids 1.0 to 0.9 (53 plans), `seated-cable-row` for the elbow flexors 0.5 to 0.4 (52), `dumbbell-romanian-deadlift` for the hamstrings 1.0 to 0.9 (51), `cable-fly` for the chest (48), `incline-bench-press` for the chest (44), and `barbell-row` for the elbow flexors (42). Every one has a Reasonable foundation and **none has evidence that could tell 0.9 from 1.0 or 0.4 from 0.5**: that combination (high sensitivity, no resolving evidence) is the argument for more trials, and the plan count is not an argument for any value.

By group, the relations that move the most plans are in the deltoids (53), biceps (52), hamstrings (51), chest (48) and triceps (41); the adductors, however large their accounting effect (see the evaluation), move no plan, because the generator does not choose exercises for them.

## 5. What a finer scale would need

An estimate of a tenth needs, per relation, a measure of the stimulus a set gives relative to direct work with its dispersion: a within-subject trial in the same participants, equal sets, the same proximity to failure. Without it the extra decimals would be an appearance of precision. What this round does instead is to make the use of the existing scale honest: every estimate carries its judgement range and its support, the zeros are told apart, and the places where a trial would change the model are named.
