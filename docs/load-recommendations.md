# Load recommendations of a manual plan

Premium. A plan the user wrote is never changed by the engine. The progression may **propose** another load; it is written only when the
user accepts it.

## What is offered

One reading for each exercise and repetition range, for the **next pending session that asks for it after the furthest session
already resolved**, in program order (`SequenceIndex`, not the date). The finish screen of a workout,
the session card and the list below all come from it (`TrainingPlanService.LoadReadingsAsync`), using the progression of
`AdaptationPlanner` unchanged.

**The card never carries a proposal.** What a card holds is what the app puts in the weight fields, so for every pending session of a
manual plan `suggestedLoadKg` is only the load **really lifted** the latest time (`suggestionBasis` `repeat`), never harder than what is
safe now. An increase or a decrease travels only in the recommendation, with its own way to accept or dismiss it. The finish screen
describes it with the same figure.

The proposal belongs to that session only; an accepted load is written in it and in no other.

A session left behind (done out of order) is still pending, and the app may show it as the next one, but it gets no proposal and no
load written by the engine: nothing before the furthest point reached is changed. The same rule applies to the loads a generated
plan carries forward. The latest workout registered is always the evidence, whichever session it was.

**The only target a manual plan asks for is an accepted one.** The user's editor writes no loads, so any other target stored in a manual
plan was put there by the engine before it stopped changing these plans. Pending sessions neither show it nor count it as the current
load. It is not deleted.

The app applies the same rule on its side: in a manual session it fills a field only from the target or from a `repeat` proposal, so an
older or cached answer cannot fill in a change.

The step proposed inside a session after the first set (`FirstSetLoadHint`) is separate: it is applied only when the user taps it, and
is withheld without Premium.

Only changes of load are offered. Nothing is offered when the exercise moves no load, the last exposure is stale, or the same proposal
was already answered. Nothing that progresses (more load, or less assistance) is offered while there is a pain hold, a strong
discomfort, a pause or a deload, or while the health data that would tell about pain are missing (no consent, or workouts registered
before it).

## Without Premium

No answer about a manual plan carries a proposal, for a pending session or a done one: no suggested or next load, no suggested
repetitions, and no load reason written by the engine in older plans. What was done, the history and the safety warnings stay.

## API

- `GET /api/v1/plans/current/load-recommendations` — `{ locked, items[] }`.
- `POST .../{id}/accept` — `{ clientRequestId, sessionId, exerciseId, loadKg }`. 409 `recommendation_outdated` when the data changed,
  409 `request_id_reused` when the identifier was used with other content. The same request again returns the first result.
- `POST .../{id}/dismiss` — `{ sessionId, exerciseId }`. Not offered again until the data behind it change.

`id` is a hash of those data (source workout, proposal, session and its version, current target). Nothing is stored to offer one.

## Writes and concurrency

Accepting writes `targetLoadKg`, `loadBasis` and the `acceptedLoad` mark in one session, and nothing else. The trace is a
`PlanAdaptation` of kind `user_accepted_load`, source `user`, with the prescription before and after and a `recommendation` object
(`ChangesJson` layout 3). It has no `WorkoutLogId` (undoing a workout must not undo the user's decision) and is not counted as an
adjustment of TRAZO. `user_dismissed_load` records "not now".

Accepting, dismissing, registering, skipping and undoing workouts, editing the plan, closing a pain hold and changing the health consent
hold one advisory lock per user (`UserWriteLock`, PostgreSQL) until they commit. The recommendation is read again inside it.

## An accepted load afterwards

It is **hidden, never deleted**, while it asks for more than what was last fine and something holds progression back, pain was told
since with nothing clean after it, or the health data are missing; and when later workouts call for something easier. It is shown again
once that no longer holds.

Easier means a lower load or, with assistance, more help. The progression never proposes more help, so it is read apart: the repetition
range missed time after time with the same help (the rule that takes weight off a moved load), or a later workout done with more help
than the one before. Saving the plan editor
keeps it for the same place, exercise and repetition range.
