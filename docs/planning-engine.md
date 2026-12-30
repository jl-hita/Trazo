# Planning engine

TRAZO generates, serves and adapts personalised strength-training plans on the server. This document is the inventory of
the source engine (DietoExpress), the scope of what TRAZO took from it, the decisions behind the implementation and the
endpoints of the plan API.

- [1. Inventory of the source engine](#1-inventory-of-the-source-engine)
- [2. MVP scope](#2-mvp-scope)
- [3. Architecture](#3-architecture)
- [4. Decisions](#4-decisions)
- [5. Endpoints](#5-endpoints)
- [6. Adaptation rules](#6-adaptation-rules)
- [7. Tests](#7-tests)
- [8. Known limits and next steps](#8-known-limits-and-next-steps)

## Undoing a workout

`DELETE /api/v1/plans/current/sessions/{id}/log` removes the last registered workout of the active plan, so it can be recorded
again. It is refused (`log_not_undoable`) once a later workout is registered or a block is generated after it. Each change the
log made to a pending session is reverted while the session still reads as that change left it; sessions rewritten since keep
their content. The log's audit rows are deleted, so their cooldowns end with it.

## 1. Inventory of the source engine

Source: DietoExpress `Anguloso.Server/Logica/Training*.cs` and `Anguloso.Server/Controllers/TrainingPeriodization/*`
(commit `c730f6c3`, 2026-11-13). The repository is read-only for TRAZO: nothing was modified there and TRAZO has no runtime or
package dependency on it (see `docs/architecture.md`).

### 1.1 Pure logic (ported as the `Trazo.Training` library)

Deterministic classes with no database, HTTP or user concept. They were copied as they are (namespace
`Anguloso.Server.Logica` to `Trazo.Training`), so later improvements in either repository can be compared and ported on purpose.

| Piece | What it does | Input to output |
|---|---|---|
| `TrainingProgramGenerator` | Builds ONE block (1-52 weeks): picks the weekly split, one exercise per movement pattern and the accessories for the weekly muscle deficit, then sets, repetition range, RIR, rest and progression rule | `TrainingProgramGenerationRequest` + candidate exercises to `TrainingProgramPrescription` (or explained errors) |
| `TrainingProgramVolumeAllocator` | Distributes working sets towards weekly volume targets per muscle under time and per-exercise limits | sessions + goal + level + time to sessions with sets |
| `TrainingSessionExerciseOrderer` | Orders exercises inside a session (big lifts first, fatigue-aware) | exercises to the same exercises with `Order` |
| `TrainingMacrocycleDraftBuilder` | Splits a macrocycle into accumulation / intensification / optional deload phases | goal, level, weeks, deload policy to phases |
| `TrainingPrescription` | Structured prescription contract, muscle vocabulary, progression rules, structural validator, and the per-exercise stimulus table (`TrainingExerciseStimulus`) | - |
| `TrainingProgramQualityAnalyzer` | Weekly volume and frequency per muscle plus review warnings | prescription to report |
| `TrainingExerciseProgressionEngine` | Double progression per exercise: add a repetition, confirm the top of the range, raise the load by one increment, hold, reduce after repeated failure, stagnation review. Pain always wins | prescription + last exposures to recommendation |
| `TrainingLoadEstimator` | Suggests a working load from the last performance (Epley-type estimate, capped change) | last sets to load |
| `TrainingAdaptationPolicy` | Session-level reading of recovery, effort, completion and pain | recent session feedback to decision |
| `TrainingExerciseVolumeAdapter` + `TrainingExerciseVolumeFeedbackMapper` | Per-exercise fatigue detection: remove or give back one set | exposures to recommendation |
| `TrainingMuscleFeedbackAdapter` + `TrainingMuscleFeedbackMapper` | Adds or removes a set per muscle from post-exercise answers (stimulus, pre-fatigue, discomfort) | questionnaire exposures to decisions |
| `TrainingAutoAdaptationPolicy` | Which proposals are applied automatically and the cooldown that stops changes stacking | proposal + recent applications to decision |
| `TrainingAdaptationPrescriptionAdjuster` | Edits a stored prescription (reduce/restore sets, +1 RIR, deload, set load, swap exercise) | JSON to JSON |
| `TrainingExerciseAlternativeFinder` | Reviewed replacements for one exercise by pattern and shared muscles, respecting goal, level and equipment | exercise + catalog to alternatives |

### 1.2 Bound to DietoExpress tables (re-implemented, not ported)

| Piece | Why it does not travel |
|---|---|
| `TrainingAutoAdaptationApplier`, `TrainingExerciseProgressionService` | Raw SQL over `training_sessions`, `training_session_records`, `training_adaptation_proposals` (PostgreSQL JSONB, client ids). Their *rules* are kept: TRAZO's `TrainingPlanService` and `AdaptationPlanner` implement the same flow over TRAZO's own tables |
| `TrainingMacrocycleSchema`, `TrainingPlanSplitSchema`, `TrainingTemplatesSchema` | Table bootstrap code for DietoExpress |
| `RepDbExerciseCuration` and tests that read controller source | DietoExpress catalog curation |
| `TrainingPeriodizationController.*` (Plans, Cycles, Generation, Sessions, Adaptation, Templates, Collaborations, Support, DTOs, about 3,000 lines) | Controllers coupled to DietoExpress identity (professional / client), its tables and DTOs |

### 1.3 Not needed in a single-user mobile app

| Source feature | Decision |
|---|---|
| Collaborations (professional-client invitations, shared plans) | Out. TRAZO has one user per plan |
| Professional portal: approval workflow for adaptation proposals, review notes | Out. The engine applies the small, bounded, reversible changes by itself and records each one in `plan_adaptations`; pain and safety signals are never automated, they are reported to the user |
| Administrative / professional templates (`Templates`) | Out |
| Manual plan authoring/editing | Supported for user-authored weekly routines: `POST /manual` creates a free manual plan and `PUT /current/manual` rewrites its future routines while preserving logged sessions. Generic cycle CRUD and a separate manual volume-analysis editor are not exposed. |
| Muscle questionnaire (`TrainingMuscleFeedback*`) | Library kept, not wired: it needs a post-exercise questionnaire screen the Android app does not have yet |
| Ownership of exercises by a professional (`IsOwnedByCurrentProfessional`) | Not used: every active TRAZO catalog exercise is `IsReviewed` |

## 2. MVP scope

In:

1. **Generate** a personalised macrocycle and first mesocycle from goal, level, days per week, session length, equipment,
   exclusions and limitations (injury areas).
2. **Serve the current week** with sessions and prescription: sets, repetition range, RIR, rest, warm-up, load target.
3. **Log sessions** (sets, loads, repetitions, RIR, recovery, effort, pain) with feedback.
4. **Adapt** loads, volume and intensity of upcoming sessions from what was logged.
5. **Suggest alternative exercises** and swap them.
6. A summary of the macrocycle (phases), never the sessions of future weeks.

Out (and why): see 1.3, plus: multi-user / sharing, generic cycle CRUD, a standalone manual volume-analysis editor, nutrition integration, calendar sync, push notifications, exporting a plan, free-text exercise creation by users, and the muscle questionnaire. User-authored manual weekly plans are supported; they are not generated by the engine. These remaining exclusions are product decisions, not engine limits.

## 3. Architecture

```
Trazo.Training        pure engine (copied from DietoExpress + one fix, see 4.9). Since 0.11.0 it also owns the
                      split rotations (`TrainingSessionRotation`). No EF, no ASP.NET.
Trazo.Domain          Planning/: TrainingPlan, TrainingPlanPhase, TrainingMesocycle, PlannedSession,
                      WorkoutLog, WorkoutSetLog, PlanAdaptation (plain entities, enums as text).
Trazo.Application     Planning/: pure orchestration
                        PlanProfileParser      validates and normalises the user's profile
                        LimitationRules        injury area -> exercises to avoid
                        PlanSchedule           macrocycle -> blocks, dates, current week
                        MesocycleGenerator     one block, deterministic for (profile, seed, block, catalog, history)
                        LoadMetrics            real dose per seven days, exposures and observed pace from the workouts
                        PrescriptionJson       the stored form of a session prescription
                        AdaptationPlanner      logged history -> advice + automatic changes
                        LogSessionValidator    shape and ranges of a session log
                        ExerciseCandidateMapper  catalog row -> engine candidate
Trazo.Infrastructure  Planning/TrainingPlanService (EF Core), Persistence/Configurations/TrainingPlanConfiguration,
                      migration 20261114120000_TrainingPlans
Trazo.Api             Endpoints/PlansEndpoints (/api/v1/plans) and AdminPlanningEndpoints (/api/v1/admin/planning)
```

Tables (migration `20261114120000_TrainingPlans`, after `Subscriptions`): `training_plans`, `training_plan_phases`,
`training_mesocycles`, `planned_sessions`, `workout_logs`, `workout_set_logs`, `plan_adaptations`. Lists are stored as JSON
text so the same mapping works on PostgreSQL and on SQLite in tests. A partial unique index
(`ux_training_plans_one_active_per_user`) enforces one active plan per user in the database.

## 4. Decisions

1. **Blocks are generated lazily.** A plan stores the profile and the macrocycle *phases*. Sessions exist only for the
   blocks already reached: the first block (at most four weeks) is generated on creation, the next one when its first
   week arrives. This is what makes adaptation real (the next block starts from the loads the user really lifted, rotates
   equivalent exercises, and follows a deload) and means the full macrocycle never exists in the database.
2. **Anti-copy: the API serves the current week and a phase summary only.** There is no route that returns future
   sessions, several weeks, the whole macrocycle or an export (a test asserts that). `GET /current` shows phases (name,
   type, dates, objective) and never an exercise. The algorithm, its tables and its parameters live only on the server.
   A per-user rate limit (`plans`, 120 requests a minute) makes scraping slow.
3. **Subscription gate.** Subscription enforcement is applied to selected generated-plan endpoints, not to the whole route group (see `docs/subscriptions.md`). With enforcement on, gated requests without access get `402 subscription_required`; administrators skip the check. Manual-plan creation and editing remain free. With enforcement off, authenticated users pass the subscription filter.
4. **Ownership.** Every call resolves the caller's single active plan first and looks sessions up *inside that plan*, so
   another user's session id is answered `404`, never `403` (no information leak). A user has one active plan; creating
   another returns `409 active_plan_exists` until the first is archived (`POST /current/archive`, history is kept).
5. **Determinism.** The generator is pure. The plan keeps a random `Seed` chosen at creation; selection rotation uses
   `seed % 1000 + block number`, so the same profile, seed and history always give the same plan, and different users with
   the same profile can get different (equivalent) exercises.
6. **Limitations are an exclusion list, not a diagnosis.** Each catalog exercise declares the areas (`Knee`, `Shoulder`,
   `LowerBack`, `Wrist`, `Elbow`) it is avoided for, and `LimitationRules` applies them; an unreviewed exercise is avoided for
   any limitation. They narrow the choice; the plan states it is not medical advice. Since engine 0.10.0 an area never makes a
   plan impossible by itself: when overhead pressing or single-leg work is left without exercises the session keeps its sibling
   pattern (horizontal press, hinge) or receives it as a substitute, and a warning says so. Squat, hinge, horizontal press and
   row are never dropped: a profile left without one of them still fails with the engine's own explanation
   (`422 plan_generation_failed`). Users can also exclude exercises by id.
7. **Equipment.** Tokens are normalised (lower case, hyphens). An empty list means *everything is available*; the engine
   treats `machine` as interchangeable with `*-machine`.
8. **Calendar.** A plan week is the seven days starting at the plan's start date (the day it was created by default).
   Each training day falls once in each week. "Today" is the date in the user's time zone (see "Week order, time zone and retries"). Any session of an active plan can be logged, however late or out of order (see "Planned vs performed vs registered"); `409 session_out_of_window` only applies to swap and alternatives outside the current and previous plan weeks.
9. **A deliberate change to the engine** (see 12 for the rest). The generator could put the same exercise twice in one session when equipment
   or level left a single candidate for two movement patterns (for example one row serving both the vertical and the
   horizontal pull). Property tests found it; `TrainingProgramGenerator` now skips a pattern whose only candidate is already
   in the session. The 329 ported tests still pass.
10. **Stored prescription = the adjuster's JSON.** `PlannedSession.PrescriptionJson` is `{"exercises":[...]}` in
    camelCase, the shape `TrainingAdaptationPrescriptionAdjuster` edits, so the engine's adaptation code is used unchanged.
    Names and catalog versions are snapshots: later catalog edits do not rewrite history.
11. **Catalog.** The existing seeded catalog already carries everything the engine needs (pattern, primary/secondary muscles,
    level, goals, equipment, priority), so the seeder was not changed. `GET /plans/options` lists the equipment tokens
    actually present in the catalog for the app's equipment picker.

12. **Engine 0.10.0: coaching-quality corrections.** A battery of 22 profiles judged as a personal trainer would
    (not by the invariants the tests already checked) showed eight serious faults. These are deliberate changes to the
    ported engine; every figure is an internal product heuristic. `EngineCoachingQualityTests` pins each one.
    - **Selection is ranked by the engine, not by the raw catalog priority** (`TrainingExerciseSelection`). The curated
      `SelectionPriority` stays the base and the engine corrects it with reviewed metadata: an entry-level bodyweight
      exercise or a hand-held squat loses points for a trained user (and in strength), a barbell lift gains them in
      strength. Ties are broken with a stable hash of the plan seed, never alphabetically. The rotation pool of a
      pattern takes the best exercise of each implement family first (barbell, machine, cable, free weight,
      bodyweight), so three near-identical machines cannot keep the barbell squat out. "A different exercise on each
      day of the week" only chooses among candidates within 20 points of the best: repeating the dumbbell press is
      better than prescribing knee push-ups to an intermediate. *Why in the engine and not in a catalog migration:*
      the production catalog is not this repository's seed (the seeder never overwrites rows and administrators edit
      priorities), and the right order depends on the profile (goal, level), which a single stored number cannot
      express. The catalog fault that kept `bench-press` and `db-bench-press` away from beginners was DATA and was fixed
      in the seed (see "Catalog experience levels" below); the engine never overrides a minimum level.
    - **The hinge slot trains the hamstrings.** When the profile has a hinge with hamstrings as a primary muscle, glute
      or upper-back variants (bridge, hip thrust, rack pull) are not candidates for that slot.
    - **Strength is built around a main lift.** Each session opens with a lift that accepts high loads (barbell, trap
      bar, Smith or machine; never a pulldown, a goblet or dumbbell squat or a push-up when one exists), and the
      sessions of the week open with different patterns (squat, press, deadlift). Its dose comes from the lift, not
      from the muscle accounting: 3 sets for beginners, 4 for intermediates, 5 for advanced, limited by session time,
      at 3-6 repetitions for non-beginners (5-8 otherwise). The remaining exercises keep the three-set ceiling.
      Strength selection ignores block rotation: every block of a plan trains the same lifts on the same days.
    - **Volume balance.** Hamstrings: 75 % of the central target (was 50 %) with the same allocation weight as any
      muscle, up to two leg-curl exposures a week, the first accessory slot that may train them reserved while they are
      under target. Calves: half the central target, no reserved slot except one exercise a week in hypertrophy
      sessions longer than 45 minutes, none in strength or in beginner plans under 180 weekly minutes. Single-leg work
      and accessories start at two sets. The allocator gives sets to compound lifts before accessories.
    - **Ceilings.** An exercise is stopped by the weekly ceiling of its primary muscles only; synergists (triceps in a
      press, glutes in a squat) no longer freeze the lift, and glutes have a wider margin. Nothing takes a muscle past
      20 weekly effective sets unless the professional set an explicit target. Strength and general fitness, which had
      no margin above the target, now have one (strength up to twice the target, general fitness up to three times it
      and at most eight sets more).
    - **Time.** While a session stays under 70 % of the time offered, its compound lifts (never the accessories) take
      one more set at a time up to those ceilings. Sessions of advanced six-day plans still end well under 90 minutes:
      the ceilings, not the clock, are the limit.
    - **Core.** No plan carries direct core work by default (engine 0.11.2): the squat, the hinge, the presses and the rows, free weights and
      cables, make the transversus stabilize, so it is trained indirectly and spending time on it would be wasted. Only an explicit
      professional priority puts core in every session.
    - **Ported tests updated on purpose** (10 cases of 329): the targets of hamstrings and calves
      (`TrainingProgramVolumeAllocatorTests`), default core and leg-curl count and the accessory-distribution scenario
      (`TrainingProgramGeneratorTests`), the engine version (`TrainingGeneratorEvaluationReportTests`) and the shared
      catalog of `TrainingBlockProgressionTests`, whose compound lifts now declare a barbell.

## 5. Endpoints

All routes are under `/api/v1/plans` and require JWT bearer authentication; the group is rate-limited with `plans`. Subscription enforcement is applied per endpoint and by plan origin, not to the whole route group: generated-plan creation and Premium generation/adaptation operations are gated when billing enforcement is enabled, while manual-plan creation and editing are free. A generated plan without Premium can be read in its locked/read-only form, but Premium-only operations return `402`. Enums are returned by name.
Errors are RFC 7807 problems: `title` carries a stable code (`no_active_plan`, `active_plan_exists`, `session_not_found`,
`session_already_logged`, `session_out_of_window`, `plan_generation_failed`, `invalid_log`, `not_allowed`...) and validation
errors list the offending fields. All routes are in the OpenAPI document with their response types.

| Method | Route | Purpose | Success | Errors |
|---|---|---|---|---|
| GET | `/options` | Allowed goals, levels, splits, days, limitation areas, equipment tokens and numeric limits | 200 | 401 |
| POST | `/` | Create a generated plan from a profile (macrocycle + first block). Premium when enforcement is enabled | 201 `PlanView` | 400 fields, 401, 402, 409, 422 |
| POST | `/manual` | Create a user-authored weekly plan. Free | 201 `PlanView` | 400 fields, 401, 409 |
| PUT | `/current/manual` | Rewrite future routines of the user's manual plan; logged sessions are preserved. Free | 200 `PlanView` | 400 fields, 401, 404, 409 |
| GET | `/current` | Profile and macrocycle phases, no sessions | 200 `PlanView` | 404 |
| GET | `/current/week` | Sessions of the current week with prescription (generates the block when first needed). `locked` is true for a generated plan without Premium: it is read-only and no block is generated | 200 `WeekView` | 404 |
| GET | `/sessions/{id}` | Any session of the user by id, from the current block, an earlier block or an archived plan, with its prescription and `log` (sets with weight, repetitions, RIR, completed, skip reason, pain). Read-only; another user's session is 404 `session_not_found` | 200 `SessionView` | 401, 404 |
| GET | `/current/history?take=30` | Logged sessions, newest first (1-100) | 200 | 404 |
| GET | `/current/load` | Weekly volume in sets for every plan week: `plannedSets` (null while that block is not generated), `completedSets` (null for weeks not reached yet), phase and deload flag. Read-only, also for a plan locked by a lapsed Premium. `periodKind` (`Week`/`Rotation`) says what a period is; `rolling` is the real dose of the last seven days (see "One engine, two scheduling policies") | 200 `PlanLoadView` | 404 |
| POST | `/current/archive` | Close the active plan | 204 | 404 |
| POST | `/current/sessions/{id}/log` | Record a session; with Premium it also adapts the upcoming ones (`adaptation.locked` is true otherwise). Generated plans without Premium answer 402 `premium_required` | 200 `LogResult` | 400, 402, 404, 409 |
| GET | `/current/sessions/{id}/exercises/{exerciseId}/alternatives?limit=5` | Replacement options (1-10) | 200 | 402, 404 |
| POST | `/current/sessions/{id}/exercises/{exerciseId}/swap` | Replace one exercise (optionally in the rest of the block) | 200 `SessionView` | 400, 402, 404 |
| POST | `/current/sessions/{id}/exercises` | Add an exercise to one pending session (`exerciseId`, optional `sets`, `minRepetitions`, `maxRepetitions`, `targetRir`, `restSeconds`). Marked `isExtra`; it is logged and counts for history, progress and load, but is never copied to other sessions or blocks. Not allowed if already in the session or ruled out by the profile | 200 `SessionView` | 400, 402, 404 |

### Deload weeks

`includeDeloadPhases` (default true) turns deload weeks on. With `deloadEveryTrainingWeeks` omitted or null, TRAZO places
them (`MacrocyclePlanner` / `DeloadPlacement`, in the Application layer): plans of 6 weeks or less get none; otherwise no run
of training weeks is longer than four, the training weeks are spread evenly between the deloads (longer runs first) and the
last week is never a deload. 12 weeks give training 1-4, deload 5, training 6-8, deload 9, training 10-12. An explicit
interval (4-8) goes to the engine unchanged. The plan stores 0 in `DeloadEveryTrainingWeeks` for "automatic".

**An automatic deload can be left out** (`DeloadNeed`, decided when its week is reached). Only in a generated hypertrophy plan, with
automatic placement and no prebuilt programme, with Premium adaptation being what generates the block, and only if all of this holds
for the block before: at least 3 weeks properly recorded; 90 % of the sets done; no fatigued week, pain, discomfort, or session lost
to fatigue or illness; no reduction already made by the engine; at most 10 % of the compared lifts falling; and at least 6 answers
about how the work felt (silence keeps the deload). Never twice in a row: no more than 8 training weeks without one. The week
becomes a one-week accumulation block, its phase is renamed, and the change is listed as `deload_skipped`. The figures are product
values. Evidence is thin: a week of complete rest added nothing to growth and cost some strength in one trial (Coleman et al. 2024),
and deload design otherwise rests on expert consensus (Bell et al. 2023). The engine never moves a deload earlier by this rule; the
reactive deload of section 6 does that.

### Create

```json
POST /api/v1/plans
{
  "goal": "Hypertrophy",              // GeneralFitness | Hypertrophy | Strength
  "experience": "Intermediate",       // Beginner | Intermediate | Advanced
  "startDate": "2026-11-16",          // optional; default today (UTC); 7 days back to 60 days ahead
  "totalWeeks": 12,                   // 4-52, default 12
  "trainingDays": ["Monday", "Tuesday", "Thursday", "Friday"],   // 2-6 distinct days
  "maxSessionMinutes": 75,            // 35-180, default 60
  "availableEquipment": ["dumbbell", "bench", "cable"],          // empty = everything
  "excludedExerciseIds": [],          // up to 50
  "limitations": ["Knee"],            // Knee | Shoulder | LowerBack | Wrist | Elbow
  "split": "Automatic",               // Automatic (2-4 days) | FullBody | UpperLower | PushPullLegs
  "includeDeloadPhases": true,        // default true
  "deloadEveryTrainingWeeks": null    // omit/null = TRAZO places the deloads; or 4-8 for a fixed interval
}
```

### Current week (shape)

```json
{
  "planId": "...", "weekNumber": 1, "weekStart": "2026-11-16", "weekEnd": "2026-11-22", "timeline": "InProgress",
  "mesocycle": { "sequence": 1, "phaseType": "accumulation", "isDeload": false, "startWeek": 1, "weeks": 4, "weekInBlock": 1 },
  "sessions": [{
    "id": "...", "weekNumber": 1, "date": "2026-11-16", "day": "Monday", "title": "Tren superior A",
    "estimatedDurationMinutes": 51, "status": "Planned",
    "exercises": [{
      "exerciseId": "db-bench-press", "name": "...", "order": 1, "sets": 3, "minRepetitions": 8, "maxRepetitions": 12,
      "targetRir": 3, "restSeconds": 120, "progressionRule": "DoubleProgression",
      "targetLoadKg": 22.5, "loadBasis": "...", "warmupSets": 1, "warmupNote": "...",
      "primaryMuscles": ["Chest"], "secondaryMuscles": ["Triceps"], "swappedFromExerciseId": null
    }],
    "log": null
  }]
}
```

`timeline` is `NotStarted` (before the start date: week 1 is shown), `InProgress`, or `Finished` (the plan is then marked
`Completed` and no sessions are returned).

### Log

```json
POST /api/v1/plans/current/sessions/{id}/log
{
  "outcome": "Completed",                 // Completed | Partial | NotCompleted
  "nonCompletionReason": "None",          // None | Time | Fatigue | Equipment | Motivation | Illness | Other
  "recovery": "Good",                     // Unknown | Good | Partial | Insufficient
  "sessionRpe": 7,                        // 0-10
  "painReported": false,
  "notes": "...",                         // up to 1000 chars
  "sets": [{ "exerciseId": "db-bench-press", "setNumber": 1, "weightKg": 22.5, "repetitions": 10, "rir": 2,
             "completed": true, "skippedReason": null, "painReported": false }]
}
```

Sets must belong to the session's exercises (`400 invalid_log` otherwise), at most 60, a set number 1-12 once per exercise.
A session can be logged once (`409 session_already_logged`). The response carries the updated session and the
**adaptation report**: per-exercise advice (`action`, `explanation`, `nextLoadKg`, suggested repetitions), the session-level
reading (`sessionAction`), the automatic changes applied (`kind`, exercises, sessions changed) and notes (why nothing was
applied, or the pain warning).

## 6. Adaptation rules

Applied by `AdaptationPlanner` (decisions) and `TrainingPlanService` (writes), over the engine's classes. All thresholds are
the engine's internal product values, not clinical figures.

### Goal and level of a manual plan

Both are optional and nothing is filled in for them (`ManualPlanParser`). `training_plans.Goal` and `Experience` are null when not said, and
`ObjectiveDeclaration` says where they come from: `Declared`, `NotDeclared`, or `LegacyUnverified` for rows written before this was
recorded, when the server filled `GeneralFitness` and `Intermediate` by itself. Those rows keep their values and are not acted on.

- Read them through `TrainingPlan.DeclaredGoal` / `DeclaredExperience`; never `Goal` / `Experience` on a path a manual plan can reach.
- Plan views answer `"NotDeclared"` (older apps show it as text rather than failing on a null); the account export answers `null` with
  `objectiveDeclaration`.
- An undeclared goal or level filters no alternative and scales no recovery estimate.
- `POST /plans/manual` and `PUT /plans/current/manual` accept `goal` and `experience`. Omitted: nothing is said (create) or what the plan
  says is kept (edit). `"NotDeclared"` takes it away. Declaring one of the two never turns the stored default of the other into a
  declaration.

### Names in adaptation notes

The engine writes an exercise note as `identifier: text` (the identifier starts in lower case). The service replaces the identifier with the name the plan wrote for it, else the catalogue name in the request language, else "an exercise that is no longer in the catalogue". A word with a capital before a colon (a muscle) or a plain sentence is never taken for an identifier.

**Manual plans are never written by the engine.** Everything below describes a plan of origin `Generated`. For a plan of origin
`Manual` (Free or Premium alike) `TrainingPlanService.AdaptAsync` runs the same pure reading (`AdaptationPlanner.Evaluate`) and returns
it as advice, but returns before any write: no target load, sets, reserve, deload or restore is stored, no record of the engine is
added to `PlanAdaptation` except a `review` (the session was read and nothing changed: not a change, no trace, no source; Premium only, as
before), and the first session after a long absence is not lightened. The origin decides, never the subscription.
Read-only load proposals (`lastPerformance`) and the recommendations are unaffected. The seven-day pause of the progression (and a
proposed deload) has no row in such a plan: `AdaptationPlanner.ReadPauses` derives it from the logged sessions with the same session-level policy, and the
proposals (`GuidanceAsync`, `AdaptAsync` advice, `EarnedLoadsAsync`) respect it. Nothing is stored; pain protections are untouched. Accepting a recommendation is a different, explicit
action of the user and is not part of this rule.

| Signal | Reading | What happens |
|---|---|---|
| Reps inside the range, effort as planned | `AddRepetitions` | Next load stays; suggestion of +1 rep per set |
| Top of the range (or above) twice in a row at the same load | `IncreaseLoad` | To the next load known to be available, written into the next session that has the exercise as `targetLoadKg`; more than 5 % is earned with repetitions first. With none known, no number: `next_available` (see `load-progression.md`) |
| Top of the range once | `ConfirmTopOfRange` | Same load again |
| Same load failed twice (sets or minimum reps) | `ReduceLoad` | To a lighter load known to be available; with none known, `lower_available` and no number |
| Pain in a set or in the session | pause | Progression held, load not pushed, warning in `notes`. **Never automated** |
| Fatigue repeated in an exercise (RIR well under target or sets skipped for fatigue, 2 of 3 sessions) | reduce one set | One set less in that exercise for the next 3 sessions that hold it, deloads aside (cooldown 14 days) |
| Three clean sessions at a reduced dose | restore | One set given back, never above the original |
| Low recovery in 2 of the last 3 sessions | +1 RIR | Next 3 sessions ask for one more repetition in reserve (cooldown 14 days) |
| Under 80 % of planned sets completed, or fatigue/illness stop | hold | Load progression paused for 7 days |
| Three consecutive stressed sessions with two kinds of signal | deload | Next 7 days: half the sets, +2 RIR, no load progression (cooldown 28 days) |
| Session in a deload block or after an automatic deload | not progressable | Never raises the load |

Every change is stored in `plan_adaptations` (kind, exercises, sessions changed, explanation, time) and returned to the user. A change that
reaches no pending session is neither stored nor returned, and starts no cooldown (the progression pause is the exception: it is
read from its record).

## 7. Tests

`tests/Trazo.UnitTests`:

- `Training/` - the 329 DietoExpress unit tests of the ported classes, passing (they are the derived tests; the source
  repository has no engine tests of its own besides these: its `Tests` folder only covers security). Ten cases were
  updated for the deliberate changes of engine 0.10.0 (decision 12 lists them).
- `Planning/EngineCoachingQualityTests` - what a trainer would check, as properties over the test catalog: no limitation or
  pair of limitations breaks a full-gym plan and each one really excludes its exercises; every strength session opens
  with a heavy compound of 3-5 sets and keeps its lifts from block to block; the barbell basics compete, ties are not
  alphabetical and nobody is regressed to bodyweight drills when a loadable exercise exists; hamstrings get direct work
  and never less than the calves; no lone sets; no muscle past 20 weekly sets; no direct core unless a professional prioritizes it;
  sessions use about half or more of the time offered and the shortest session still produces a plan.
- `Planning/MesocycleGeneratorPropertyTests` - over a grid of goal x level x days x equipment x seed: sets, reps, RIR and rest
  inside limits; session length within the limit; no repeated exercise in a session; no exercise above the user's level
  or needing equipment they do not have; weekly volume per muscle bounded; excluded and limitation exercises never appear;
  determinism for a seed; weekly work non-decreasing inside a block; a deload lighter than a training week; impossible
  profiles fail with an explanation.
- `Planning/PlanLogicTests` - profile validation, limitation rules, calendar, prescription JSON round trip with the engine's
  adjuster, every adaptation rule of section 6, and a property test over random training histories (a load never jumps
  more than 10 %, never rises after a failed or painful session, is always positive).
- `Planning/PlansApiTests` - the API end to end on SQLite: authentication, no plan, creation, only the current week is served
  (and no route returns more), validation, unsatisfiable profile, one active plan, ownership across users, logging,
  load carried into the next session, deload and its audit, pain, invalid logs, alternatives and swaps, and the
  Premium rules (generated plans and adaptation need Premium, manual plans are free, admins exempt).
- `ModelSnapshotTests` guards the migration against the EF model.

## 8. Known limits and next steps

- The plan is a generated draft; it is not a clinical prescription. The disclaimer travels in `PlanView`.
- The week follows the user's time zone (`X-Time-Zone` header, saved profile zone, then `Europe/Madrid`); see "Week order, time zone and retries".
- Intensification blocks (strength plans for non-beginners, second half) change the prescription of the heavy lifts: see "Intensification blocks" below.
- The muscle questionnaire (`TrainingMuscleFeedback*`) is available in the library but not exposed.
- Catalog levels live in the data, not in the engine: see "Catalog experience levels" below. Rows an administrator already
  edited keep their value (the seeder only refreshes untouched rows of a lower seed version), so check them in the admin.
- Advanced plans of five or six long sessions stay well under the time offered: the weekly ceilings per muscle (20 sets)
  are reached first. Automatic splits for five and six days, accessory variety between days and rotation between blocks
  outside strength are unchanged.
- Android screens consume these endpoints (next roadmap item); the admin preview (`docs/admin-planning-preview.md`) keeps
  evaluating the engine against the live catalog and shares the same mapper and generator.

## Order, main lift and beginners (engine 0.43.0)

- **Order.** The first lift stays; then the two-limb compounds, then one-leg work, then accessories, then core. Counting muscle overlap alone had put lunges and split squats before the squat.
- **Main lift in strength.** The session is built around the lift itself (squat, deadlift, bench press, overhead press as the catalog marks them) whenever the profile can do it, declared or not. A variation leads only when the lift is not available.
- **Second exposure.** Without a declared lift, a squat or bench press pattern that is not leading a session also uses the lift itself. The deadlift does not: a second heavy exposure of it costs the most to recover from.
- **Beginners.** The first week of a block does not add a repetition in reserve to the three they already keep. A limit of six exercises a session was tried and withdrawn: in full-body weeks the movement patterns already fill six places, so it removed direct arm work and muscle priorities.

- **General fitness progresses inside its block.** It takes the effort ramp of hypertrophy and strength, trims week 1 as before and, above
  beginner level, adds the last-week sets of the hypertrophy ramp. A product heuristic.

## Week order, time zone and retries (API contract)

- `GET /api/v1/plans/options`: `days` lists the day ids **Monday first** (ISO week, the Spanish convention). The ids are the English names used
  everywhere else in the API and never change; `dayOptions` adds `{ id, isoNumber (Monday = 1), label, shortLabel }` in Spanish and `weekStartsOn` is `Monday`.
  `days` used to start on Sunday (the .NET enum order); clients that render it as received now show Monday first, the values are unchanged.
- A plan week is seven days counted from the plan's start date (not a calendar week).
- "Today" and the current week use the user's IANA time zone, resolved in this order: the `X-Time-Zone` header of the request (invalid values are ignored),
  the zone saved in the profile (`PUT /api/v1/account/time-zone`, or the optional `timeZone` field when creating a plan, which is also saved), and `Europe/Madrid`.
  The app should send `X-Time-Zone: <TimeZone.getDefault().id>` on every plan request.
- `POST /plans/current/sessions/{id}/log` is idempotent: repeating a request whose log is already saved with exactly the same data answers `200` with the saved
  session and `"replayed": true`. A different log for an already logged session still answers `409 session_already_logged`.

## Planned vs performed vs registered (flexible registration)

A session has an **identity and a place in the program** (`PlannedSession.Id`, `sequenceIndex`, 1-based, unique in the plan, in planned-date order);
the planned `date` is only a suggestion. A log records **when the workout happened** and **when it was registered**, separately:

| Field | Meaning |
|---|---|
| `performedAt` (log) | Instant of the workout. Defaults to the registration time. Chronology of all evidence (progression, adaptation, history, "last time"). |
| `performedOn` (log) | Local day of `performedAt` in the user's zone (`timeZoneId` is stored with it, so a later zone change does not rewrite history). |
| `loggedAt` (log) | When it was registered in TRAZO (server clock). |
| `clientRequestId` (request, optional) | Idempotency key: the same key always answers the saved result (`replayed: true`), even if the body differs; the same key on another session is `400`. |

Rules (see `docs/engine-async-split-audit-and-design.md` in the Android repo for the design this belongs to):

- `POST .../log` accepts `performedAt` (optional). It cannot be more than 5 minutes in the future (a smaller drift is clamped to now) nor before the plan's start day (`400`, field `performedAt`).
- There is **no registration window** any more: a session of an active plan can be registered however late and in any order. `session_out_of_window` is still
  returned by swap/alternatives of sessions out of the current and previous plan weeks, not by logging.
- Logging never changes a session's identity or planned date.
- Adaptation reads the history ordered by `performedAt`, with `now` = the newest `performedAt`; cooldowns use the adaptation's `EvidenceAt` (the `performedAt` of the workout that caused it).
- Only **pending sessions after the furthest resolved `sequenceIndex`** can be adapted. Sessions already resolved are never rewritten, and forgotten pending sessions before that point never use up an adaptation.
- A workout **older than another one already saved** is stored and enters the history, but does not apply automatic changes (the report says so in `notes`): the plan was already adapted with newer data.
- Muscle feedback treats every log as its own exposure even when several happen on the same local day.

Migration `20261117100000_WorkoutPerformedAtAndSessionSequence`: `PerformedAt = LoggedAt`, `PerformedOn` = day of `LoggedAt` in `Europe/Madrid`, `TimeZoneId = 'Europe/Madrid'` for old logs;
`SequenceIndex` numbered per plan by (`Date`, `Title`, `Id`); drops the now-redundant `IX_workout_logs_UserId` (covered by the new `(UserId, ClientRequestId)` index). Clients that do not send `performedAt` keep working unchanged.

## What the weight of a set means (`loadMode`)

Every exercise has a `loadMode` (catalog and `exercises[]` of the plan): `External` (the load that is moved: the weight is required),
`Bodyweight` (no load; the app does not ask for a weight), `BodyweightLoadable` (the body plus an optional added load: empty or 0 means
"just my body") and `Assisted` (the weight is the help of a machine; less help is progress). The seed states it (`loadMode` in
`exercise-catalog.json`, absent means `External`, or `Bodyweight` for an `isBodyweight` exercise). The API sends it always: an app
that does not know it ignores it and keeps asking for a weight.

The progression (`TrainingExerciseProgressionEngine.Evaluate`) leaves `External` exactly as it was. For the other modes it reads
every set at a constant load, so repetitions, reserve, pain, recovery and stagnation are judged as for any exercise, and translates
the answer:

| Mode | Below the top of the range | Top of the range, confirmed |
|---|---|---|
| `Bodyweight` | `AddRepetitions`, no load | `AdvanceVariation` (a harder variation or an exercise with load); a weight typed by mistake is ignored |
| `BodyweightLoadable`, no added load | `AddRepetitions` | `IncreaseLoad`: start with the smallest added load there is (no number) |
| `BodyweightLoadable`, with added load | as an external load | as an external load |
| `Assisted` | `AddRepetitions` | `ReduceLoad`: the next level with less help (no number); with no help in use, `AdvanceVariation` |

Failing the minimum of the range twice at the same weight is a review (`HoldAndReview`) for these modes, never a lighter load: for an
assisted exercise a lower number would mean *more* difficulty. Not done yet: raising the repetition range of a `Bodyweight` exercise up
to about 30 before moving on, the chain of variations (`progressesTo`), timed exercises and the user's body weight
(see the Android repository, `docs/design-load-mode.md`).

## Last performance and proposed load

Each exercise of `GET /plans/current/week` carries `lastPerformance` (null when the user never logged it): the date and the completed,
pain-free sets of the latest session with that exercise in any of the user's plans, plus `suggestedLoadKg` and `suggestionBasis`.
The load repeats the heaviest weight of that day (`repeat`). A heavier one (`increase`) is given only when it is known to be available;
otherwise `loadGuidance` says which way (`next_available`, `lower_available` with `suggestionBasis: "lower"` and no number). See
`load-progression.md`.

A session still to be done carries one figure: with a `targetLoadKg`, `suggestedLoadKg` is null. `increaseOnHold` is true, and neither
figure exceeds the last load lifted, while any of these holds (`IncreaseGuard`, shared with the adaptation and the load references of
a new block): pain on a session among the last five; pain or a strong discomfort among the last three exposures of the exercise; a
pause or an automatic deload of the progression in the last seven days; or the session belongs to a deload. A higher target already
stored is not shown while held (a planned deload block keeps what it was generated with); the stored prescription is not rewritten.

One exercise asked in two ranges gets one reading for each, from the workouts done in that range. Without any, work of a range
with more repetitions can be repeated and earns nothing; work of a heavier range proposes no load (`recalibrate`).

## Progress (`GET /api/v1/plans/progress`)

Read-only, built from every completed set the user ever logged (all plans), so it also works with a lapsed Premium and with no plan.
Returns `summary` (sessions total, last 30 days and this week, weekly goal = training days of the active plan, streak of consecutive
weeks with a workout, sets and volume), `exercises` (per exercise up to 30 workouts: heaviest load, reps at it, Epley estimated
one-repetition maximum up to 12 repetitions, volume; `bestEstimatedOneRepMaxKg`, `recordDate` and `newRecord` when the latest
workout beat all earlier ones) and `muscles` with `weekStarts` (last 8 Monday-based weeks; a primary muscle counts 1 per set, a secondary one 0.5).
Weeks and dates use the user's time zone.

## Current block (`GET /api/v1/plans/current/block`)

Returns the whole current mesocycle (at most four weeks, about a month) as `weeks[]` with each week's sessions, prescription and logs,
and `isCurrent` for today's week. It lets the app show the month ahead (volume and intensity per week). Later blocks are still never
served: they do not exist until their first week arrives, so the anti-copy rule keeps holding. Showing the full paid period to annual
subscribers is a product decision still open (it would mean generating blocks ahead, which gives up adaptation between blocks).

## Supersets (manual plans)

A manual-plan exercise may carry `supersetGroup` (a letter A-F). Two or three consecutive exercises with the same letter form a superset:
the app does one set of each in turn and rests after the last. The group is stored beside the engine's fields in the prescription JSON
(like `swappedFromExerciseId`), so the adjuster keeps it; it is returned as `supersetGroup` in each exercise of the week and the block.
Generated plans do not use supersets.

Free accounts (and lapsed Premium) get `lastPerformance` and a proposed load that repeats the last load; the proposed **increase**
(`suggestionBasis: increase`) is automatic progression and is Premium only.

## Editing a manual plan (`PUT /api/v1/plans/current/manual`)

Body as in creation (name, notes, days with exercises and optional `supersetGroup`); `totalWeeks` and `startDate` are ignored because the
plan keeps its length. Only plans with origin `Manual` can be edited (`400 not_allowed` otherwise, `404 no_active_plan` without a plan).
Logged sessions and past days stay as they are; every pending session from today on is replaced by the new routines, so loads
written by the adaptation into those sessions are lost (the user's edit wins). Days dropped from the routine disappear from the
future weeks; a new weekday creates sessions from today on. Free for every account.

The plan keeps its way of scheduling. A **sequence** (asynchronous) plan has no dates or "today": every pending session is replaced,
`days[].day` is ignored and `sessionsPerPeriod` becomes the number of routines sent. Each logged session keeps its place in its
period; the new routines fill the positions of that period that are still free, and all sessions are renumbered (`sequenceIndex`)
in program order. A calendar plan whose request lacks a weekday for a day answers `400`.

## Post-exercise questionnaire (muscle feedback)

`POST .../log` accepts `exerciseFeedback`: an object by exercise id with `stimulus` (`low|adequate|high`), `discomfort` (`none|mild|strong`) and
`preFatigue` (`recovered|loaded`); every field is optional and invalid values give `400`. It is saved with the log for every account
(`workout_logs.ExerciseFeedbackJson`, migration `WorkoutExerciseFeedback`). Only Premium adapts from it, with the engine's
`TrainingMuscleFeedbackAdapter`: one set more for an exercise after two sessions with low stimulus, recovered and no discomfort (below the 20-set
weekly ceiling in every week it reaches, 5 sets per exercise and 3 for strength accessories); one set less, never below two, after repeated high
stimulus with fatigue. Only the exercises that train the muscle as primary have to be answered; mild or strong discomfort reported in any exercise
of that muscle on those days stops the increase. A person with the health consent has to answer "no discomfort"; without it discomfort is never
stored, so its absence does not stop the increase. Each change stays for the rest of the block (never in a deload, whose answers are not volume
evidence either), has a 14-day cooldown per exercise (an added set, also per muscle) and is audited as `muscle_add_set` / `muscle_reduce_set`.
A set the answers took away is not given back by the fatigue rule in that block. The next block starts from its own prescription.
`exerciseFeedback` also accepts `pain: true`, sent for an exercise swapped out during the workout (one still in the session
flags its sets). It holds that exercise like a strong discomfort. The log returns what was answered.

Discomfort never changes an exercise or its sets by itself: mild repeated or strong discomfort adds a note (swap or review
suggestion) to the adaptation report. A strong one also stops every automatic increase of that exercise (load, repetitions, sets).

### Questions about each muscle (engine 0.17.0)

`POST .../log` also accepts `muscleFeedback`: an object by muscle name (the names used in the prescriptions) with `recovery`
(`recovered|justRecovered|notRecovered`, asked before the first exercise of the muscle) and `workload` (`low|adequate|high`, asked
after its last one). Both are optional; an unknown muscle or value is `400`. Stored in `workout_logs.MuscleFeedbackJson`
(migration `WorkoutMuscleFeedback`), exported with the account and with the engine data. `TrainingMuscleAnswerAdapter` reads the
last two sessions of a muscle (completed, never deload), only those trained after the last change of that muscle:

| Both sessions | Change |
|---|---|
| `recovered`, workload `low`, no exercise of the muscle lost performance, no discomfort reported | One set more |
| `notRecovered` or workload `high` | One set less, never below two |
| The same, and performance fell in the latest | One set less without waiting for the 14-day pause |
| Anything else | None |

Performance is read from the logged sets (repetitions plus reserve at the same load and range, as the fatigue rule does). Only the
exercises that train the muscle as primary are changed, and one that also trains a muscle with too much never takes a set. The
ceilings, pain precedence and duration of a change are those of the exercise answers above. Discomfort needs no answer here: the app
asks for it only when there is some. `notRecovered` also counts as "loaded" for the recovery advice and as a fatigue signal for the
longitudinal layer; `workload` counts as an answer there, and `low` as low stimulus. Older apps keep sending `exerciseFeedback`.

### Session recovery without the question

The app that asks about each muscle no longer asks about recovery when the session is finished, and sends no `recovery`.
The adaptation (`SessionRecovery`) then reads it from `muscleFeedback`: an exercise counts as `Insufficient` when a muscle it
trains as primary was `notRecovered`; the session counts as `Insufficient` when such muscles hold at least half of its planned
sets, as `Partial` when they hold fewer, `Good` when none does and `Unknown` without a recovery answer. A `recovery` that an older
app does send (anything but `Unknown`) is used as before. The log stores what was sent; nothing derived is written over it. The
fatigue rule and the muscle answers never take two sets from one exercise for the same workout.

### Shadow carry between blocks (`carry-shadow-1`)

Sets added from the answers end with their block: the next one starts from its own prescription. To judge later whether they should
be carried over, each new training block of a generated hypertrophy plan stores in its generation snapshot (`shadowCarry`, snapshot
schema 2) what the last training block would hand on: per muscle, the net sets the answers added or removed, and a proposal of at
most two, zero when performance fell in two or more weeks or pain was recorded. **Nothing reads it to build a plan.** It travels with
the engine data export.

From `carry-shadow-3` a fall is counted as the longitudinal layer counts it (`BlockAssessor.IsDeclining`: a change of -3 % is a fall) and only in valid, non-deload
periods (`BlockAssessor.ValidPeriods`); pain is still counted in every period. `carry-shadow-2` used '< -3' and counted every period, so its
`decliningPeriods` differ from the new ones exactly at -3.00 % and where partial or excluded weeks fell. Each stored trace names its own
`policyVersion` and is not recomputed. Only this stored figure changed: no decision of the plan reads it.

## Exercise roles (engine 0.32.0)

Every exercise of a generated session stores its `role`: `PrimaryLift` (the lift a strength session is built around, at most one),
`StrengthDevelopment`, `MuscleDevelopment` or `Complementary`. It is decided when the session is filled, from the goal, the movement
pattern and whether it is the slot the session is built around (still the one the slot planner puts first), and never worked out again
from the position: reordering a stored session changes neither the role nor the sets, repetitions, reserve or rest. The approach ramp of
heavy work belongs to the primary lift: another exercise with a role gets none, even if the user edits it down to a heavy dose.
Absent in sessions stored before, in the user's own plans and in exercises the user adds; those keep being read by their dose.

**Approach sets still depend on the order:** the sets of a cold muscle are given to the first exercise that trains it, so reordering
can move them. Accepted as it is.

**Main lift of a strength session.** The first of squat, hinge, horizontal press, overhead press and row that the profile can load
heavily and that has not already opened another session of the week. A vertical pull never leads. So a row leads a session that
also has a press only when that press cannot take heavy loads (dumbbells; a shoulder limitation that removes the barbell and Smith
presses) or a press already leads another day; where nothing can be loaded heavily, the order of the session template decides.
The press is not promoted to 3-6 repetitions to avoid it. Whether a dumbbell or machine press should count as apt is pending
professional review (INC-001).

Whether an exercise suits leading a strength session (`StrengthAptitudes`) is a concept of its own, apart from the role and from the
selection score. **It is only partly resolved (F2-02):** unless an exercise states its own aptitude, and none does yet, it follows the
equipment (a barbell or a machine is high), so the inverted rows are still high because their bar counts as a barbell. Values per
exercise belong to the catalog metadata, with their validation criteria and migration, as a separate change.

The compounds of the main hypertrophy patterns (squat, hinge, pushes and pulls) rest 120 s wherever they are in the session
(provisional); before, the first heavy one of an experienced user rested 150 s. For an exercise whose catalog entry states no
repetition range, that first one now takes 8-12 as the others do (it was 6-10); every exercise of the seeded catalog states one. The week is still planned with those 150 s and the 120 s are written once it has its sets: sets, accessories and weekly
volume are the same as before and the session is shorter. Turning the freed time into sets made sessions that fitted run over, because
the duration the person is told also counts approach sets and one-sided work, which the allocation does not. Revisit it when the
allocation uses that duration (phase 5). Techniques and supersets are also decided with the 150 s, so the time is not used by them
either. `PlanningMinutes` is therefore the estimate the plan was decided with and can be a little longer than the written routine.
Single-leg work, accessories (including what is added in an accessory slot) and core keep their own, shorter rests.

**Dense programs rest the same** (decided on 2026-12-11): no exception for them. Measured over 17280 of their sessions (first block,
second block and deload), the only change is 150 -> 120 s: same exercises, sets, supersets, volume and `PlanningMinutes`, and no
session is longer. The shown time of some gets 1 minute shorter than the program's minimum: in weeks 3 and later of the intermediate
program, 15 -> 20 of 2592 sessions in the first block and 356 -> 416 of 3456 in the second; the advanced program has none in either
(845 -> 855 of 864 deload sessions, which were short already). How dense sessions estimate their time is still open and is a separate
matter. The heavy lift that opens a session is never part of a superset, so rests between rounds do not change.

A block generated before 0.32.0 keeps the earlier rules, without roles, when its sessions are generated again because the
training days change. Every block generated from now on, also the next one of a plan that already exists, uses the new rules.

**Left for the next change of Block 1:** replacing an exercise does not yet give it a prescription or a role of its own, it keeps those
of the one replaced (also when the substitute does not suit that role).

## Intensification blocks

For a block whose phase is `intensification` (only strength plans of non-beginners get one, in the second half), `IntensificationPhase` (Application layer, not the
shared engine) rewrites the generated prescription: lifts worked in 6 repetitions or fewer move to a lower range (floor 2; for example 3-6 becomes 2-4), the
target RIR drops by one (never below 1), rest grows 30 s (max 300 s) and the target load, when there is one, follows the range with the Epley ratio (capped at +8 %,
rounded to the load increment). Accessories keep their volume and range. Double progression and the adaptation work on the new range unchanged.

## Preparation for newcomers and returners (`readiness`, `longBreak`, `preparationWeeks`)

`POST /api/v1/plans` accepts `readiness` (`Regular` by default, `New` or `Returning`), `longBreak` (only for `Returning`: the break lasted three months or more) and
`preparationWeeks` (1 to 4). `GET /api/v1/plans/options` announces them in `preparation` (the starting points, the limits, the suggestions and `minimumWeeksAfter`).
The first weeks of the plan are then a phase of type `preparation`, named "Preparación" ("Preparation"), the tune-up before the plan proper (accumulation, intensification, deloads).
What the literature supports and what is a product decision is in [preparation-evidence.md](preparation-evidence.md).

- **Weeks.** `New` suggests 2. `Returning` suggests 2, or 3 with `longBreak` (the client sends the weeks it suggested; the server default follows `longBreak`). The user may change it
  within 1 to 4. The preparation is part of `totalWeeks`, and at least `minimumWeeksAfter` (4) weeks must remain after it, or the request is rejected with a `preparationWeeks` error.
  `Regular` with `preparationWeeks > 0` is rejected too; `longBreak` on `Regular` or `New` is ignored.
- **Macrocycle.** `MacrocyclePlanner` builds the plan proper as if it started when the preparation ends (deloads, and the intensification half of a strength plan,
  are laid over the remaining weeks only) and puts the preparation phase in front. Phase numbers are renumbered; the end date does not change.
- **Prescription.** The engine generates the block as accumulation and `PreparationPhase.Apply` lowers it (the same pattern as `IntensificationPhase`; the shared
  engine is untouched). Exercises, equipment, muscle priorities and repetition ranges are the engine's; no techniques are applied. Three profiles, by the starting point, the level
  and the length of the break (`PreparationPhase.ProfileFor`):

  | Profile | Who | Volume first -> last week | Reserve (RIR) |
  |---|---|---|---|
  | `novice` | `New`, or `Returning` with level Beginner | 50 % -> 75 % | 4, 3 in the last week |
  | `experienced-long-break` | `Returning`, Intermediate or Advanced, `longBreak` | 60 % -> 85 % | 4, 3 in the last week |
  | `experienced-short-break` | `Returning`, Intermediate or Advanced, no `longBreak` | 75 % -> 90 % | 3 |

  The volume is linear between the two ends. The sets of a session are scaled **as a whole** (ties round down) and taken from the exercises with most sets, the last first on a tie,
  never below one set per exercise: scaling each exercise on its own left, e.g., two-set exercises untouched at 75 %. The reserve is never lower than what the engine already asked, and
  the estimated duration of the session is recomputed with the sets. A session of few exercises with one or two sets each cannot go below one set per exercise: the floor wins.
- **Adaptation.** What lowers the dose stays on in a preparation (fatigue and recovery rules, deloads, pain, the reduction of a set from muscle answers, easing back in after an absence,
  load progression of the double progression). What raises the dose does not: no set is added to a muscle from the answers of a preparation, neither inside it nor in the first blocks
  after it (those answers are left out of the evidence for an addition; fatigue and discomfort answers still count). `restore_sets` can only give back a set that was taken, never above the dose.
- **Learning.** The preparation is a deliberate low volume, so the longitudinal layer learns nothing from it: no proposal is made for a preparation block and its weeks
  are observed as `excluded` with reason `preparation`. The block after it eases in like one after a deload.
- **Transition.** No second phase: the first block of the plan proper starts from where the engine starts any block that comes after a lighter one. Measured in the tests, its
  first week is at about the volume of the last week of the preparation and at most 1.5 times it.
- **Storage.** `training_plans.Readiness`, `PreparationWeeks` (migration `PreparationPhase`) and `LongBreak` (migration `PreparationLongBreak`), both additive with defaults.
  Plans that exist keep `LongBreak = false`; their sessions are already generated and do not change.

**None of the figures is a guideline.** The literature supports the direction (little volume at the start, whole-body work two or three days a week, moderate loads, staying
away from failure while the reserve is poorly estimated, and a gentler start for a newcomer than for a lifter who comes back) and gives no number of weeks, percentage of
volume or reserve; those are product decisions. The 48 hours between sessions of the same muscle are not enforced: the days are the user's.
Known limits: the loads of somebody who comes back come from their last recorded sessions, whatever their age, so a long break is not yet discounted in them (the reserve of 3-4 and the
engine's load progression are what protect the first sessions); the weeks do not take the frequency into account; the break is asked as short or long.

## Next session and recovery (`GET /api/v1/plans/current/next`)

The backend decides which session the user should do next; clients only show it.

- `session`: the first **pending** session in program order (`sequenceIndex`), whatever its planned date. A session logged out of order does not move the program. `null` when nothing is pending (plan finished) or the plan is locked (`locked: true`).
- `position`: `period` (plan week; in the asynchronous mode it will be the cycle), `sessionInPeriod`/`sessionsInPeriod` and the block (`mesocycle`).
- `overdue`: pending sessions whose planned date has passed. They can still be registered (there is no window) and are never skipped automatically.
- `schedulingMode`: `Calendar` or `Sequence`. `IPlanTimeline` (`CalendarTimeline`, `SequenceTimeline`) answers "which is next / what is late"; the engine itself (generation, prescription, progression, adaptation) is shared by every mode.
- `availability` (**Premium**; without it `availabilityLocked: true` and `availability: null`): `state` `Ready | Caution | Wait`, `availableAt`, `reasons` (Spanish, naming the muscles) and `alternatives` (later pending sessions that are ready now). It is advice: it never blocks logging.

`RecoveryAdvisor` (application layer, not the shared engine) works per muscle, not with a fixed rest: effective sets (primary and meaningful secondary muscles 1, incidental ones 0: the engine's own definition, the same as the generator and the load chart) over the last 6 days of the user's workouts, weighted by proximity to failure (RIR), scaled by experience, and lengthened by insufficient/partial recovery, session RPE >= 9, pain and "loaded" pre-fatigue answers. Window = `24 h + 5.5 h x weighted sets`, capped at 120 h; a muscle with fewer than 2 effective sets is not counted, and a pending session only counts muscles it trains with at least 3 effective sets. `Caution` = at most 12 h short. The coefficients are product values (constants in `RecoveryAdvisor`) to be tuned with real data.

## Asynchronous split (`schedulingMode: "Sequence"`)

A plan advances either by calendar weeks (`Calendar`, the default and every existing plan) or by the order of its sessions (`Sequence`): the user trains on whatever days suit them and the program continues from the session that follows the last one resolved. It is not a calendar plan without days: the **same engine** (generation, selection, prescription, progression, adaptation, recovery) runs for both, and only the answer to "where am I / what is next" changes (`IPlanTimeline`: `CalendarTimeline`, `SequenceTimeline`).

- **Creation**: `POST /plans` with `schedulingMode: "Sequence"` and `sessionsPerPeriod` (2-6, the sessions of one rotation); `trainingDays` must not be sent. Manual plans (`POST /plans/manual`, free) accept `schedulingMode: "Sequence"` too: the routines are a rotation in the order given and `day` is not needed. `GET /plans/options` announces `schedulingModes` and the allowed `sessionsPerPeriod`. The mode is chosen at creation and does not change afterwards (archive and create another).
- **Period**: the plan's unit of progress is the *period* (`weekNumber` in the responses): a week in a calendar plan, a **cycle** (one pass through the rotation) in a sequence plan. `totalWeeks` is the number of periods. Phases and blocks (mesocycles of at most 4 periods) are ranges of periods (`startPeriod`/`endPeriod` in `phases`), so the macrocycle structure is identical in both modes; the dates exist only in calendar plans.
- **No dates**: in a sequence plan `date`, `day`, `weekStart`, `weekEnd`, `endDate` and the phase dates are `null`; `sequenceIndex` is the identity and order of every session. Clients must treat those fields as optional.
- **Position**: the current period is the one of the first pending session; the plan is finished only when every period has been generated and every session resolved (done, partial or skipped). The clock never moves it. A block is generated when the previous one is resolved.
- **Deloads and blocks follow progress**: a deload cycle is reached by resolving the cycles before it, never because weeks passed. The reactive deload (fatigue) still exists; its window is the next rotation of sessions (`sessionsPerPeriod`) instead of 7 days.
- **Registration**: identical to the calendar mode (see "Planned vs performed vs registered"): any pending session can be logged at any time and in any order; a log older than newer ones already saved never changes the plan.
- **Next session and recovery**: `GET /plans/current/next` returns the first pending session of the rotation, never any `overdue`, and (Premium) the recovery advice with ready alternatives, exactly as in the calendar mode. `reentry` appears after 21 days without training: the plan stays where it was and suggests easing back in (informational; it does not rewrite the plan).
- **Compatibility**: migration `20261117150000_AsynchronousSplit` (existing plans become `Calendar`; `sessionsPerPeriod` from their training days; phase `startPeriod`/`endPeriod` back-filled from the dates; dates become nullable). `PlanView`, `SessionView`, `WeekView` and friends only gain fields or turn some dates nullable (always present in calendar plans). Android must read the new fields before offering the mode.
- Fixed on the way: a block generated for an already tracked plan was saved as an UPDATE of an existing row and failed, so the second block of any plan could not be generated; it is now added explicitly.

Not yet: the calendar plan's "recolocar plan desde hoy" after a week without logs, and an automatic lighter first session on re-entry.

## One engine, two scheduling policies (engine 0.11.0)

*Audit that led here.* The first sequence mode (PR #77-#80) reused the calendar engine with synthetic weekdays: every period was generated as an independent week, so the split **restarted at each period** (with 3 sessions of upper/lower the user would have trained upper, lower, upper on every period), only the combinations a calendar week supports were allowed (no upper/lower in 3 or 5 sessions, no push/pull/legs in 4, no full body in 5 or 6, no automatic split in 5 or 6), and the plan report and the load chart called a group of sessions "a week". A week, a rotation and seven days were three different things sharing one name. The engine itself (selection, prescription, progression, adaptation) was already common and stays so; what changed is what it plans *over*.

### The generation unit

The engine plans one **unit** of sessions at a time and then lays it out over the periods of the block (`GenerationUnit`, `TrainingSessionRotation` in `Trazo.Training/Engine`):

| | Calendar plan | Sequence plan |
|---|---|---|
| Unit | one week: the split's list for the training days | one **cycle**: the closed list of K sessions of the split (full body A/B = 2, upper/lower A/B = 4, push/pull/legs A/B = 6) |
| Nominal weeks of the unit | 1 | K / N (N = sessions per period = the user's habitual sessions in seven days) |
| Laying out | the unit repeats every week | session number `p` of the plan is `cycle[p mod K]`; the period only groups N consecutive sessions |
| Start | week 1 | `StartPosition` = number of sessions the plan already has, read from what is persisted (`SequenceIndex`), never from a stored counter or the clock |

The calendar case is the sequence machinery with K = N and one week per unit, so there is **one code path**. `ClassicalPlanGoldenTests` pins 1,188 classical plans (every goal, level, supported split and day count, three equipment sets, block / deload / second block / limitations) by hash: the refactor changed none of them. The classical restrictions are untouched (`IsSupportedWeekly`: full body 2-4, upper/lower 2 or 4, push/pull/legs 3, 5 or 6, automatic 2-4).

Sequence plans accept full body 2-6, upper/lower 2-6, push/pull/legs 3-6 and automatic 2-6 (`IsSupportedSequence`, announced by `GET /plans/options` in `splitSupport` so clients do not rebuild it). Automatic picks full body up to 3 sessions, upper/lower for 4 or 5 and push/pull/legs for 6 (a product choice). When a period holds exactly one split (full body 2, upper/lower 4, push/pull/legs 6, automatic 2 or 4) the sequence plan is identical to the calendar plan (tested).

Odd divisions simply fall out of the rotation: upper/lower in 3 sessions reads `U L U | L U L | U L U` across periods; push/pull/legs in 4 sessions ends its first block on "Empuje B" and the next block (the deload) starts with "Tracción B". There is no restart at a period, a block or a deload.

### Volume: five different things

The allocator, the accessory selection and the quality report plan against **weekly** targets. A cycle spans K/N weeks, so the allocator measures the volume of the unit divided by `weeksPerGroup` (K/N) and one added set counts for N/K of it; with one week per unit nothing changes. Every ceiling stays weekly (20 effective sets, per-exercise limits, time per session). When the minimum dose of the exercises alone exceeds a ceiling (full body six times a week) the plan carries the usual review warning instead of hiding it.

| Quantity | Where | Meaning |
|---|---|---|
| Volume per session | prescription / log | sets of one session |
| Volume per rotation (period) | `weeks[]` of `GET /plans/current/load` | sets of the sessions of a period; `periodKind` says `Week` or `Rotation` |
| Exposure | `LoadMetrics` | a workout that works a muscle with at least 2 effective sets |
| Dose per seven days, prescribed | `rolling.prescribedPer7Days` | the current block divided by the nominal weeks it spans |
| Dose per seven days, real | `rolling.actual` | effective sets and exposures of the workouts of the last seven real days (`performedAt`) |

Five sessions done in six days and the same five done in ten days have the same volume per rotation and a different real dose: the dose is computed from instants, never from a period number (`LoadMetricsTests`). `rolling.observedSessionsPer7Days` is the pace between the user's workouts of the last 28 days and is **null** with fewer than four workouts or less than five days between the first and the last: the evidence does not support a number, so none is shown. It describes the recent past; it does not say the user is still training. Sets are counted as the generator counts them (the engine's effective muscles: primary plus meaningful secondary, each at 1), so the planned and the real dose are comparable and the 20-set review ceiling applies to both; it is a planning convention and not a measurement of stimulus.

Why not a moving window for the *plan*: the plan has to be generated before it is executed and the engine's targets are weekly, so the plan is balanced per cycle at the nominal cadence; the real dose is measured after the fact in a window of seven real days. Rotations were rejected as the unit of *measurement* (they are not time); exposures alone were rejected (they ignore sets).

### Recovery: hard constraints, soft advice

- Hard (the engine enforces them while generating, in both policies): session time limit, per-exercise set limits, the weekly ceilings, level, equipment, exclusions, limitations, one exercise at most once per session, the classical split and day combinations.
- Soft (never prevents logging): `RecoveryAdvisor` reads the **instants** of the workouts, the effective sets per muscle weighted by proximity to failure and by what the user reported, and answers `Ready / Caution / Wait` with `availableAt` and alternatives. A period number is never a substitute for elapsed time, and the user can alter the order whenever they want. The coefficients are product values to tune with real data; no physiological model is claimed.
- The cadence does not change the rule: it already depends on real elapsed time, so a user who trains every other day and one who trains daily get different answers from the same rule.

### Progression

Progression is per exposure: the double progression, the load references of the next block and the adaptation rules read the logged sets ordered by `performedAt` and never the period or the week of the calendar. A sequence plan's blocks, deloads and end are reached by resolving sessions, so progression cannot advance because time passed. A calendar plan keeps its documented behaviour (the next block is generated when its first week arrives). A skipped session is resolved without being an exposure; sessions logged out of order enter the history without applying automatic changes that newer data already superseded (see "Planned vs performed vs registered").

### Execution state

No new table: the state is derived from persisted facts. The last resolved session, the next pending one (`/current/next`), the rotation position (`(sequenceIndex - 1) mod K`), the real instants and the exposures come from `planned_sessions` + `workout_logs`; a stored copy would only be a second source of truth that can drift (a counter on the plan would break as soon as a session is edited or a block is regenerated). The generator receives the position as an argument.

### Compatibility

No schema change and no migration. Plans already created keep their sessions untouched; a sequence plan created with the previous version continues its rotation from the number of sessions it has (for a split whose period held a whole split nothing changes). Contract changes are additive: `PlanOptions.splitSupport`, `PlanLoadView.periodKind` and `.rolling`. `WeekNumber` keeps its column and name and means *period* (documented since the asynchronous split). Android reads `periodKind` to say "cycle" instead of "week" in the load chart; older apps ignore the new fields.

### Alternatives considered

- *One generation per period with the cycle offset* (each period an independent week of N sessions of the rotation): rejected, because the weekly volume targets would be judged on `U L U` and `L U L` separately and always miss.
- *Allocate a whole block as one group*: rejected, it moves sets between periods arbitrarily and breaks the intra-block ramp.
- *A persisted rotation index on the plan*: rejected (see Execution state).
- *Scale every target and ceiling by K/N inside the allocator*: rejected for the same result with many more edits; normalising the measured volume leaves every weekly constant as it is.
- *Keep two generators*: rejected by the brief; the calendar plan is the K = N special case.

### Known limits

- A cycle of K sessions at N sessions per seven days assumes the user trains about N times a week. A user who trains much less gets a lower real dose (visible in `rolling`) but the plan is not rewritten: no correction factor is invented. Adapting the *prescription* to the observed pace is the next step and needs real data.
- Sequence plans of full body in 5 or 6 sessions per period work the same muscles very frequently; the minimum dose of the exercises can exceed 20 weekly effective sets, which the plan reports in its warnings.
- The calendar allocator breaks ties by session order and a Sunday sorts first (enum order). This predates the refactor, is pinned by the golden test and was left alone on purpose.
- `TrainingProgramQualityReport.WeeksPerGroup` was added to the engine: DietoExpress does not have it yet (see `docs/shared-engine-package.md`).

## Coming back after time away: reschedule and re-entry

**Reschedule from today** (calendar plans). When the pending program is at least a week behind the calendar (the first week that still has something to do is before the current week), `GET /plans/current/next` returns `reschedule: { weeksBehind }`. `POST /api/v1/plans/current/reschedule` then moves the **pending** sessions forward by whole weeks, so every session keeps its weekday and the first pending week becomes the current one: `{ weeksShifted, sessionsMoved, startDate, endDate }`. The plan's start date, the phase dates and the end date move with it (the plan lasts the same number of weeks; it ends later). Sessions already done are never rewritten. The days moved are stored in `ScheduleShiftDays`, so a workout of the skipped days can still be registered (`performedAt` may be as early as the original start). Repeating the call changes nothing (`weeksShifted: 0`). Sequence plans have no calendar: `400 not_allowed`. Every move is stored in the audit (`reschedule`).

**Lighter first session** (all plans, Premium; adaptation is Premium; since the strategies below it is graded, see "Sessions not done"). After 21 days without training (since the newest real workout, not an omitted session), reading `GET /plans/current/next` makes the next session lighter on its own: one set less in every exercise and one more repetition in reserve (the engine's own `TryReduceSets` and `TryRaiseReserve`, so the usual rules give the sets back after clean sessions). It happens **once per absence**: the audit row `reentry` has `EvidenceAt` = the last workout and a unique index lets only one request apply it, even if two reads arrive at once. A deload session is left alone. `reentry` in the response says `applied` and carries the message; without Premium the message advises it and nothing is changed. As with generating a block when the week is read, this read has that effect on purpose, so the session the app shows is the session stored.

## Sessions not done: shift, omit, ease back, rebuild

A session not done is not a volume problem. Four different things can happen and the engine keeps them apart; `AdjustmentAdvisor` (pure, `Trazo.Application/Planning`) picks the one that fits the real state and `GET /plans/current/next` returns it as `adjustment` (`strategy`, `reason` code, `message`, `easeBackSessions`, `canReschedule`, `suggestSkip`, `canSkip`). Nothing is stored for it: it is read from the sessions, the logs and the clock.

| Strategy | When | What happens |
|---|---|---|
| **Continue / shift the queue** (default) | A one-off miss, any cause | The late session stays pending and is the next one; every later session keeps its order and prescription; nothing is marked done, nothing is duplicated or lost. In a sequence plan this is the whole mechanism (no dates, the week never restarts it). In a calendar plan the late sessions are done first; `reschedule` (below) moves the dates once the program is a week behind. |
| **Shift the calendar** (`Shift`) | Calendar plan, pending program at least one whole week behind | `canReschedule`: `POST /plans/current/reschedule` (unchanged). The plan ends later; no session is lost. |
| **Omit** | Only the user decides, `POST /plans/current/sessions/{id}/skip` `{reason, notes}` | See below. The advisor only *suggests* it (`suggestSkip`: a calendar plan with 2 or more late sessions inside the current week, where recovering the oldest no longer makes sense). |
| **Ease back** (`EaseBack`) | 21 to 41 days without training: the first session back is lighter; 42 to 83: the first two | One set less in every exercise and one more repetition in reserve (Premium; free users get the advice). Once per absence and session: each session carries `easedBackFor` (the instant of the last real workout), so reading `/next` again, or an omission in between, never eases twice. The row `reentry` of the audit holds the number of sessions eased. The absence growing from 21 to 42 days eases the second session too, without touching the first again. |
| **Rebuild** (`Rebuild`) | 84 days or more without training, or 3 omitted out of the last 5 resolved sessions | A suggestion, never an automatic rewrite: create a new plan with the current profile (archive and create). The first sessions back are still eased for whoever keeps the plan. |

**Omitting** (`skip`) is free. The session is resolved as `Skipped` with a log without sets (the history keeps it), so it is **not an exposure** (no progression reads it, the double progression and the load references ignore it), it is **not training** (the absence clock reads the newest workout that was not `NotCompleted`, so omitting yesterday does not hide a three-week absence) and it does not touch the rest of the program. `reason` is Time, Fatigue, Equipment, Motivation, Illness or Other (empty = Other). A reason of agenda (Time, Equipment, Motivation, Other) changes nothing else; a **physical** one (Fatigue, Illness) goes through the usual adaptation (Premium), exactly like a session logged as not completed for that reason. Every omission writes an audit row `skip` with its reason. A session already resolved answers `409`; a second identical request cannot omit twice.

Decisions and limits:

- **Recovery stays advice.** `availability` (Premium) says whether the next session is `Ready`, `Caution` or `Wait` and offers ready alternatives; no strategy blocks logging, and a late session is never reordered mechanically. Free accounts get the queue but not the recovery advice.
- **No redistribution of the missed sets.** The adaptation after every logged session already rebalances with conservative rules; moving the sets of a session not done into others would add volume that nobody planned, so it is deliberately not offered.
- **No fixed deadline.** A plan has no end date the user must hit, so "the block must end on a date" is not a case: rescheduling lengthens the plan and omitting is the way to shorten the queue.
- The thresholds (21, 42, 84 days; 3 of 5 omissions; 2 late sessions) are product values (constants of `AdjustmentAdvisor`) to tune with real data.
- Load targets are not reduced after an absence: the lighter sessions rely on one set less and one more repetition in reserve, and the usual rules restore them.

## What the engine adjusted, in view (`GET /api/v1/plans/current/adaptations`)

The plan is recalculated **after every logged session**, not at the end of the block: `AdaptAsync` rewrites the pending sessions after the last one resolved (up to 40, in the same block and the next ones already generated). Automatic adaptation is Premium; omissions and moves are for everyone. Everything the engine decides is stored in `plan_adaptations` and shown:

- `entries` (newest first): `kind`, `summary` (one line with the numbers: "Una serie menos en Press banca en las próximas 3 sesiones."), `explanation` (the engine's reason), `exercises` (id and name), `sessionsChanged`, `changed`, and the session that caused it (`sourceSession`, `sourceDate`). Kinds: `reduction_sets`, `muscle_reduce_set`, `muscle_add_set`, `restore_sets`, `raise_reserve`, `deload`, `hold_progression`, `load_update`, `reentry`, `reschedule`, `skip`, `review`.
- `review` is a session the engine read and **left as it was** (`changed: false`): the user sees that it looked and why it kept the plan. It is written only for the newest evidence (a late log never decides anything).
- `load_update` records a target load that changed (`Carga objetivo de la próxima sesión: 62.5 kg. ...`): the engine raised or lowered it, or it differs from what the logged session asked for. Writing the load just used into the next session is kept in the audit as `load_carry` and is not listed, nor returned as applied.
- Totals: `reviews`, `changes` (decisions that changed sessions), `sessionsAdjusted`; `automatic` is false when the account has no automatic adaptation (then only omissions and moves appear).
- Texts follow `Accept-Language`; every new sentence has its entry in `EnglishCatalog`.
- **How long they last.** The adjustments belong to the plan: archiving it or creating another leaves them out of the screen (they stay stored for the history and to tune the engine). Inside a plan, `scope=block` (default) shows the block in progress (the one of the first pending session) and `scope=plan` every block; `planChanges` and `hasEarlier` tell the client there is more. An adjustment is in a block when the workout that caused it is; the ones with no workout (absences, moves) belong to the block when they happened after the last workout of an earlier block.

**Estimate from several sessions** (Premium). `LoadEstimation` takes the best estimated maximum (Epley with the reserve reported) of up to the last three sessions of the exercise, weighted 3:2:1 from the latest. It needs two sessions with usable sets. When it comes out **below** the heaviest load last used, the view says `lower_available` without a number: an estimate is not a weight somebody has, and it never raises a load (`load-progression.md`).

## Language (`Accept-Language`)

The plan API (`/api/v1/plans/**`, including the review conversation) answers in the language of the request: **Spanish by default**, English when the first language the client asks for (by quality) is `en`. The app should send `Accept-Language: <device language>`; anything missing, malformed or unsupported is Spanish, so no existing client changes. There is no stored preference yet.

What is localized: error `detail` and validation `errors`; the disclaimers; the titles, phase names and objectives of **generated** plans (the words of a manual plan are the user's and are never translated); the exercise names (English from the catalog's `NameEn`, read per request); the adaptation reports (explanations, applied changes and notes, including the engine's); the recovery reasons and the re-entry message; the day labels of the options.

How: the Spanish text is the key (`Localizer` + `EnglishCatalog`, sentence by sentence, with `{0}` placeholders for interpolated values), so `Trazo.Training` — the engine shared with DietoExpress — is **not touched** and keeps writing Spanish; its messages are translated at the boundary. Recovery reasons are written natively in both languages (`RecoveryAdvisor`). A text with no entry stays Spanish (never an error); the API tests of the English flows fail if any Spanish leaks (accents and common words), so **when a message changes, add its entry to `EnglishCatalog`**.

**Every app-facing endpoint** now follows the same language, not only the plans API:
- A middleware sets the language of every request. `ProblemDetails` (all `Results.Problem` / `Results.ValidationProblem`, through `AddProblemDetails`) and the `{ error, message }` bodies (`ApiErrors.BadRequest/Conflict/Json`) are put in it on the way out. Texts were written in Spanish in some places and in English in others (the authentication errors), so the catalog works **in both directions**: a Spanish request gets Spanish for the English-written ones too. A text with no entry is returned as written.
- E-mails (verification, reset, invitation, account deletion, SMTP test) are built with the language of the request; the account-deletion web pages follow the browser's `Accept-Language`; the exercise filter labels (`GET /exercises/options`, which now varies on `Accept-Language`) come in both languages.

**The user can choose the language** (`PUT /api/v1/account/language` with `es`, `en`, any other language the Android app is translated into (`ca`, `gl`, `eu`, `pt`, `fr`, `it`, `de`, `nl`, `nl-be` (Flemish), `da`, `nb`, `sv`, `fi`, `pl`, `cs`, `sk`, `sl`, `hr`, `sr`, `bs`, `mk`, `ru`, `el`, `tr`, `ar`, `zh`, `ja`, `ko`; the API answers those in English until its texts are translated, and the app sends `Accept-Language: de, en;q=0.8` for the same reason), or empty/`auto`; stored in `users.Language`, reported in `GET /account` and `GET /auth/me` as `language`). On a signed-in request the chosen language **wins over the header** (one small lookup per authenticated request); with `auto` the header decides, as before. E-mails to a known user (verification, reset, account deletion) and the review notifications (push title/body and e-mail) go out in the language they chose; with no choice, e-mails use the language of the request and notifications Spanish (the app also translates a notification from its `kind`). A user who changes language on one device changes it for all.

Not localized: the admin console texts (operator-only: overview insights, admin plan-review messages), the audit trail (`PlanAdaptation.Explanation`), the stored `SelectionRationale`, engine messages that do not reach the app, and push notifications (they need the user's own language, not a request's).

## Engine 0.11.1: chest/back balance and one definition of "effective set"

A review of 20 plans generated from the real exercise library (calendar and sequence) found the chest at the bottom of its range while the back was above it (upper/lower: about 10 chest sets against 16 lats and 13 upper back). The cause was in accessory selection: the lats had a direct accessory reserved when they were under target and the chest had none, and a press is limited to five sets, so nothing else could raise the chest. The chest now gets the same first call (`prioritizeChestAccessory`). In that plan the chest reaches 13 effective sets (its target) and no other muscle moves out of range. It changes 698 of the 1,188 pinned classical plans (every goal; one accessory per week where the chest was under target); `ClassicalPlanGoldenTests` was regenerated on purpose and `PushPullBalanceTests` judges the result against the real catalog (chest at least 10 sets and at least 0.65 of the lats; it fails on 3 of 10 layouts without the change).

`LoadMetrics` now counts a set for every muscle the engine itself considers stimulated (`TrainingStimulus.EffectiveMuscles`: primary plus meaningful secondary, each at 1) instead of weighting every secondary muscle at 0.5. The old weighting inflated shoulders and upper back (24-33 "weighted" sets) because shrugs and every press were counted; planned and real dose now use the same definition as the generator and the same 20-set review ceiling.

Reviewed and left as they were, with the reason: the selection of exercises (Smith press, leg press, hex-bar deadlift) comes from the catalog's curated priority, which the engine corrects but does not override; shorter leg sessions are the result of reaching the weekly targets with fewer exercises; rest periods of 120 s for 8-12 repetition compounds are at the lower end of what is recommended and raising them lengthens every session estimate; the knee limitation stays an exclusion list of lunges and single-leg work because squats cannot be dropped (see decision 6).

## Indirect stimulus coverage

A secondary muscle counts as a set only where the catalog says the contribution is meaningful (`effectiveSecondaryMuscles`, binary: it
counts a full set or nothing; it is a planning convention, not a measurement). Prescriptions carry the decision
(`effectiveSecondaryMuscleGroups`); sessions stored before are completed from the catalog when read. Every seed exercise is
reviewed (`metadataReviewed`) and states these fields, and a test fails otherwise. Nothing is deduced from exercise identifiers: emphasis
and injury exclusions (`limitationAreas`) are catalog data too, and a test forbids exercise ids in the code. `inverted-row` counts biceps like its bent-knee sibling;
`rowing-machine` has no meaningful secondary (decisions per exercise: `exercise-review.md`). A graded model (fractions of a set) was not introduced: there is no
evidence base in the product to calibrate the fractions.

## Ready-made programs and their sheet

The sheet of a ready-made program and the plan it starts are generated with the same seed (`ProgramLibrary.Seed`), so the exercises shown
before accepting are the ones received. They can still differ when what the person declares differs from what the sheet assumes: the sheet
is drawn at the program's lowest level and shows week 3, after the introductory weeks with fewer sets. Plans created before this keep their
own seed.

## Selection and replacements (engine 0.37.0)

Selection reads the muscle functions of the catalog only where the set count of a muscle cannot tell two exercises apart. No function
has a weekly quota and nothing adds sets for it.

- **Shoulder isolations.** A shoulder isolation that is not one of the reserved lateral exposures goes first to a part the week has not
  trained: lateral, then rear, then front (the front counts the partial work of the presses). The slot of an emphasized muscle is not
  reordered. A face pull (upper back and shoulders) is outside this rule, but on a tie it does not go into a session that does not
  train the upper back (a pushing day).
- **Hinge in hypertrophy.** The first hinge of a week takes one that trains the hamstrings directly (Romanian deadlift, good morning)
  over one that also extends the knee. It does not apply to a declared lift, to a plan whose previous block used another hinge (so its
  loads go on progressing), to hinges far down the usual order, or when it would cost the quadriceps three or more weekly sets.
- **Hip thrust and bridge.** With glutes emphasized they may enter as an accessory in the slot of the emphasis, next to the hinge and
  never in its place. They are not mandatory and no other plan takes them there.
- **Equipment among equals.** Machines, cables and dumbbells tie on an isolation exercise; equipment few gyms have (plate-loaded
  lateral raise, GHD) loses ties. It is never ruled out.
- **Strength.** Selection of the lifts is unchanged.

A replacement is ordered by muscle overlap, then usual exercises, then the fewest direct functions lost, then (on an isolation exercise) those that take as much load, then the work kept. Each one
carries how it compares:

| `similarity` | Meaning |
|---|---|
| `same` | Same pattern, primary muscles, counted sets and functions, and it can be loaded as far. The loads still do not carry over. |
| `similar` | An acceptable alternative: no primary muscle and no direct function is lost, but something differs. |
| `different` | A primary muscle or a direct function is lost (`lostMuscles`, `lostFunctions`): the stimulus changes. |

`lessLoadable` says it takes clearly less load. `similarity` is `null` when the replaced exercise is no longer in the catalog. It
compares what the catalog states. A hip thrust or bridge and a deadlift are always `different` from each other, and go after
the exercises of their own kind, although both extend the hip. It it says nothing about range of motion or resistance profile, which the catalog does not describe.

## Load continuity when an exercise is swapped

TRAZO does not convert a load between two different exercises: a fixed ratio (dumbbell press = x% of barbell press) would be an arbitrary
physiological constant. When an exercise is swapped, the replacement starts without a target load of its own and, until the user has history with
it, `ExerciseView.replacedPerformance` shows what they did the last time with the exercise it replaced (`suggestionBasis: "reference"`, no proposed
load). Once the replacement is logged its own history rules (repeat, increase, estimate) and the reference disappears. The muscle evidence used by
the volume adaptation already follows the muscle, not the exercise, so a swap does not reset it. See `SwapContinuity`.

## Real frequency

`GET /api/v1/plans/current/next` includes `frequency`: the pace the user really keeps against the days the plan was built for. There is
ONE reading of that pace, `FrequencyPatternDetector` (see "Frequency reorganisation" below); the `frequency` view is derived from it:
`Below` (a persistent reduction), `Above` (after a reorganisation the user trains more days again), `OnTrack` (also an irregular week) or
`Unknown` (too few complete weeks, or a sequence plan: a rotation has no calendar). `observed` is the average of the latest weeks that
count; `suggestedSessionsPerWeek` is set only for `Below`. It is a read: it never creates or changes anything.

The engine does not add sets to the sessions the user does attend to compensate for the ones they do not. Frequency is not a physiological
target of its own: it distributes the weekly work realistically. The thresholds are product conventions, not physiological values.

## Muscle priorities (Emphasize / Grow / Maintain)

A generated hypertrophy plan accepts a `musclePriorities` map at creation (`POST /api/v1/plans`) and a replacement through
`PUT /api/v1/plans/current/muscle-priorities`. A muscle that is not listed is Grow (the default dose). They are stored in
`training_plans.MusclePriorities` as `"Muscle:Priority"` entries and returned in `PlanView.musclePriorities`.

- **Emphasize**: weekly target at the top of the default range of the level (default + tolerance), never above 18 effective sets; the
  allocator keeps its usual +/-2 sets around it. At most 3 muscles can be emphasized.
- **Maintain**: half of the default dose, never below 2 sets. A maintained muscle does not lift the absolute ceiling of the
  compounds that also train it, so a maintenance priority never raises that muscle's volume.
- Configurable muscles: chest, lats, upper back, deltoids, biceps, triceps, quadriceps, hamstrings, glutes, calves. Only hypertrophy.
- Editing applies to the blocks generated from then on; the block in progress is not rewritten. The change is recorded as a
  `muscle_priorities` adaptation.
- Emphasis only has effect where accessories and set ceilings leave room: a muscle already saturated by compounds does not grow.
- The numbers (half the dose, top of range, 18/20 sets) are internal product heuristics, not validated physiological thresholds.

### What a priority asked for and what the block holds

`GET /api/v1/plans/current` includes `priorityDelivery` while the block in progress was generated with the current priorities (a change
applies from the next block, so right after a change it is null): per prioritised muscle, `targetSets` (the planner's target, or the learned
reduction of that block), `assignedSets` (effective weekly sets the stored sessions of the current week really hold, indirect work included),
`status` (`Met` within the allocator's own +/-2 tolerance, `Below`, or `Above` for a maintained muscle that other lifts train indirectly) and a
`note` that explains a shortfall. Session time, the volume ceilings and the available exercises are NOT relaxed to satisfy a priority, so a
shortfall is reported, not corrected (`PriorityDelivery`, test `ThePlanSaysWhatEachPriorityAskedForAndWhatTheBlockReallyHolds`).

## Catalog experience levels

`minimumExperience` is a property of the exercise, set from three criteria and compared by the generator with the user's level
(it is never relaxed by the engine):

- **Beginner**: the path is guided or supported (machine, cable, bench, Smith, bodyweight that can be regressed) or it is a free
  weight with a low technical demand and a low cost of failure (flat bench press with safeties, dumbbell presses and rows).
- **Intermediate**: loaded squat/hinge patterns with a real technical demand (bar position, bracing, hip hinge under load),
  balance-limited unilateral work, or a prerequisite strength (pull-ups, dips).
- **Advanced**: pauses, deficits, strength-gated or high-skill variants.

These are product criteria, not validated science. Seed version 3 moved twelve exercises from Intermediate to Beginner because
their level contradicted siblings that were already Beginner (for example `seated-cable-row` against `kneeling-cable-row`):
`bench-press`, `db-bench-press`, `incline-db-press`, `seated-cable-row`, `one-arm-seated-cable-row`, `hack-squat`, `cable-fly`,
`cable-lateral-raise`, `cable-reverse-fly`, `dumbbell-reverse-fly`, `cable-overhead-tricep-extension` and `straight-arm-pulldown`.
`ExerciseSeedAuditTests` pins the families that must share a level and the exercises that must NOT be relaxed.

## Engine 0.42.0: what the adaptation reads as evidence

The adaptation learns from what the person did, so it must not read as evidence what they did not do. The rules, in one place
(`SessionEvidence`):

- **A session left out is not a session.** A workout logged as not done for a reason of the agenda (time, equipment, motivation, other) has
  no sets and says nothing about recovery or effort: it is neither stress nor progress, and it does not make up for volume later. Before
  0.42.0 it counted as a session completed at 0 %, so two skipped sessions and one with insufficient recovery proposed a deload. A session
  left out because of fatigue or illness still counts: that is the body speaking.
- **A shortfall for the agenda is not stress.** Sets left undone for time, equipment or motivation do not count towards the completion
  that is read as stress; a session that ends short for another reason, or for none, is read as before.
- **Evidence has an age.** Sessions and exposures from before a break of six weeks (the same cut the exercise progression already used)
  do not decide what happens today; the first session back is read on its own.
- **An omission does not interrupt a progression.** Exposures of an exercise that were left out are removed before the run of sessions
  the load increase waits for is counted, so a skipped session between two good ones neither delays the increase nor invents a failure.
  If every exposure was left out, the exercise is read as before.
- **A deload is not lightened twice.** An extra repetition in reserve reaches the next sessions that are not light.
- **The longitudinal indicator** (`longitudinal-3.1`) counts the repetitions left in reserve when both exposures wrote them down
  (repetitions plus reserve in the Epley form); if either lacks it, the repetitions alone, as before. A fall is a fall from -3 %, about one
  repetition of the indicator between 1 and 12 repetitions: it is the resolution of the measurement, not a physiological threshold.

Limits, stated: the six-week cut and the -3 % are conventions of measurement, not validated cut-offs; deload criteria in the literature
are consensus-based and no direct evidence says when to deload. Nothing here changes pain, safety or manual-plan rules: a manual plan is
still never modified without acceptance.

## Longitudinal learning (policy `longitudinal-3.1`)

Since `longitudinal-3.0` (engine 0.26.0) a target can also be raised above the plan's own, by one set and at most two, under the
conditions of [engine-individualisation-spec.md](engine-individualisation-spec.md), section 2.2. That section replaces every
statement below that learning only lowers a target.

What it is for: to notice, from the user's own workouts, that a muscle has been getting more work than that user can sustain, and to take
one set a week off it in the NEXT block. It never touches the block in progress, and it never RAISES a weekly target above what the plan
itself prescribes.

Why it cannot raise anything: a better performance on an exercise is not evidence that the muscles it trains respond to more volume
(early strength gains are largely neural, and a lift is shared by several muscles). The first versions raised targets after two favorable
blocks; they were removed. A target can go down and be given back; it cannot go up.

Precedence, highest first: pain and safety; availability and restrictions; muscle priorities (Emphasize, Grow, Maintain); recovery and
fatigue; longitudinal learning; ordinary progression. Learning only hands a LOWER target to `TrainingMusclePriorityPlanner.Build`, which
clamps it between the floor and the target of the muscle's baseline. The target carries a `Learned` flag in the allocator, so it neither
changes the tolerance of the muscle, nor lifts the absolute weekly ceiling, nor counts as a priority for ordering: a learned target cannot
alter a rule the same muscle follows without learning (tests: `A_learned_target_does_not_change_the_rules_the_same_muscle_follows_without_it`).

What is observed (`MuscleWeekObserver`, table `muscle_week_observations`, rebuilt idempotently from the workouts): per muscle and week, what
was prescribed and performed, the performance of the lifts the muscle trains as PRIMARY (a synergist shares the exposure and its fatigue,
never the performance of someone else's lift), fatigue signals (insufficient recovery, very high session RPE, fatigue as the reason for not
training, "loaded" before the exercise), sets under the prescribed range, feedback answers, pain, attendance. Not used: sessions with pain,
workouts logged late, the first workout after a long absence, duplicated logs, deload blocks, manual and non-hypertrophy plans, other users.
Missing feedback is never negative feedback. Observations are kept even though today only the fall-with-fatigue pattern reads them.

The decision (`LongitudinalVolumePlanner`, one per muscle and block, reading only the blocks of THIS plan; `BlockAssessor` classifies a block):

| Outcome | When | Effect |
|---|---|---|
| `Decrease` | the last block with at least 3 valid weeks had at least 2 weeks of falling performance together with fatigue or sets under the range | one set less, never below the floor or 3 sets under the baseline |
| `Restore` | an earlier reduction exists, the last block no longer shows that pattern and no pain is recorded in the last two blocks | one set back, never above the plan's own target |
| `Hold` | the evidence was read and nothing changes (pain with a reduction in place, floor reached, nothing to restore) | the target stays |
| `Abstain` | not enough valid weeks to read | the target stays EXACTLY as the previous block had it: abstaining never lowers nor raises |

Every outcome states its cause in the stored reason, and the reason describes exactly what the algorithm did. Constants are in
`LongitudinalPolicy` (all product criteria, none a physiological threshold or measured). Decisions are stored in `longitudinal_decisions`
(muscle, baseline, previous and proposed sets, signals, period, reason in Spanish, policy version) and exposed through
`GET /api/v1/plans/current/volume-decisions`. Both tables are exported and deleted with the account.

A NEW plan always starts from its own baseline: nothing decided in another plan reaches its first block. (An earlier version carried the
offset a previous plan had earned into the next one. It was removed: it inherited inferences that had no validation, and a change of days or
priorities made them impossible to attribute. It can be reconsidered when there is real data to calibrate it.)

What the tests prove and what they do not: the scenarios run the real generator, observer and engine, but the simulated "response" is an
input of each scenario. They prove how the engine REACTS to a signal; they cannot prove that the reaction improves anybody's hypertrophy.

### Frequency reorganisation (policy `frequency-1.0`)

When a user persistently trains fewer (or, after a reduction, again more) days than the plan, the plan is reorganised by proposal.
`FrequencyPatternDetector` reads complete weeks only and ignores weeks without any workout, deload weeks and the week in progress; one
low week is "occasional" and changes nothing, several low weeks in a row (including the latest ones) are "persistent".
`FrequencyReorganizer` then picks the target number of days (the weekdays really trained, never three consecutive days for three days
or fewer), generates the next training block both ways and stores a preview (sessions per week, minutes, sets per muscle, planned
against performed days). The proposal is a record in `frequency_proposals` (reason, weeks analysed, policy version, status); at most one
is pending per plan (partial unique index). Nothing already generated is rewritten: accepting changes the plan days from the next
block that is generated. Skipped sessions are never accumulated and lost volume is never recovered: the new block is generated for the
new days, and session length is capped (current average + 10 %, rounded down to 5 minutes, never below the current average) so fewer
days do not mean longer sessions. Longitudinal targets are clamped to each new baseline, so no volume spike follows a change of days.
A proposal is created, kept or withdrawn when a workout is registered (`RefreshFrequencyProposalAsync`), never from a read: `GET` only reports
the pace and shows the pending proposal while the pattern that created it still holds, and accepting re-checks that. Dismissing starts a cooldown for the same days. Returning to the original days is offered when the user trains them again, and
`POST /plans/current/frequency/revert` goes back at any time; every step stays in the history. Manual and sequence plans are excluded.
The user can also change the days directly, from next week (docs/plan-customisation.md). Endpoints: `GET /plans/current/frequency`, `POST .../proposals/{id}/accept`, `.../dismiss`, `POST .../revert`.

## Pain precedence in the loads a new plan starts from

The loads a new plan or block starts from come from the user's last workouts (`LoadReferencesAsync`) and the estimator may propose a heavier
load than the one used, so the same pain rule applies there as in the progression: no reference is taken from an exercise with pain in any of
its last three exposures, none at all while pain is declared in the last five workouts, and a deload workout or one registered more than 14
days late is never a reference (its load is lighter on purpose / its order is unreliable). The exercise then has no prescribed load and the
user chooses it. The history itself is untouched: the last performance shown to the user still reads every workout
(`LoadReferencePainTests`).

## Engine 0.12.0: emphasis that adds volume

An emphasized muscle gets one extra accessory slot per session after the regular ones, used only while that muscle is under its
weekly target and the exercise fits the session time. A raised target no longer removes the absolute ceiling for lifts that train
the muscle indirectly: the limit is 20 weekly sets, or the range of a higher professional target. Plans without priorities do not
change. Measurements: `validation-scenarios.md`.

## Engine 0.14.1: load progression at any weight

Before this version a load under 50 kg was never raised inside a block: the smallest step (1 or 2.5 kg) was always more than the
5 % ceiling. Three related rules also held it back.

- **Step above the default ceiling.** The step is allowed once the last two exposures show enough repetitions for the new load to
  stay inside the range, with the Epley relation at the target reserve: `r >= next x (30 + min + RIR) / load - 30 - RIR`, never
  less than the top of the range. Until then the load stays and the advice asks for one more repetition per set, up to `r`. For an
  8-12 range at RIR 2: 12 to 13 kg and 40 to 42.5 kg need 12 repetitions, 20 to 22.5 kg needs 13, 6 to 7 kg needs 15 and 4 to 5 kg
  needs 18. A ceiling set on the exercise itself (`MaximumLoadIncreasePercent`) is still never exceeded.
- **Repetitions above the range** count as reaching the top; they used to be rejected as invalid data.
- **A block changes sets and reserve week by week.** An earlier exposure is compared against its own prescription; only another
  repetition range makes it incomparable. A week with fewer sets is no longer read as an incomplete one.
- **Starting load of a block.** A load that was already inside the range is kept as it is (it used to be rounded to 2.5 kg, so 6 kg
  became 5 kg) and estimates under 20 kg round to 1 kg.

The repetition requirement is a product rule built on an approximate formula, not a validated threshold. Equipment steps are still
assumed from the weight; they are not configurable yet. `LoadProgressionSimulationTests` runs real blocks with a lifter who always
succeeds, from 6 to 120 kg.

## Engine 0.14.2: workouts as they are really logged

- **Main load.** The load of an exposure is that of most completed sets (the heaviest on a tie). One prescribed set may differ,
  with another load or left out for an outside reason (`time`, `equipment`, `motivation`); the others are judged and the next
  load starts from the main one, not from the heaviest. A set at another load that fell under the range still holds the load. With
  two or more sets differing there is no progression, as before. A set left out for fatigue, load, pain, illness or without a
  reason holds it too.
- **Reserve not written down.** It used to be read as effort above the target. Now it is unknown: the load is raised after three
  exposures at the top instead of two, and the advice says why. A reserve that was written down and fell short still holds.
- **Partial sessions.** Whether an exercise was finished is read from its own sets, so leaving one exercise unfinished no longer
  holds the others. The session rules of section 6 (under 80 % of the sets, fatigue or illness) still pause progression.

All three are product rules; `RealWorkoutProgressionTests` shows them.

## Engine 0.14.3: found by living whole plans

`EngineSimulationTests` drives plans of twelve weeks through the API with simulated people (steady, novice, stalled, noisy, wrong or
missing reserve, skipping sets, tiring, starting too heavy or too light, bad weeks, pain, ignoring the loads). It found:

- **Two repetition ranges of one exercise.** With a heavy day and a volume day, the exposures alternated, so a load was never
  confirmed inside a block, and the load of one day was written into the other. Each range now progresses on its own exposures and
  its load goes to the next session with the same range. Pain is still read on all of them.
- **Rounding up an estimate** could pass the 10 % cap at the start of a block. Increases are rounded down.
- **Block start references** took the heaviest set; they now take the load of most sets, as the progression does.

Known limits it measured, unchanged: someone who starts far too light is still 23 to 29 % under after twelve weeks, because one step
per confirmation is the most the engine takes; without the reserve written, increases are rare; and someone who always writes one
repetition less in reserve than asked loses sets repeatedly.

## Engine 0.14.4: a low reserve is not fatigue by itself

Someone who writes one repetition less in reserve than asked, every time, lost a set again and again and never got it back.

- A reserve one or more below the target counts as a fatigue signal only when something else agrees: with the same load and
  repetition range, a set gave at least one repetition less (counting the reserve written); recovery was insufficient; or sets were
  left undone for no outside reason. A set skipped for fatigue still counts on its own.
- No exercise is cut below two sets, and none is cut twice in a block.
- A removed set comes back after three clean exposures with the reserve at most one short.

In the simulation, the person who writes the reserve low went from 6 set reductions per plan to none; the person who is really
losing performance still gets 5 or 6. The thresholds are internal product values.

## Engine 0.14.5: adjustments reach the sessions they are about

Found by logging simulated plans with the same answers every time, in splits of two to six days.

- The changes were applied to the next three sessions of the plan, not to the next three with the exercise. In a split that
  often reached none: 17 of 38 fatigue cuts changed nothing, yet they were announced and started their cooldown.
- A set added from the answers lasted one or two sessions. It now stays for the rest of the block.
- Without the health consent no set was ever added: discomfort is not stored, and the rule asked for "none".
- Every exercise touching a muscle, even as a helper, had to be answered.

The next block still starts from its own prescription. The thresholds are internal product values.

## Engine 0.15.0: every block ramps up

Measured on generated plans: only blocks of four weeks added volume, so the second and third blocks of a twelve-week plan
(three weeks each) were flat; compound lifts never went under two repetitions in reserve; a beginner started at four again
after every deload; and some weeks asked for half repetitions.

Hypertrophy and strength blocks, reserve over the base of the profile (2, beginners 3):

| Block | First | Middle | Last |
|---|---|---|---|
| New or after a lighter block, 3 or 4 weeks | +1 | 0 | -1 |
| Continuing a training block | 0 | 0 | -1 |

- The last week reaches RIR 1 in hypertrophy. Beginners stop at 2, and so do the compound lifts of strength.
- A beginner coming back from a deload or a preparation does not get the +1.
- Hypertrophy volume: a three-week block now trims a set in its first week and adds at most one per muscle in its last, as a
  four-week block already did (which trims its first two). Ceilings, session time and per-exercise limits are unchanged.
- The block after a preparation is no longer treated as a continuation: it eases in.
- General fitness only loses the half repetition of a continuing block.

Blocks already generated do not change. The figures are internal product heuristics.

## Engine 0.16.0: direct arm work in full body

The reserved isolation slot existed only for sessions of one body half, so a three-day full-body plan could hold no direct
biceps or triceps exercise at all: its presses and rows counted for the arms and the regular accessory slots went to
hamstrings, quadriceps, lats, chest and calves.

- A full-body hypertrophy session with more than 45 minutes has one more accessory slot, only for direct biceps or triceps,
  filled last and only where the session has time. Up to two weekly exposures each; on equal need the biceps goes first.
- The other slots choose as before. The extra exercise takes session time, so some compound lifts end with a set less
  (in the measured profiles, up to three weekly sets of the lats and two of the shoulders).
- Strength, general fitness, sessions of 45 minutes or less and the other splits are unchanged.

## Engine 0.18.0: what the generation scorecard asked for

Measured with `docs/engine-scorecard.md`. Blocks already generated do not change. All figures are internal product heuristics.

- **Little material.** A pattern with nothing marked for the goal (a bodyweight squat in a strength plan) uses what there is
  and says so in the warnings, instead of leaving the profile without a plan.
- **Repetition ranges** of experienced hypertrophy plans: the first lift of a session, when heavy, at 6-10; isolations of
  calves, shoulders, forearms and abdomen alone at 12-20; the rest stay at 8-12 and 10-15.
- **Strength, beginners.** A heavy main lift is 4-6 repetitions at 3 in reserve (it was 5-8).
- **Continuity.** A new block keeps the compound lifts of the previous one; accessories are renewed with equally curated
  ones, whatever the number of days and the goal.
- **Balance** (`TrainingProgramBalancer`): pulling sets at least 0.8 times pushing sets and hamstring sets at least half the
  quadriceps sets, adding where it fits under the ceilings and taking back where it does not. The strength main lift is left
  alone, so two-day strength plans can still miss it.
- **Session dose.** No muscle gets more than 12 effective sets in a session from the sets the engine adds.
- **Twice a week.** In the last session of a hypertrophy week, a major muscle under its target with a single session gets an
  accessory first.
- **Five days.** The app asks for the hybrid week (upper, lower, push, legs, pull) instead of push, pull and legs.

## Engine 0.19.0: calibration of a load that is far too light

One step per two sessions leaves someone who starts far too light behind for the whole plan. When every set of one exposure is
at the top of the range with the reserve written down and at least two repetitions above the target, the load goes straight
to the one estimated (Epley) for the bottom of the range, never more than 10 % up (or the ceiling written for the exercise).
If the next exposure falls under the range, one failure takes the load back. Without the reserve written nothing changes.
Pain, recovery and progression pauses stop it like any other increase. The figures are internal product values.


## Engine 0.20.0: fractional volume and repetition ranges per exercise

Why and with what evidence: `docs/exercise-muscle-contributions.md`. This section replaces what earlier sections say about
how sets are counted, about the repetition ranges of hypertrophy and about the balance and volume-answer rules.

| | Before | Now |
|---|---|---|
| A set counts for | each primary and "effective" secondary muscle: 1 | primary 1, effective secondary 0.5, others 0 (`TrainingStimulus`, the only definition: generator, allocator, balancer, quality report, adaptation, recovery, longitudinal observations, statistics) |
| Weekly ceiling | bound the primary muscles; secondary ones only at 20 | binds every muscle an exercise counts for |
| Balance proportions | added sets and took sets back | add only under every ceiling; take back only from a surplus over the weekly target |
| Hypertrophy repetitions | 8-12 / 10-15 / 12-20 by movement pattern | the exercise's preferred range; beginners from 8; strength unchanged |
| Hinge slot | hamstrings primary | hamstrings counting 0.5 or more |
| Block load from a long set (more than 15 to failure) | up to +10 % | up to +5 % (or one step within 10 %) |
| Block with clearly more repetitions | down to -10 % | down to -20 % |
| Load estimate without reserve | could lower a load that stayed in the range | never lowers it |
| Without reserve, every set 2+ over the top | three sessions | two sessions |
| "Increase" shown beside the last performance | after one session at the top | same bar as the progression (two sessions, three without reserve; step of at most 10 %) |
| Set taken away from the muscle answers | two sessions "not recovered" or "too much" | also needs, in one of them, falling performance or both answers; answers older than 28 days are ignored |
| Performance over time | compared across repetition ranges | only within the same range |
| Swap in a generated hypertrophy plan | kept the range | takes the replacement's preferred range when it does not admit the old one |
| Longitudinal refresh | loaded every workout of the account | the rebuilt periods, the 28 days before and the one workout before that |

Decisions that are product heuristics, not findings: the 20-set weekly and 12-set session ceilings, the muscle targets, both
proportions, the 50 % share of tired work that marks a session as not recovered (`SessionRecovery`), the corroboration rule
and every load cap. The volume carried between blocks stays in shadow (`carry-shadow-3`; `carry-shadow-2` was the one in effective sets).

API: `muscleContributions`, `hypertrophyPreferredRepRange` and `hypertrophyAllowedRepRange` in the exercise detail and in the
admin editor (an editor that omits them keeps the stored ones); `directSetsByWeek` in the progress view; `directSets` and
`indirectSets` in the rolling load. Stored prescriptions are not rewritten: without coefficients they count 1 and 0.5.
Statistics of past weeks therefore show fewer sets for arms and other secondary muscles than they used to.

## Engine 0.21.0: a load earned at the end of a block is kept

The adaptation writes a new load into the next session that asks for the same repetition range. At the end of a block there is
none to receive it: the next session is the deload, and the following block does not exist yet. The block that came after
estimated its loads from what was lifted, found the repetitions inside the range and asked for the old load again. Without
the reserve written, where three sessions at the top are needed, a plan that trains an exercise once a week reached the bar
in the last week every time and never saw an increase.

A new block now takes, for each exercise and repetition range, the load change (up or down) the progression decides from the
last normal session of that range, as it is. Nothing is stored: it is worked out again from the same history with the same
rules. It is not carried:

- into a deload or a preparation block;
- after more than 28 days since that session (product value);
- from a late or deload workout;
- when pain withholds the exercise's references, as before;
- across a pause of the progression or an automatic deload (from `ProgressionHoldDays` before that session on);
- from a range last trained more than 14 days before the last session of the exercise (product value);
- into a block that asks for another range: that load is estimated as before.

Thresholds, caps and the progression rules themselves are unchanged. The generation trace stores the carried loads with each
load reference (`earned`).

## Engine 0.22.0: dense sessions

A request may ask for density (`TrainingDensityRequest`); only the program `advanced-density-3` does. Supersets are then
paired before the sets are given out (`TrainingSupersetPairing`), so the duration model counts a pair by rounds, and the
rules are those of [programs.md](programs.md). A request without it generates exactly what 0.21.0 did.

## Engine 0.23.0: emphasising the glutes never lowers their ceiling

The default dose lets the glutes go further than other muscles, because every squat, hinge and single-leg lift trains them.
Emphasising them replaced that margin with the narrow one of an explicit target, so asking for more could give less. An
emphasis now keeps at least the default ceiling (never above twenty sets). A professional's exact target is unchanged.

## Engine 0.24.0: ramp-up sets for the heavy lifts

A heavy low-repetition lift (at most 6 repetitions with 180 s of rest or more, which only the main lifts of strength plans meet; since
0.32.0, where the exercise states a role, only the primary lift) no
longer gets "very easy" approach sets. It gets steps up to the working weight (`TrainingWarmupRamp`):

| Rest of the lift | Approach sets (percentage of the working weight × repetitions) |
|---|---|
| 240 s or more (non-beginners) | 40 % × 5, 60 % × 3, 75 % × 2, 85 % × 1 |
| 180-239 s (beginners) | 50 % × 5, 65 % × 3, 80 % × 2 |

- Percentages, not kilos: the working weight can change after the block is generated.
- The same rule applies after an exercise swap, and the session estimate adds 90 s per approach set beyond two, so strength plans fit
  slightly less working volume in short sessions.
- `warmupSets` may now be up to 4. The app shows the count and the note as before.
- Ramping up before heavy work is common coaching practice. The exact steps are a product convention, not a figure from a guideline.
- Only blocks generated from this version on. DietoExpress has its own copy of the engine and does not have this change.

## Final taper of strength plans

When the plan ends in an intensification phase (strength, non-beginners, six weeks or more), its last week keeps exercises, loads,
repetitions and effort and halves the sets (the main lifts keep at least two), without intensity techniques (`FinalTaper`,
Application layer, engine untouched). Basis: reducing volume with intensity kept for up to two weeks (Travis et al. 2020, Sports
8:125). The exact rounding is a product choice. No one-repetition maximum test is prescribed.

## Engine 0.25.0: the bench press opens a session of a strength week

Generated strength weeks of two or three days never opened a session with the bench press: it came after the squat at 5-8, while the
overhead press got five heavy sets. When no session opens with a horizontal press, the one that opens with the overhead press now
opens with the horizontal one and keeps the overhead press after it. Only for sessions of 60 minutes or more. Weekly frequency helps
strength (Pelland et al. 2026); which session changes is a product choice.

## Engine 0.26.0: individualisation

Details, evidence and limits: [engine-individualisation-spec.md](engine-individualisation-spec.md).

- Response state and data confidence per muscle and block; volume can go above the plan's target under strict conditions.
- No load is proposed for an exercise not trained for more than 42 days (`suggestionBasis: "recalibrate"`).
- Repeated discomfort or pain makes an exercise give way to an equivalent one.
- Hard or long runs and rides lengthen the recovery advice for the legs.

## Engine 0.27.0: five and six day audit

Plans of five and six sessions generated over the seed catalogue and read set by set.

- **Full body, five or six sessions per period** (sequence plans): with the squat in both sessions quadriceps reached 30 effective
  sets a week and glutes 24. Session A now holds the squat and session B the hinge and the single-leg work; the measured maximum is 19.
- **Pushes with the body alone** (pike push-up) lose 15 selection points past the beginner level, so a loadable press wins when
  there is one. Without any other option they are still used.

Reviewed and left as they are:

- **Rest** (90-150 s in hypertrophy, 180-240 s on heavy lifts): a Bayesian meta-analysis of 9 studies found a small benefit above
  60 s and no appreciable difference beyond 90 s ([Singer et al. 2024](https://pubmed.ncbi.nlm.nih.gov/39205815/), abstract only).
- **Repetition ranges and reserve**: no fault found in the generated plans.
- **Push/pull/legs in five sessions of a calendar plan** trains the legs once a week (hamstrings about 7.5 sets in the measured
  profile). The app proposes the hybrid week; this one is only produced when asked for.
- **Strength, six days:** the second push and pull days hold two lifts and about seven sets, using a third of a 90-minute session.
- **Five sessions of upper/lower in 45 minutes:** the lower days use about half of the time and end slightly under their targets.
- A vertical pull often gets two sets while a straight-arm pulldown accompanies it; a coach might merge them.

## Engine 0.28.0: beginners and shoulders

From a review of the expert cases (`docs/expert-review`). Blocks already generated do not change.

- **Beginners, hypertrophy and general fitness:** no exercise goes past four sets (five were being prescribed). Three was tried
  and left two-day weeks short of volume with the exercises these plans hold. Strength is unchanged: its accessories already stop at
  three and the main lift is the training itself.
- **Shoulder limitation:** horizontal presses with a fixed bar (barbell, Smith) are left out when another horizontal press can be
  done with the equipment, and no horizontal press is prescribed under 6-10 repetitions at 2 in reserve, in strength and
  intensification blocks too; their target load is not carried into the new range. Read from movement pattern and equipment. With
  only a barbell the press stays, at the lighter range. A precaution, not a diagnosis; both are product choices awaiting a coach.
- **Limitations declared mid-plan** reach every pending session: ruled-out exercises are replaced, or withdrawn when nothing
  compatible exists, and the shoulder range is applied. The same range holds for later swaps, added exercises and the user's own
  edits. Logged sessions are not touched. A pending session left without exercises is marked `needsReview`: it can be edited or
  skipped, and logging it is refused.
- **Shoulder scope** (`ShoulderScopeTests` pins it against the shipped catalog):

  | Kind | Effect |
  |---|---|
  | Vertical presses, dips, lateral and front raises, overhead triceps extensions, dumbbell fly | declare the shoulder: taken out |
  | Fixed-bar horizontal presses | taken out when another horizontal press can be done |
  | Any press that stays, horizontal or vertical | 6-10 repetitions at least, 2 in reserve |
  | Face pull, pull-apart, cable and machine flys and reverse flys, skull crusher, pushdown | no declaration: unchanged |

  The last row is what the catalog declares today; it has not been reviewed by a clinician.

## Engine 0.28.1: shoulder reserve in the peak week

A press whose range was already moderate kept the reserve of the block ramp, one repetition in the last week. Range and reserve
are now checked apart, so every press that stays keeps two repetitions in reserve in every week. Undoing a workout applies the
protection to what it brings back. Unlike other engine changes, this one reaches blocks already generated: at start-up, pending
sessions of active plans with a shoulder limitation are repaired. Logged sessions are not touched. A technique the person adds
to a press is not covered by this change.

## Pain holds

Pain on a set, on an exercise or on a whole session opens a hold (`pain_holds`) that keeps load, repetitions and sets from going
up until the person confirms it is gone (`POST /api/v1/plans/pain-holds/{id}/resolve`). It never lapses with time or with later
sessions, and a new report opens it again. Confirming lifts that hold only. Sessions done with a pain since closed are not a basis
for an increase: a normal session comes first. A strong discomfort keeps its window of three exposures. At start-up, holds are
opened for what pain was already holding back, and nothing older. The learning between blocks adds no set, and gives none back, while a session pain is held; with pain on an exercise it
only drops a raise that would give that exercise more sets.

## Priority lifts (engine 0.33.0)

A person who trains for strength or for hypertrophy may say, when creating a generated plan, which families of lift they want to get
stronger at: `Squat`, `Hinge` (the deadlift pattern), `HorizontalPush` and `VerticalPush`. At most two; pulls are not offered.
It is optional and has no default: nobody is given priorities they did not ask for, and a plan without them is generated exactly as before
(the classical-plan golden is byte-identical apart from the version line).

**What counts as a priority lift.** A movement pattern is not enough: a hip thrust is a `Hinge` and a leg press a `Squat`, and neither
is what a person means. The catalog says it with `liftSpecificity`, a property of the exercise (never a list of identifiers in the engine):
`Reference` is the lift itself (one per family: back squat, deadlift, barbell bench press, standing overhead press), `Variation` a close
barbell variation that stands in when the lift cannot be done (front and pause squat; sumo, hex bar, Romanian and deficit deadlift; incline,
close-grip and paused bench press; seated barbell overhead press), and empty means the exercise is never the lift. It is only accepted on
`Squat`, `Hinge`, `HorizontalPush` and `VerticalPush`, is edited through the administration API like the rest of the metadata, travels in
the seed, the catalog artifact and the library export, and is cleared by a library import that changes the exercise. The choice of which
exercises carry it is a product decision that a professional may want to revise.

**What the engine does with them.** The priority is a *dose* decision, not a volume decision. Each priority family leads up to two sessions
a week (the hinge, one: the heaviest work on the lower back is limited by recovery rather than by preference), spaced as far apart as the
week allows, and two priorities never share a session. In the sessions it leads:

- the exercise is the most specific one the equipment, level and exclusions allow (`Reference`, else `Variation`) that also admits heavy
  loads; it opens the session and takes the `PrimaryLift` role. It is looked for among everything the profile can do, **before** the
  preferences of the ordinary hinge slot (see below);
- in hypertrophy plans it is prescribed 3 sets of 5–8 repetitions at RIR 2 (beginners: 6–10 at RIR 3; 5 is the bottom of the range the
  catalog allows for hypertrophy), 180 s of rest (beginners 150 s) when the plan's sessions are 75 minutes or longer and 120 s when they are shorter, and the written
  hypertrophy rest rule does not shorten it;
- it takes its muscles' weekly volume before the other exercises and is the last to lose sets when time or a ceiling forces it. When it
  leads twice a week it stops at four sets each time; when it leads once it keeps the ceiling of any exercise, so declaring a lift does not
  leave it with fewer weekly sets than it would have had. In strength plans the lead was already the `PrimaryLift`; the priority chooses
  *which* patterns lead and when.

**The hinge slot and the hamstrings (0.33.1).** An ordinary hinge slot prefers exercises that train the hamstrings and, outside strength
plans with no hamstring accessory, those that have them as a primary muscle. Those preferences do not choose the declared lift: with no
leg curl a declared deadlift is still the conventional deadlift, not a Romanian deadlift. The other hinge slot of the week keeps the
preference, so it goes on giving the hamstrings their direct work. The cost is in weeks with a single hinge session: there the deadlift
takes the place of the Romanian deadlift and the hamstrings only get what the deadlift counts for them (half), with no direct sets. In
0.33.0 the preferences were applied first, so the declared deadlift was silently replaced and reported as unavailable.

In a strength plan, a declared family that leads only once a week (the hinge, or a lift sharing a short week with another) uses the
same lift, at its secondary dose, in the family's other slot: the preference for variety must not leave a person with less of the lift
they asked for.

**Effect on the other muscles (measured, not guaranteed).** The goal is not the same volume as a plan without priorities: the lift gains
sets (on average from about 3 to about 7 a week) and that time comes from somewhere. The criterion used is that no muscle should fall
under the engine's own weekly minimum because of the priority, to the extent time allows. Over 1,728 combinations (two goals, three
levels, 3 to 6 days, 45/60/75 minutes, every single and pair, three seeds, full equipment): in strength plans no muscle falls under its
minimum in any week; in hypertrophy plans the number of muscle-weeks under it stays about the same (763 against 740 of 5,370 in a full
week), with 84 falling under it and 61 rising above it. The falls are only in 45 and 60 minute sessions, at most 3 sets, mostly
triceps, hamstrings and chest; the worst case is an advanced lifter with three 45-minute sessions prioritising the squat (hamstrings
8.5 to 5 effective sets). Longer sessions avoid it.

Declaring a lift never takes a movement pattern out of a session: what the week would have held without it stays behind the lead. Weekly
volume ceilings are the usual ones. The session time limit the engine plans against is respected with priorities as without them. The lead's sets and rest use
more of that time, so an individual session can be several minutes longer than its counterpart without priorities; the duration shown to
the person also counts the closing of the session, which can take it past the requested time with or without priorities.

**When the priority cannot be honoured** the plan is still generated. The quality report says why (`selectionWarnings`, in Spanish like the
other generator warnings) and `GET /api/v1/plans/current` returns `priorityLiftDelivery`: for each declared family, `status` (`Lift`,
`Variation` or `NotApplied`), the exercise names and the sessions per week they lead, read from the last week of the block in progress
(deload blocks excluded): a change of training days leaves the week in progress as it was, and the summary says what the plan does from
then on. No equipment, level or exclusion ever produces a substitute that is not the lift or a marked variation: the
family is then trained as any other. With the current catalog this means, for example, that beginners can only prioritise the bench press
(the other three lifts require intermediate experience) and that a gym without a barbell cannot prioritise any.

**Substitution.** Replacing a declared lead by an exercise that is not the lift or a variation, or that does not admit heavy loads
(`TrySwapExercise`), takes the role away from it: it becomes `StrengthDevelopment` if the original asked for 6 repetitions or fewer,
`MuscleDevelopment` otherwise, and the rationale says so. Leads of families that were not declared keep the earlier rule (heavy loads).

**Pulls.** Rows and pull-downs are not offered: the catalog has no single reference lift for them and the engine's heavy exposure is built
around lifts that are usually measured by their load. It is a deliberate limit of this block, not an oversight; adding a pull family would
need its own reference exercises and its own balance rules.

**Storage and lifetime.** `TrainingPlan.PriorityLifts` (text JSON array, `'[]'` for every plan that existed before, migration
`20261223100000_PlanPriorityLifts`, additive and reversible). It is written once, at creation, and **never changed**: there is no endpoint
to edit it; another choice means another plan. The snapshot of each block records the families it was generated with
(`profile.priorityLifts`, absent when none), so a block is always read as it was generated. A block generated before 0.33.0, or without
priorities, is not altered when its sessions are regenerated (change of training days): `rulesBeforeRoles` blocks ignore priorities.

**Manual plans** carry no priorities: the field is ignored if sent, the view and the export show none, nothing about the prescription
the user wrote changes, and a priority never authorises a recommendation (Premium recommendations still need explicit acceptance).

**API.** `POST /api/v1/plans` accepts `priorityLifts: string[]`; `GET /api/v1/plans/current` returns it (empty when none);
`GET /api/v1/plans/options` returns `priorityLifts: { families, maximum, goals }` so a client only offers what the server understands;
the account export includes it. Invalid input (unknown or repeated family, more than two, goal other than strength or hypertrophy) is a
400 with the error under `priorityLifts`. Older clients do not send or read it and keep working unchanged.

**Evidence and its limits.** The ACSM 2026 position stand (overview of reviews, resistance training for muscle function, hypertrophy
and physical performance in healthy adults) was consulted only through its public summary, not the full text: it supports that consistent
training matters most, that heavier loads (around 80 % of 1RM) in 2–3 sets favour strength, that volume around 10 sets per muscle and week
suits hypertrophy, and that individualisation matters. Those points justify *not* adding volume and giving the lead heavier work.
The choice of two exposures a week and the single hinge exposure is product design with professional-consensus support (frequency effects
in volume-equated meta-analyses are small), not a result of the review. The repetition range, the rest, the set limits, the choice of reference lifts and variations and the aptitude derived from the
equipment are product decisions, provisional and in need of calibration. TRAZO is not a powerlifting application: there is no peaking toward a competition lift,
no secondary objective and no per-lift periodisation.


## Muscle functions (engine 0.36.0)

The effective sets of a muscle group (`TrainingStimulus`) stay the only measure of volume. Next to it, the quality report of a
generated plan carries, for every week or rotation, the direct and partial sets of each function (`TrainingMuscleFunctions.Cover`):
the anterior, lateral and posterior deltoid, hip extension, hip abduction, and the hamstrings in hip extension and in knee
flexion. They are never added to each other or to the volume. Selection does not read them yet. Rules, sources and limits:
[exercise-muscle-contributions.md](exercise-muscle-contributions.md#functions).

## Weekly volume and session time (engine 0.38.0)

**Another exercise for a muscle under its range** (hypertrophy, not in dense programs). The accessory slots are a fixed number and
each exercise stops at its set ceiling, so a week could leave a muscle under its range with half of the time unused. After the sets
are allocated, a muscle still two or more sets under the bottom of its range gets one more accessory (two or three sets) in the
session with most time left. Limits: the session stays in time, at most 8 exercises, one accessory per primary muscle and session,
no weekly ceiling or session dose exceeded, only what the profile's material and limitations allow. The goal is the bottom of the
range, not its middle. A shoulder short of sets gets a lateral raise first and never a front raise.

**A shoulder priority goes to the lateral raise.** Rows reach the rear of the shoulder and presses the front; only the lateral raise
trains the side directly. With the deltoids emphasized it is preferred in any accessory slot. A week without direct rear work is not
a shortfall while it has pulls.

**The maximum time is a maximum of the time shown.** The allocation plans with a model that leaves out approach sets beyond two and
the second side of one-sided exercises. When a block is finished, each session whose shown duration is over the person's maximum is
fitted, one step at a time, until it is not:

1. rest of an isolation exercise down to 60 s;
2. rest of a compound lift that is not the main one down to 90 s (120 s in a strength plan);
3. a session with techniques or a superset goes back to how it was without them;
4. a set above two of muscles that stay over the bottom of their range;
5. a set above two of an accessory, then of another lift;
6. a whole accessory (from every week, so that all keep the same exercises);
7. a set of the main lift or of a declared lift, only when nothing else is left.

No movement pattern is dropped. A session that cannot fit even so is left as it is. It applies to new plans and new blocks; stored
sessions are not rewritten, and what a person adds to a session by hand is not trimmed.

**Dense programs are not fitted.** Their contract is the work they fit in the estimate they plan with; fitting the time shown would
remove the work they promise. They can still be shown a few minutes longer than their sheet (open, INC-062).

Rest figures: Singer et al. 2024 find a small hypertrophy advantage for resting more than 60 s and no appreciable one past 90 s;
for strength, rests of two minutes or more are kept (Grgic et al. 2018). The order of the steps is a product decision.

## Home equipment (engine 0.39.0)

Plans for people without a full gym, checked by `HomeEquipmentTests` for each combination of dumbbells, bench, barbell, rack,
pull-up bar and bands. A generated plan only asks for what was ticked.

- **Knee flexion.** A curl sliding the heels on towels needs no equipment. It is intermediate and low in priority, so a gym never
  picks it over a machine. Where it is added it takes the slot a leg curl takes in a gym, which can displace other accessory
  work. A dumbbell curl with the weight between the feet was not added: hard to load, easy to drop.
- **The loaded hinge stays.** A curl done with no equipment does not count as
  the hamstring accessory that lets the hinge be a deadlift: with a barbell the Romanian deadlift keeps its place. A curl done with
  no equipment is left out of dense programs and of sessions of 35 minutes or less, where it would take sets from the compound
  lifts.
- **Band straight-arm pulldown.** Used only when the lats are emphasised. Otherwise rows and pulldowns already train them and it
  would displace work nothing else covers.
- **A pull-up bar and nothing else.** The row is replaced by a vertical pull, as a vertical pull already was by a row, and the plan
  says so.

Limits that stay: with only barbells or a bar there is no lateral raise, and without bands or a cable nothing isolates the lats.
A pullover is not counted as lat work: the evidence is not enough.

## Nothing to pull with (engine 0.41.0)

Without equipment, or with only things that cannot be rowed or hung from (a beginner with a barbell and no rack), a plan is
built without pulling. It says so, says what equipment would add it, and never counts other work as back work.

- **At most three days a week**, whatever the split or the days asked for, each one full body. When the calendar allows it they
  are not neighbouring days. New plans and changes of training days store those days, so the calendar, adherence and the plan
  agree. An existing plan with more days gets the shorter week from its next block.
- **Why three.** With pushing days alternated with leg days (up to six sessions) the glutes reached 27-30 weekly sets and the
  quadriceps 24. Full-body pushing days plus two leg days still gave 22-28 glute sets. A pressing day without legs held one
  exercise for a beginner, who has no overhead press without equipment. Three full-body days stay within the weekly ceilings,
  except the known gap of an advanced strength plan (21-23 glute sets).
- **Core** follows the general rule: added only when it is a priority.
- **Bands.** A band row needs no anchor, so bands alone allow pulling. The band pulldown and straight-arm pulldown need a high,
  firm anchor, as their instructions say; without one they can be excluded and the row remains.

A plan created before 0.41.0 keeps the days and sessions it was made with, including in the blocks generated later; the
short week applies to new plans and to a change of training days.

## What the person is told (generation notices)

The quality report keeps detailed warnings for professionals. Three situations are also told to the person who trains, as
short translated sentences in the plan view (`notices`): a planned movement with no compatible exercise, a movement
without an exercise meant for the goal, and a lift priority that cannot be trained as asked (`TrainingPlanNotices`). The
generation records their codes in the block snapshot (schema version 5); the view reads the latest generation of the
latest block that has a record. Blocks generated before carry none. The notice about having nothing to pull with is
still worked out from the equipment of the plan.
