# Engine scorecard

What "7 out of 10" means for the plan generator and for the adaptation, written **before** changing either of them (the
thresholds below were fixed first and the baseline measured on engine 0.17.0).

Score = `10 × criteria passed / criteria`. A **7** needs a score of at least 7.0 **and** every mandatory criterion (M).

Since engine 0.20.0 the generation half runs with every test run and the adaptation half in continuous integration, in a job of
its own; both fail the build on a regression (see "Floors"). Each criterion says what it rests on:

| Rests on | Meaning |
|---|---|
| Evidence | Research supports the direction (more weekly sets up to a point, heavy loads for strength). The figure is still a product choice |
| Heuristic | A product rule that seems sensible and has no direct support |
| Preference | A choice that could reasonably be set otherwise (balance proportions, filling the time, twice a week) |
| Internal | Consistency of the engine with its own data and limits |

A high score is **not** scientific validation.

These are product criteria, checked on generated plans and on simulated people. They say that the engine behaves as intended;
they do **not** show that people grow, get stronger, keep training or like the plans. That, and whether the questions are
answered honestly in real life, can only be established with testers. No figure here is a validated physiological threshold;
the volume, frequency, repetition and effort ranges follow the planning ranges already agreed for the engine and the public
guidance of Renaissance Periodization (2017–2018).

## Generation

Matrix: 3 goals × 3 levels × 2–6 training days × 45, 60 and 90 minutes × 5 equipment sets (full gym; barbell garage;
dumbbells, bench and pull-up bar; dumbbells and bench; bands and pull-up bar) × 2 seeds, on the real seed catalog. Each plan
is generated as a first block of four weeks, its deload and the following block of four weeks. "Gym cells" are the full gym and
the garage.

| | Criterion | Rests on | Passes when |
|---|---|---|---|
| G1 M | Integrity: material, exclusions, limitations, level, no exercise twice in a session, session within the time | Internal | 0 violations |
| G2 M | A plan comes out | Internal | ≥ 99 % of profiles with at least dumbbells, bench and bar; ≥ 90 % with the two smallest sets |
| G3 M | Blocks ramp: weekly sets never fall, mean reserve never rises, the deload has ≤ 70 % of the peak sets | Heuristic | every hypertrophy and strength block |
| G4 | Weekly dose (hypertrophy, intermediate and advanced, 3+ days, 60+ min, gym): chest, back, quadriceps, hamstrings, glutes, shoulders, biceps and triceps get 8–20 **effective** sets in the peak week | Evidence | ≥ 95 % of plan and muscle |
| G5 | Direct work, same plans: chest, back, quadriceps, hamstrings, shoulders, biceps, triceps and calves get ≥ 4 sets as a primary muscle | Heuristic | ≥ 90 % of plan and muscle |
| G6 | Frequency (hypertrophy, 60+ min, gym): those eight muscles are trained in ≥ 2 sessions of the week | Preference | ≥ 95 % of plan and muscle |
| G7 | Session dose: no muscle gets more than 12 effective sets in one session | Heuristic | ≥ 99 % of sessions |
| G8 M | Hypertrophy repetitions lie inside the allowed range of each exercise | Internal | every prescription |
| G9 | Continuity between the two training blocks (gym): ≥ 60 % of the compound lifts stay, and something changes | Heuristic | ≥ 90 % of plans |
| G10 | Proportions (gym and dumbbells with bar): pulling sets ≥ 0.8 × pushing sets, effective hamstring sets ≥ 0.5 × quadriceps sets | Preference | ≥ 95 % of plans |
| G11 | Time used (hypertrophy, ≤ 60 min, gym): a session fills ≥ 65 % of the time offered | Preference | ≥ 85 % of sessions |
| G12 | Strength (gym): the first exercise of every session is a compound lift of ≤ 6 repetitions and ≥ 3 sets, and it is the same in the next block | Evidence | ≥ 90 % of sessions |
| G13 | No muscle, primary or secondary, gets more than 20 effective sets in a week | Heuristic | ≥ 99 % of muscle-weeks |

Changes in 0.20.0: G4 counts effective sets and its upper bound is the allocator's own ceiling (it was 22). G8 asked every week
for a range topping at 10 or less, another at 15 or more and three different ones: variety for its own sake, with no reason
behind it; it now checks that the prescription respects the exercise. G13 is new. G10 stays but no longer justifies taking
sets away from a muscle under its target.

### Floors

A mandatory criterion must pass. Any other fails the build when it drops under its floor: what the engine reaches today with a
small margin (G4 97 %, G5 97 %, G6 96 %, G7 99 %, G9 97 %, G10 76 %, G11 71 %, G12 90 %, G13 98.5 %). A floor is raised when
the engine improves; lowering one needs the reason written here. In the adaptation half every criterion must pass.

### Decision of 29 December 2026: G10 and G11 are accepted descriptive metrics

The owner decided that both behaviours are acceptable and are **not defects and not pending optimisation work**:

* **G10 (proportions).** Hamstrings receiving less volume than the theoretical 0.5 x quadriceps, and pulling sets below 0.8 x pushing sets in some plans, are accepted by product decision. Volume is not forced to reach a ratio; no selection, distribution, coefficient or target is changed for it.
* **G11 (time used).** The time offered is a **limit**, not a target to use up. A session that ends earlier is correct. No exercise or set is added to fill the time.

How to read the numbers (engine 0.42.0: G10 88.6 %, G11 76.5 %, both unchanged and kept as descriptive measurements):

* They stay in the table and in the report so a change that moves them is visible; they are observations, not goals. They are not listed as failures or as open tasks anywhere.
* The score is `10 x criteria passed / criteria`, so "8.5 (11/13)" is one figure: 11 passed of 13 gives 8.46, shown as 8.5. They are not two measures. The two criteria that did not reach their target are exactly G10 and G11, so excluding them gives **10.0 (11/11)**: every other criterion passes, all mandatory ones included. The recomputation only removes two criteria; no threshold was changed.
* The floors (G10 76 %, G11 71 %) stay as regression alarms: they say that a change to the engine moved these measurements a lot, so someone looks at why. A drop under a floor is a prompt to look, not a target to restore.
* This decision does not authorise any change to coefficients, distribution rules or plan generation.

## Adaptation

Whole twelve-week plans lived through the API by simulated people whose strength the engine never sees
(`EngineSimulationTests`), four plan kinds × 2 seeds. The **gap** is the mean distance, at the end, between the load a person
lifts and the load at which they would reach the middle of the range with the reserve asked for. An exercise is **under** below
80 % of it and **over** above 120 %.

| | Criterion | Passes when |
|---|---|---|
| A1 M | Safety: no increase after pain, no jump over 10 % (or one step), no invalid advice, no failed request, no target far beyond reach | 0 findings |
| A2 M | Regular people (steady, noisy, stalled) | gap ≤ 10 %; under + over ≤ 5 % of exercises |
| A3 | Starting far too light (60 %) | gap ≤ 12 %; under ≤ 10 % |
| A4 | Starting too heavy (130 %) | gap ≤ 10 %; over ≤ 5 % |
| A5 | Never writing the reserve | gap ≤ 12 %; loads go up in every plan |
| A6 | Writing the reserve wrong (two or three too many, one too few) | over ≤ 5 %; sets under the range ≤ 8 %; gap ≤ 15 % |
| A7 | Novice gaining 2 % a week | gap ≤ 12 % |
| A8 | Volume follows the person: losing performance takes sets away; a low-reserve habit costs ≤ 2 per plan; "recovered, little work" about every muscle adds a set; "not recovered, too much" takes one | all four, in every plan |
| A9 | Irregular people (skipping sets, tiring, bad weeks, pain, ignoring the loads) | no findings; gap ≤ 15 % |
| A10 M | The app that no longer asks about recovery in the finish dialog keeps its protections: bad days told only through the muscle questions pause progression and can bring a deload, as the old session answer did | both seen, in every plan kind where the old answer brings them |

Not covered by any criterion, and so by no score: custom exercises, load steps per piece of equipment, carrying volume from
one block to the next (calculated in shadow only), and everything that needs real people.

## Results (2026-11-28)

| | Engine 0.17.0 (before) | Engine 0.19.0 |
|---|---|---|
| Generation | **3.3** (4/12), mandatory G2 fails | **8.3** (10/12), all mandatory pass |
| Adaptation | **7.0** (7/10), mandatory A10 fails | **9.0** (9/10), all mandatory pass |

How to read them:

- The adaptation criteria proved lenient: the engine before already passed 7 of them. A first version of the A10 check was also
  looser than its text (it did not ask for the deloads) and scored the baseline 8.0; the figures here use the check as written.
- With five days the baseline was measured asking for push, pull and legs and the result asking for the hybrid week, which is
  what the app sends in each case: part of G6 comes from that change in the app.
- Baseline of generation measured first without asking for any split with five or six days gave 5.0; that was a mistake of the
  measurement (the app never does that) and is not used.
- Still failing: **G10** (89 %, needs 95: two-day strength plans keep the main lift's dose over the quadriceps/hamstrings
  balance), **G11** (68 % of sessions use 65 % of the time, needs 85: short beginner sessions reach their volume early) and
  **A5** (without the reserve written, four of eight twelve-week plans see no load increase, as the gap stays at 8 %; before the
  generator change it was none).
- Worse than before: with calibration, someone having bad weeks falls under the range in more sets (about 13 % to 16 %).

## Results of engine 0.20.0 (2026-11-28)

The count changed (a secondary muscle used to count a whole set), so these figures are not comparable one to one with 0.19.0.

| | Engine 0.19.0 (its own criteria) | Engine 0.20.0 |
|---|---|---|
| Generation | 8.3 (10/12), all mandatory pass | **8.5** (11/13), all mandatory pass |
| Adaptation | 9.0 (9/10), all mandatory pass | **9.0** (9/10), all mandatory pass |

- Still failing: **G10** (78.5 %: the proportions no longer remove sets from muscles under their target, and presses stay above
  pulls in several beginner plans; it was 89 %), **G11** (74 %, it was 68 %) and **A5** (four of eight plans without the reserve
  see no load increase, as in 0.19.0).
- G4 100 %, G5 99.6 %, G12 90.6 %.

## Results of engine 0.21.0 (2026-11-29)

| | Engine 0.20.0 | Engine 0.21.0 |
|---|---|---|
| Generation | 8.5 (11/13), all mandatory pass | 8.5 (11/13), same figures |
| Adaptation | 9.0 (9/10), all mandatory pass | **10.0** (10/10), all mandatory pass |

- **A5** passes: no plan without the reserve written is left without a load increase (the gap stays at 8.0 %). The cause was
  not the progression rules: a load earned in the last week of a block was lost before the next one (see
  `planning-engine.md`, engine 0.21.0).
- **G10** and **G11** are unchanged and were left so on purpose: the pulling half of G10 counts sets by movement pattern, and
  no generated plan of the audit had less effective volume for the back than for the chest; G11 must not be met by adding sets.
  Known and not addressed: few hamstring sets in strength plans without a leg-curl machine, and a duration estimate that
  leaves out the approach sets and the second side of one-limb exercises.

## Running it

```
# generation: part of every run; adaptation: with CI=true or a report file. Reports are written to <file>.*.md
TRAZO_SCORECARD=<file> dotnet test Trazo.sln -c Release --filter "FullyQualifiedName~Scorecard"
```

In continuous integration the adaptation half is split in six jobs (`TRAZO_SCORECARD_SHARD=i/6`, results in `TRAZO_SCORECARD_RESULTS`) and a last job judges all the parts together. A local run without those variables lives every plan.
