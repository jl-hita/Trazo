# History import (Strong and Hevy)

A person brings the workout history of another app from its CSV export. Free: it is their own history.

## What is read
- **Strong:** the current export (`Date, Timezone, Workout, Exercise, Set, Weight (kg)` or `Weight (lb)`, `Reps, RPE`) and the older one (`Date, Workout Name, Exercise Name, Set Order, Weight, Reps`, optionally `Weight Unit`). The separator may be a comma or a semicolon.
- **Hevy:** `title, start_time, exercise_title, set_type, weight_kg` (or `weight_lbs`), `reps`, optionally `rpe`.

Columns are found by their header. Neither app publishes a specification: the current formats were checked on 2027-01-01 against real exports of both Android apps, in kilos and in pounds. The older Strong format has not been checked against a real file.
Warm-ups and sets without repetitions (time, distance) are left out and counted. Notes are never imported: they may hold health data.
RPE 5–10 becomes RIR (10 − RPE). Both apps write local time (Strong, that of the place where it was logged; Hevy, that of the phone at export), so times are read in the person's zone.

## Where it is kept and who reads it
Tables `imported_workouts` and `imported_sets`, apart from the training logs. The journal, statistics, achievements and progress read them.
Plans, engine evidence, adaptations, the community and the analyses do **not**: an imported set is not evidence about the person's current training.
A set not matched to the catalog keeps its name and appears only in the journal.

## Matching names
Only certain matches: the same words in any order against the catalog's English and Spanish names, or a short list of known other names.
The person reviews the rest before saving.

## API
`/api/v1/history-import`: `GET` (summary), `POST /preview`, `POST` (save), `DELETE` (remove everything imported).
The file travels gzip-compressed in base64 (request limit 2 MB, 12 MB unpacked, 100,000 sets). Importing the same file again adds nothing.
The data is part of the account export and is deleted with the account.
