# Individualisation of the training engines: specification, evidence and status

Written 2026-12-03 against `main` (engine 0.25.0, policy `longitudinal-2.0`). It describes what was changed (engine 0.26.0,
`longitudinal-3.0`), why, and what is still missing. Nothing here is a validation of training quality: the tests prove how the
engine reacts to records, not that the reaction improves anybody's strength or muscle.

## 1. Evidence

Read through search results and abstracts on 2026-12-03, **not full texts**. Check the papers before quoting a figure.

| Topic | Source | What it supports | Limits | Grade |
|---|---|---|---|---|
| Weekly volume | Pelland et al., meta-regression ([preprint](https://sportrxiv.org/index.php/server/preprint/view/460); published in Sports Medicine 2026) | Hypertrophy and strength rise with weekly sets with diminishing returns; counting indirect sets as 0.5 predicted best | Between-study; says nothing about one person | Moderate (direction) |
| Individualising volume | [Scarpelli et al.](https://pubmed.ncbi.nlm.nih.gov/32108724/) | Volume relative to the previous one gave more growth than one volume for all, in trained people | One small trial | Limited |
| Raising previous volume | [Trial in trained men](https://pubmed.ncbi.nlm.nih.gov/39665246/) | Maintaining sets above a threshold still produced gains | One trial; contradicts "more is needed" | Limited |
| Proximity to failure | [Robinson et al. 2024](https://doi.org/10.1007/s40279-024-02069-2) | Hypertrophy tends to rise closer to failure; strength much less dependent | Exploratory; RIR estimated | Moderate-limited |
| RIR accuracy | [Halperin et al.](https://pubmed.ncbi.nlm.nih.gov/34542869/) | People underpredict by about one repetition, very heterogeneous | Scoping review | Moderate |
| General prescription | [ACSM 2026 update](https://acsm.org/resistance-training-guidelines-update-2026/) (press summary only) | Consistency matters most; about 10 weekly sets per muscle; failure and complex periodisation not decisive for average adults | Healthy adults, not advanced lifters | Moderate |
| Concurrent training | [Schumann et al. 2022](https://doi.org/10.1007/s40279-021-01587-7) | No interference with maximal strength or whole-muscle size; explosive strength may suffer | Fibre-level analysis suggests a small running effect | Moderate |
| Deloads | [Coleman et al. 2024](https://peerj.com/articles/16777), [Bell et al. consensus](https://pmc.ncbi.nlm.nih.gov/articles/PMC10511399/) | A week off added nothing to growth; deload design is expert consensus | The trial used cessation, not a lighter week | Limited |
| Detraining | [Grgic, older adults](https://www.ncbi.nlm.nih.gov/pmc/articles/PMC9657634/) | Losses grow with the length of the break | Older adults; no figure transferable to a load | Limited |

No source gives a number of weeks, sets or percentage that this engine could adopt as a physiological constant. **Every threshold
below is a product heuristic.**

## 2. Decisions implemented

### 2.1 Response of a muscle and confidence (`BlockAssessor`)

- Before: a block was `Insufficient`, `Stable` or `Unfavorable`; "stable" mixed progressing, stalled and barely attended.
- Now, additionally: `ResponseState` = `LowAdherence` (under 80 % of the prescribed sets, weeks with no workout included),
  `InsufficientData` (under 3 valid weeks), `NotComparable` (no lift comparable with an earlier exposure), and
  progressing / stalled (average change at least +0.5 %) each well tolerated or with fatigue (2 or more fatigued or unfavourable weeks).
- `ResponseConfidence`: High (4 weeks, 6 comparisons, 3 answers), Moderate (3 weeks, 3 comparisons), else Low. A grading of the
  amount of data, **not** a statistical confidence.
- Stored in `longitudinal_decisions.SignalsJson`; no migration, no API change. The state is about lift performance, not growth.

### 2.2 Volume above the plan's own target (`LongitudinalVolumePlanner`)

- Before: learning could only lower a target and give it back.
- Problem: a person who tolerates more could never get it.
- Rule to raise (all, in each of the last **two** judged blocks at the same dose): stalled and well tolerated; at least 90 % of the
  sets done; the block really prescribed about the target; confidence at least Moderate; no pain, no discomfort; at least 2 answers
  and half of them "the work felt low". Silence, progress or "felt right" never raise.
- Size: one set, at most +2 over the plan's target, never above 20, never a `Maintain` muscle, at most 2 muscles per block
  (emphasised first).
- Rule to take back: above the plan's target, any pain, discomfort, unfavourable verdict, fatigue or poor attendance in the last
  block removes one set, even when that block is too short for a verdict.
- No oscillation: another try needs two clean blocks at the same dose again.
- A dose raised from a different baseline (priorities or days changed) does not carry over.
- Compatibility: old decision rows keep their meaning; new action `increase`; policy version recorded per decision.
- Limits: the target is a target. When session time or ceilings leave no room, the block does not grow (measured: common in
  two-day plans). The hypothesis "stalled + well tolerated + feels low means more volume helps" is **not proven**; it is a trial
  that the next block judges.

### 2.3 Loads after a break (`StaleHistory`)

- Before: a new block and the proposed load came from the last performance whatever its age; the app prefilled the heaviest
  historical load.
- Now: after **42 days** without an exercise there is no load reference, no proposed load (`suggestionBasis: "recalibrate"`), a
  previously stored target is not shown (it stays stored), and progression and the multi-session estimate ignore what happened
  before the gap. The app says to find the load by repetitions in reserve and leaves the field empty. The first workout back is the
  new reference.
- No percentage of the old load is applied: there is no evidence to choose one.
- Older app versions: they do not know `recalibrate` and may still prefill the last heaviest load (their own fallback).
- Not covered: breaks under 42 days rely on the existing lighter first sessions.

### 2.4 Tolerance of exercises (`ExerciseTolerance`)

- Discomfort (mild or strong) or pain in **2 or more of the last 6** exposures within 84 days lowers the exercise's selection
  priority by 30 in the next block and in a new plan, and releases it from block-to-block continuity.
- Never an exclusion; one incident does nothing; swaps, skipped sets and lack of progress are not read as complaints.
- Discomfort is only stored with the health consent; without it only pain flags count.
- Limits: not shown to the user as an explanation yet; not applied to training-day changes, programs or the admin preview.

### 2.5 Aerobic work in recovery advice (`RecoveryAdvisor`)

- Hard run of 20+ min: 24 h on quadriceps, hamstrings, glutes, calves; any run of 75+ min: 18 h. Hard ride of 30+ min: 18 h on
  quadriceps and glutes; any ride of 120+ min: 12 h. Walking and swimming: nothing.
- Advice only; it never changes a prescription or blocks logging. Hours are product values. Only the date of an activity is
  stored, so midday is assumed.

## 3. Not implemented (specified direction only)

| Item | State | What is needed first |
|---|---|---|
| Biomechanical metadata (resistance profile, stability, joint and systemic cost) | Not done | A reviewed source per exercise. Add as nullable catalogue fields where null means unknown; never filled by inference |
| Selection using that metadata and mesocycle-level redundancy | Not done | The metadata above |
| Repetition, rest and technique review | Not done in this change (0.20.0 and 0.24.0 did part) | Expert review of generated plans |
| Adaptive block length and deload by indicators | Partly: an automatic deload can be left out (see `planning-engine.md`, "Deload weeks") | Prolonging, ending or restructuring blocks is not done; the one-week block it creates is too short for a longitudinal verdict, which delays a volume raise |
| Concurrent training in generation (not just advice) | Not done | Real cardio records; the evidence does not justify a penalty by default |
| 5 and 6 day plan audit | Done in 0.27.0 | See "Engine 0.27.0" in `planning-engine.md`; strength B days remain thin |
| Individual repetition-range or per-exercise response | Not done | Long histories; high risk of fitting noise |
| Maintenance / minimum effective volume estimation | Not done | Not estimable from lift performance with this data |
| Response state and volume decisions visible in Android | Not done | Product decision on what is worth showing |
| Research consent and aggregated analysis | Existing (`EngineResearch`), unchanged | Legal review before any new data use |

## 4. Validation

### 4.1 What the tests cover (`VolumeIncreaseTests` and the existing longitudinal suite)

13 blocks (52 weeks) of the best case stop at +2; noisy random years never leave the band nor move more than one set; silence,
progress, fatigue, discomfort, pain, poor attendance, no comparable lift and missing weeks never raise; extra volume that stops
being tolerated is removed; 20 sets and `Maintain` are never exceeded.

Not covered: adversarial records at load level (wrong units, duplicated sessions are de-duplicated by the observer but were not
re-tested here), a person who systematically misreports "felt low" (bounded to +2 sets by design), comparison with alternative
policies on the same population, and any human validation.

The athlete bank, policy comparison and adversarial cases added later are in [engine-validation.md](engine-validation.md).

### 4.2 Expert comparison protocol (pending, no results exist)

1. Build 20 cases from the profiles of `engine-scorecard.md` plus: returner after 8 months, recurrent shoulder discomfort, runner
   with three hard sessions a week, stalled intermediate with and without "felt low" answers, irregular attendance.
2. Each case: profile, goal, history, availability, equipment, last 8 weeks of logs, current block.
3. Three independent coaches write their next-block decisions **before** seeing TRAZO's.
4. Then each rates both, blind to the author, on: safety (any unacceptable item), volume, exercise choice, effort and load,
   change or no change, explanation (1-5).
5. Report: every unacceptable item, systematic differences, agreement between coaches (if they disagree among themselves, TRAZO
   disagreeing is not an error). Pass criterion proposed: no unacceptable item and median rating not below the coaches' own plans.

## 5. Self-assessment (not external validation)

Judgement of the author of this change, 10 = the best available coaching backed by external validation. "Before" for plan
generation and adaptation follows the internal review of 2026-12-02; the rest are estimates made now. **No score here is above 7
because nothing has been compared with coaches or measured in people.**

| Area | Before | After | Why it moved or not |
|---|---|---|---|
| Plan generation | 6 | 6 | Hypertrophy 7, strength 4.5: unchanged |
| Session (routine) generation | 6.5 | 6.5 | Unchanged |
| Exercise selection | 5.5 | 6 | Tolerance only; no biomechanics |
| Volume prescription | 5.5 | 6.5 | Can now go up and down per muscle |
| Intensity and repetitions | 6.5 | 6.5 | Unchanged |
| Progression | 6 | 6.5 | Does not progress across long breaks |
| Adaptation | 5.5 | 6 | Response states; strength adaptation still weak |
| Recovery | 4.5 | 5 | Aerobic work counted; still a heuristic formula |
| Periodisation | 5 | 5 | Unchanged |
| Individualisation | 4.5 | 5.5 | Volume, tolerance, return from breaks |
| Discomfort handling | 6 | 6.5 | Repeated complaints change selection |
| Concurrent training | 2 | 3 | Advice only |
| Scientific grounding | 6 | 6 | Heuristics stated as such; abstracts only |
| Overall | 5.5 | 6 | |
