# Engine validation, 29 December 2026 (engine 0.42.0, real seed catalogue)

Scope: does the engine produce reasonable training, not only valid software. Nothing here is physiological evidence: the scenarios are product expectations on the engine's own rules (see `engine-scorecard.md`, `validation-scenarios.md`, `engine-validation.md`). No coefficient, priority or configuration was touched, D-35 stays closed.

## What was run (all pass in CI; measured again on 28 December)

| Question | Battery | Result |
|---|---|---|
| Beginner / intermediate / advanced, 2-6 days, 45-90 min, five equipment sets, hypertrophy and strength | `GenerationScorecardTests`: 3 goals x 3 levels x days x durations x 5 equipment x 2 seeds | plans: 810/810 with enough equipment, 540/540 with the two smallest sets; score 8.5 (11/13), all mandatory criteria pass |
| Integrity: material, exclusions, limitations, no repeated exercise, session within the time | G1 | 0 violations in 336,047 checks |
| Volume makes sense | G4 weekly effective dose 8-20 for the eight big muscles; G7 at most 12 effective sets per muscle and session; G13 no muscle above 20 | 100 %, 100 %, 99 % |
| Progression ramps and the deload drops | G3 | 0 failures in 1,800 blocks |
| Hypertrophy repetitions inside each exercise's own range | G8 | 0 of 84,220 outside |
| Substitution: equivalent / similar / different, muscles and functions kept or lost | `AlternativeSuitabilityDataTests`, `AlternativeSuitabilityTests` over every pair the finder offers on the real catalogue | "same" never hides a loss; any loss is "different"; hypertrophy equivalence, progression beyond load and known limitations are reported as **not compared**, never as equal |
| Few suitable exercises / restricted equipment | `DecisionScenarioTests` (450 profiles), `AthleteBankTests` (18 athletes, 24-52 weeks), `AdversarialRecordsTests` | plans that cannot be built return an explained error; no recommendation absurd for the material |
| Progression does not rest on unconfirmed assumptions | adversarial records (mistyped or unit-confused loads are not carried; unreliable reserve never moves a load by more than 10 %) | holds |

## Measurements below their theoretical target (descriptive; G10 and G11 accepted by product decision on 29 December 2026)

G10 and G11 are **not defects and not open work** (see `engine-scorecard.md`, "Decision of 29 December 2026"): hamstrings may receive less than the theoretical ratio, and the time offered is a limit, not a target. The figures are kept as observations. Score: 8.5 = 10 x 11/13 (one figure); without these two criteria, 10.0 (11/11).

| Criterion | Result | Target / floor | Reading |
|---|---|---|---|
| G10 push/pull and quad/hamstring proportions (accepted) | 88.6 % | 95 % / 76 % | two-day beginner plans give hamstrings 4 weekly sets against 9-10 for quadriceps; four-day full-gym beginner plans lean to push (13-15 against 10). Accepted by product decision |
| G11 session time used (accepted) | 76.5 % | 85 % / 71 % | 45-minute sessions end after 24-27 minutes; the weekly ceiling per muscle wins over filling the time (a deliberate rule since 0.14.0) |
| G6 twice-a-week frequency | 99 % | 95 % | the 8 misses are all hamstrings in two-day plans: one session cannot train them twice without a third |
| G5 direct work >= 4 sets | 99.6 % | 90 % | two four-day advanced 60-minute plans give biceps or triceps 2 direct sets |
| G9 continuity | 99.1 % | 90 % | five two-day strength plans repeat exactly (nothing to rotate); expected |

None of these is a software defect: each is the consequence of a stated rule. G6, G5 and G9 are likewise descriptive.

## What this validation cannot say

* That anyone grows or gets stronger. Response to a dose is an assumption in each simulation.
* That participation equals hypertrophic stimulus. The model counts sets weighted by a muscle contribution; magnitudes without direct evidence stay "participates, magnitude not estimated" and count nothing. EMG alone supports no main conclusion and none is used as one.
* That an alternative is equivalent for hypertrophy. The suitability view says so explicitly (`NotCompared`).
* Anything about the unreviewed translations or the device (Xiaomi/HyperOS check of the swap popup, volume parts and explanation entry is still owed by people).

## Tonnage (new in this round)

`totalLoadKg` was reviewed against what a logged set stores: one weight, one repetition count, no side. It is valid for two-handed and two-dumbbell exercises and is **withheld for one-sided exercises** (see `dumbbell-load-convention.md`). It is not hypertrophy volume and is read only by the progress view (test-enforced).

## Defects found

One: `totalLoadKg` could be reported for one-sided exercises, with a side semantics the log does not carry (corrected and covered by tests). No engine defect found; the scenario batteries did not show a questionable decision that is not already a documented limitation.

## Decisions that need evidence or an owner

Biceps/triceps target recalibration and the 0.5 credit limits; professional review of the engine; D-35 (pullover, seated overhead triceps extension). None is solved by code.
