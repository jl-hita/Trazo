# Extrapolating a result from one exercise or apparatus to another

Status: **the concept and the development of the vocabulary were approved by the owner on 2026-12-25 (fourth round).** This document is documentation. No rule, threshold or eligibility criterion of F12.3 changed, no engine rule was added, and no data was migrated.

## 1. The three dimensions (approved)

| Dimension | Question | How it is established | What it can and cannot say |
|---|---|---|---|
| 1. Functional equivalence | Does the exercise ask the same joint action of the same muscles? | Anatomy and mechanics: joint positions, line of load, muscle length at the loaded range | Says the exercise **can** train the muscle; does not say how well, or how the stimulus compares |
| 2. Mechanical similarity | Are the external moment, the range, the resistance profile and the stability demand comparable? | Biomechanics; EMG of both exercises in one study when it exists | Says the **stimulus** of the two exercises may be alike; does not say the growth is |
| 3. Demonstrated hypertrophic equivalence | Does the exercise produce the same growth per set? | **Only** a study that measures the growth of both, or of the same exercise on both implements | The only dimension that lets a result be carried over as a finding about the response |

The three are independent. The first does not demonstrate the second; neither of the first two demonstrates the third. A result borrowed through dimensions 1 and 2 is a hypothesis about the new exercise.

## 2. Link categories (approved as vocabulary)

A category describes **how far an `Indirect` link is from the exercise the source studied**. It is a label of the distance between two exercises. It is not a level of evidence, it is not a coefficient and it does not decide the class of participation.

| Category | Definition | Dimensions it typically rests on |
|---|---|---|
| E1. Same exercise, same implement | The source trained exactly this exercise. This is `Direct`, not a category of `Indirect` | 3 (measured) |
| E2. Same pattern, another variant | Same pattern and muscles; another grip, angle, tempo, range or technique | 1; 2 only partly |
| E3. Same joint configuration, another implement | The same joint positions and load line; the implement, the support or the stability demand differ | 1 and 2 |
| E4. Same muscle, another mechanical function | The muscle is trained but the lengthened position, the range or the resistance profile differ | 1 |
| E5. Indirect between exercises | The result is borrowed from a different exercise that trains the same muscle | 1 |

### Rules of use

1. A category is **not an evidence level**: `Direct` and `Indirect` and the dimension of the link (hypertrophy, EMG, biomechanics, context, anatomy) remain the fields of evidence and are not replaced.
2. A category is **not a coefficient** and has no numerical weight: "E3" never means "0.9 of the original".
3. A category **does not set the class of participation**: classes follow F12.3's inputs, not the distance between exercises.
4. A category **does not change F12.3**: eligibility needs a Solid or Reasonable foundation, a source graded Moderate or High, a value inside the band of the class.
5. A category **does not imply hypertrophic equivalence**: E2 to E5 are mechanical or functional similarity; only dimension 3 is equivalence of growth.
6. The same trial counts once however many exercises it is extrapolated to, and however many papers report it.

## 3. Concrete examples from the registry (version 7)

| Relation | Source | Studied exercise | Category | Dimensions supported | What the link allows | What it does not allow |
|---|---|---|---|---|---|---|
| bench-press / Chest, Triceps, Deltoids | Lanza 2024 (abstract) | bench press | E1 (Direct) | 3 | Direction and order of the response of the chest, anterior deltoid and triceps to this exercise | Magnitudes (not read); the medial deltoid's growth |
| paused-bench-press / Chest | Lanza 2024 | bench press | E2 | 1, part of 2 | A hypothesis that the paused bench press trains the pectoral | A growth equivalent to the bench press |
| incline-bench-press / Chest | Lanza 2024 | bench press | E2 | 1 | The same | A claim about the upper pectoral |
| db-bench-press / Chest; smith-machine-bench-press / Chest | Lanza 2024 | bench press | E3 | 1, 2 | The stimulus may be alike (same joint configuration) | That dumbbells, a guided bar and a barbell are equivalent for growth |
| chest-press-machine / Chest | Lanza 2024 | bench press | E3 | 1 | Same | Same; a machine changes the resistance profile |
| seated-dumbbell-calf-raise / Calves | Kinoshita 2023 | seated machine calf raise | E3 | 1, 2 | The knee is flexed in both: the gastrocnemii are shortened | That the dumbbell exercise grows the triceps surae as the machine does; and the study measured a different response in each muscle |
| cable-fly, machine-chest-fly, pec-deck / Chest | Dell'Avanzi 2026 | dumbbell fly | E3 | 1; the resistance profile differs | A hypothesis of a chest stimulus | An equal result: machine and cable resistance profiles differ |
| overhead-tricep-extension; tricep-pushdown / Triceps | Maeo 2023 | cable elbow extension (overhead and neutral arm) | E3 for the cable overhead, E4 for free weights | 1 | The elbow extensors are trained | The same distribution between heads |
| lat-pulldown, pull-up, chin-ups, v-bar-lat-pulldown / Biceps | Gentil 2013 | lat pulldown | E4 (pull-ups and chin-ups: another resistance profile), E3 (V-bar) | 1 | The biceps works as an elbow flexor | An equal growth |
| romanian-deadlift, dumbbell-romanian-deadlift / Hamstrings | Morin 2025; Lazarczuk 2024 | stiff-leg deadlift, 45-degree hip extension | E4 | 1 | The hip-extensor action loads the hamstrings | That the lengthened position and the range are equivalent |
| seated-cable-row / UpperBack | Rønnestad 2007 | a whole-programme with five upper-body exercises | E5 and not attributable | 1 | Nothing about the row | Any share of the growth |

The categories above are a **reading proposed in this document**; they are not stored in the registry (see section 5).

## 4. Problems it solves and errors it could introduce

* Solves: the near neighbour (a dumbbell for a barbell) is told apart from the far one (another pattern or another muscle function). The second round needed a one-off flag (`extrapolation-held`) to say it; the vocabulary names it.
* Could introduce: reading a category as a quantity, or as permission to move a value, or as hypertrophic equivalence. The rules in section 2 forbid all three. A further risk is growth of the registry's text fields; the vocabulary is optional on 82 `Indirect` links.

## 5. Compatibility with the registry and the minimal documentary migration

* The registry already says `nature` (`Direct`, `Indirect`, `NotEvaluated`) and `design` in free text; the free text of the relations above already says "extrapolated from...".
* **Not done, not authorised:** adding a field to the schema or migrating data. If the owner later wants the registry to carry the category, the minimal change is an optional `extrapolation` field with the values E2 to E5, valid only on `Indirect` links, with a validator that rejects it elsewhere. The category never enters the eligibility rule.
* **Done now:** documentary integrity checks in the tests: every relation named in the example table exists in the registry as an `Indirect` link of the source named (and `bench-press` as `Direct`), so the examples cannot drift from the data.

## 6. Status of the `extrapolation-held` flag

The flag was a hold driven by the registry that the second round added to the test helper of the F12.3 rule (`Traceable`). The foundation of the two seated calf raises is now Weak, no relation with a sufficient foundation carries the flag, and edition 5 does not depend on it. It stays only so that edition 3 (registry version 5) is reproducible. It is not part of the vocabulary above.
