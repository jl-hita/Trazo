# Volume integration report (after F12.20)

Status: review of the whole road of the volume figures, with the defects found and what closed them. No coefficient, target, unit or priority changed; policy C stays; policy B is not activated; the performed-volume service is not exposed.

## Level A — What it means for people

The volume of a training week is built from parts: sets done directly on a muscle, the credit an exercise gives a muscle it only helps, the total in equivalent units, and two states in which an exercise takes part but nobody has estimated how much (or whether). The review checked that every place that reads those parts reads them the same way: planning, the workout that really happened, feedback, recovery, adaptation, statistics and the history served to the app.

What was verified:

* A "no estimated amount" state is never turned into zero, into half a set or into a secondary credit, anywhere it travels.
* Nothing is counted twice: an exercise's work is counted once per muscle, whether it appears as primary or as helper.
* Old plans, which know nothing of the new states, read exactly as before.
* The volume prescribed and the volume performed are different figures and are not mixed: the second is computed from what was really logged, crediting the exercise really done.

What was added in this delivery: a test that fails if any place that copies one of the two states into a prescription forgets the other.

## Level B — Technical review

### The road, step by step

| Step | Where | State carried |
|---|---|---|
| Contribution set and declaration | `EngineCanonical.ContributionSetContent` (`states`) | numeric, not participating, participates without magnitude, unknown |
| Provider | `SealedContributionProvider`, `IMuscleContributionProvider` | the same, one funnel |
| Candidate | `ExerciseCandidateMapper` | `ParticipatingWithoutMagnitude`, `ParticipationUnknown` |
| Prescription | `TrainingExercisePrescription` | both lists, written only when non-empty |
| Planned volume | `TrainingStimulus`, `TrainingVolumeBreakdown`, allocator, analyser | counted as parts, never summed |
| Performed volume | `PerformedVolume.Of` | facts per exercise really done, uncovered exercises reported |
| Feedback | `TrainingMuscleFeedbackMapper` | reads both JSON arrays |
| Recovery / load | `LoadMetrics`, `TrainingPlanService` | not-counted exposures listed with zero sets |
| Adaptation | `TrainingAdaptationPrescriptionAdjuster` | a swap removes or rewrites both lists |
| Statistics | `ProgressCalculator`, `TrainingPlanService.Statistics` | `notEstimatedSetsByWeek`, `unknownSetsByWeek`, null when none |
| History of changes | `PrescriptionVolumeChange` | before and after read from stored prescriptions |

### Defects found and closed (F12.20 and this delivery)

1. Recovery and statistics never received the provider's state (closed in F12.20).
2. Readiness treated an exercise with only declarations as unknown (closed in F12.20).
3. Every place that copies `ParticipatingWithoutMagnitude` also copies `ParticipationUnknown` (verified for all eight sites; now guarded by `VolumeStateCarryTests`).

### Searched for and not found

* Manual JSON reads of the prescription's contribution fields other than the feedback mapper and the swap adjuster; both handle the two states.
* Defaults that turn absence into zero: the numeric reads go through the funnel; absence reads as "not stated".
* Consumers that only know the historical lists: the source guards of F12.19 and F12.20 stay green.
* Serialisation loss: both fields are written only when non-empty and read back identically (tests of F12.20).

### Prescribed against performed

The two are different services on purpose. Prescribed volume is a function of the stored prescription. Performed volume is a function of the completed sets, the prescription's slots and the configuration stamped on the block. It credits the exercise really done, lists a prescribed exercise nobody did with nothing counted, and flags exercises repeated in one session whose sets may merge. It is **not exposed** through an endpoint.

### Decision needed before exposing the performed volume

Not technical: the owner decides the audience (the user, the administrator, both), the time window (a session, a week, a block), the screen where it lives, and whether it is Free or Premium. The service is ready; nothing else is missing for a first read-only endpoint.

### What did not change

Biceps and triceps keep their historical unit and targets; no secondary credit was converted to direct; no coefficient changed; no historical projection was removed.
