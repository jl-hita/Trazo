# 4. Engine code map

A reading guide for programmers. It says what each component is for, what it must preserve and what not to change by accident. It is taken from the doc comments already in the code, which stay the authority; where a file has a longer explanation it is named. It describes behaviour, not every member.

## Generation (`src/Trazo.Training/Engine`)

| Component | What it is for | Do not change by accident |
|---|---|---|
| `TrainingProgramGenerator` (+ `.NeedSlots`) | Deterministic draft generator. Selects only from explicitly supplied, reviewed catalog metadata; never infers an exercise property from its name and never publishes or applies the plan. `NeedSlots` adds an accessory only when a muscle is `ShortfallThatJustifiesAnotherExercise` (2 sets) under the bottom of its range, never past a weekly ceiling, a session dose or the time. | Determinism: same input, same plan. A run without steering or observer is byte-identical to one that never knew they existed (pinned by tests). |
| `TrainingProgramVolumeAllocator` | Allocates weekly working sets toward effective-volume targets. A set counts for each muscle by the exercise's coefficient: fully for primaries, partly for meaningful secondaries, not at all for incidental ones. | Coefficients are read through the providers only (below), never straight from a catalog row. |
| `TrainingProgramBalancer` | Leans sessions toward pull next to push and hamstrings next to quadriceps. Both proportions are product preferences, not evidence-based thresholds. | |
| `TrainingSessionExerciseOrderer` | Orders an already chosen session; does not select, remove or re-prescribe. The first selected lift is fixed, main patterns precede accessories, core is last. | |
| `TrainingSessionRotation` | Plans that advance by session order instead of calendar day: a block is a slice of one endless rotation. | |
| `TrainingSessionTime` | The duration the person is told: the allocation model plus what it leaves out (approach sets, one-side-at-a-time work). | |
| `TrainingSupersetPairing`, `TrainingWarmupRamp`, `TrainingApproachSets` | Dense sessions (pairing decided before sets are given out, so freed time counts in the budget); warm-up ramps as percentages of the working weight; which lifts ask for approach sets. | |
| `ExerciseRoles` | What an exercise is for in its session. Decided by the generator when it fills the session and stored; never recomputed from position. Absent in older sessions, user plans and user-added exercises: nothing is assumed about those. | |

## Muscle model, volume and suitability

| Component | What it is for | Do not change by accident |
|---|---|---|
| `MuscleContribution` (`ContributionBand`) | Bands of a muscle contribution on the decimal scale. | The sealed set 1 only uses 0, 0.5 and 1 (`docs/muscle-contribution-scale.md`). |
| `TrainingMuscleFunctions` | Functions a set count cannot tell apart (three deltoid parts, hip extension and abduction of the glutes, two hamstring actions). A yes/no coverage question, never a second volume and never added to the effective volume. | |
| `TrainingVolumeBreakdown` | Reads a prescription in the vocabulary of volume: *direct*, secondary work, equivalent volume, participation without an estimated magnitude. It is a reading, never a new classification. | Participation without magnitude is never summed as sets; unknown is never shown as zero. |
| `TrainingExerciseAlternativeFinder` | Pure search of replacements for one exercise. Proposes only reviewed catalog exercises (or the owner's own); never changes a plan. | |
| `TrainingAlternativeSuitability` | Four presentation categories (`matches`, `close`, `partial`, `different`) of how far an alternative keeps the purpose of the exercise it replaces. Stable codes; the wording belongs to the apps. | No global score. A partial alternative is never presented as equivalent; dimensions that were not compared are never reported as kept. |

## Selection trace and explanations

| Component | What it is for | Do not change by accident |
|---|---|---|
| `ISelectionObserver`, `TrainingSelectionRun`, `...Accessories`, `...Shortfall`, `...Alternatives`, `...Rows` | The facts of a generation are reported to an observer. The state of one run is created per call and discarded with it (nothing static or shared). Observers must not throw or keep references into generator state. | `SelectionTraceSchema` is the trace-format version, distinct from the engine version and from the configuration. |
| `TrainingSelectionFingerprint` | SHA-256 over a canonical, order-insensitive form of the request and the catalog as received. | Equal inputs must give equal fingerprints whatever the order of the catalog. |
| `ISelectionSteering` (`SteeringPoint`) | Optional capability of an observer, used only by shadow evaluation: which eligible candidate a hole prefers. Honoured only if it is one of the eligible ones. | Never used by production unless an activated configuration says so. |
| `DecisionRecorder` (Application) | Passive observer of the real trace: keeps the events of the build the generator returned and turns them into one decision per placed exercise. Computes no ranking, takes no part in generation. | |
| `CompositeSelectionObserver` | Lets the recorder watch the same generation as the observer the caller already uses. | The generator accepts a single observer: the composition contract is fixed. |
| `EngineFactsStore` | Reads the stored facts of a generation: `Absent`, `Valid` or `Unreadable` (never turned into an answer). | `plan_engine_facts` is append-only (triggers). |
| `DecisionExplanation` | What can be demonstrated about each aspect of a decision. *Not applicable* (the aspect does not exist, e.g. reasons for a choice the user made) is not the same as *not demonstrable* (it exists but nothing stored proves it). | Plans without a stored record get no invented explanation. |

## Configuration (`src/Trazo.Application/EngineConfig`, `Trazo.Infrastructure/EngineConfig`)

| Component | What it is for | Do not change by accident |
|---|---|---|
| `EngineProviders` | The single way to ask what an exercise contributes to each muscle group, and its priority. Decides in one place which configuration applies. | Nothing else may read coefficients from a catalog row. |
| `EngineConfigResolver` / `EngineSnapshot` | Resolve the configuration in force once per operation; say how it was found and, if it cannot be applied, why. | Never answered with another configuration (no silent fallback). |
| `EngineCanonical` | Canonical JSON (four decimals, ordinal order) and SHA-256 of sets, models and manifests. | A change here changes every hash. |
| `EngineConfigValidator` / `EngineConfigPolicy` | Rules V-C, V-P, V-E: unknown exercise or group, scale, one change kind at a time, which kinds a stage may activate. | Policy F9 refuses coefficient changes. |
| `EngineConfigPublisher` / `EngineLegacyCapture` | Capture of the legacy configuration 1 from the catalog table; rows are kept as stored and rejected, never repaired. | Configuration 1 is immutable (triggers on PostgreSQL). |
| `EngineFunctionalCheck` | The deployment smoke: both providers cover every active exercise, candidates map, reference profiles generate. | It is a gate; do not relax it to pass. See `docs/sealed-catalog-extension-proposal.md` for the case of 27 December. |

## Adaptation and progress

`TrainingAdaptationPolicy` (conservative, deterministic; recommends, never edits a plan or diagnoses), `TrainingAutoAdaptationPolicy` (which proposals apply automatically and which wait for review), `TrainingExerciseVolumeAdapter`, `TrainingMuscleFeedbackAdapter` and `TrainingMuscleAnswerAdapter` (thresholds are internal product heuristics, not clinical or published rules), `TrainingExerciseProgressionEngine` (double progression; a suggestion only), `TrainingLoadEstimator` (never invents a load without a reference), `ProgressCalculator` (headline numbers of the progress tab; a session is one saved log with at least one completed set).

## Contracts with the Android app

Routes and shapes are pinned by `tests/Trazo.UnitTests/Planning/AppContractShapeTests.cs`, which reads the real responses and can write the fixtures the app tests use. A route that does not exist answers 404 with an empty body; `session_not_found` carries its problem code. The app treats the first as "this server does not offer it yet" and the second as an ordinary error.
