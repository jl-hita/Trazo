# Training journal, period statistics and achievements

Read-only views over what the user logged. No tables, no migration, nothing written, and the training engine is not involved.
All of them are part of the personal history, so they are **free** (no subscription filter), like `GET /progress`.

| Route (under `/api/v1/plans`) | Returns |
|---|---|
| `GET /journal?take=&cursor=` | Workouts, newest first, paged by cursor (at most 62 per page). The first page also carries `memory`: a workout from about a year (else six months) ago, ±3 days, beside the latest time each of its exercises was done. |
| `GET /journal?from=&to=` | The same between two dates (the calendar month of the app). |
| `GET /journal/{workoutId}` | One workout: sets, RIR, pain, notes, records, each exercise beside its previous time, and the last earlier workout made of **exactly** the same exercises. Another user's id is a 404. |
| `GET /statistics?period=&anchor=` | `30d`, `90d`, `6m`, `12m`, `all`, `week`, `month`, `year`: totals, series, sets per muscle, most trained exercises and records, beside the equivalent earlier period. |
| `GET /achievements` | Sporting profile totals, favourite exercises and milestones. |

Privacy: every query filters by the authenticated user. Nothing here is public or visible to anyone else.

## Definitions (the same as the progress tab)

- **Workout**: a log with at least one completed set. Its date is `PerformedAt` in the user's time zone.
- **Sets**: completed main sets (segments are not sets). In muscle figures the segments of a set add 0.5.
- **Volume**: weight x repetitions exactly as logged, segments included. It is not the derived dumbbell total, and it includes the
  help of assisted exercises as logged.
- **Record**: the best Epley estimate of a workout beats every earlier one of that exercise (the first one is not a record).
  Only for `LoadMode = External`: where more weight is not more work (assisted) or the load is only part of what is moved
  (bodyweight), there is neither estimate nor record.
- **Sets per muscle**: resolved with the engine configuration of each workout (F10). Workouts whose configuration cannot be
  resolved are reported in `muscleWorkoutsNotCounted`, never counted with today's values.
- **Training time**: not offered. Logs have no duration.

## Periods

Rolling periods end today and are compared with the same length just before. A calendar week, month or year that is still
running is compared with the same number of days of the one before (`inProgress`). `previous` is null when the history does
not reach the earlier period, and `previousPartial` says it starts inside it.

## Achievements

Derived on every request from the whole history, each with the day its target was first reached, so they cannot unlock twice.
They only count what accumulates: training **days** (two workouts of one day count once), weeks with any training (not
consecutive: resting never resets anything), records, volume, sets, the most repeated exercise and yearly anniversaries.
Nothing rewards training more than planned. Deleting or correcting a log can move or remove a date, because nothing is stored.

## Not included (and why)

Social features (public profiles, followers, feed, comments, groups, challenges) publish one user's data to others. They need
decisions on visibility defaults, moderation, reporting, the privacy policy and the Play user-generated-content rules before
any endpoint exists. Recommended first step: private groups by invitation with a cooperative goal (training days of the
group), sharing only counts, with no search of users and no free text.

## Cost

Each request loads the user's logged sets (the same as `GET /progress`). For heavy histories the next step would be a per-user
cache keyed by the last log, not stored aggregates.
