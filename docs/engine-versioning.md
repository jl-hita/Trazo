# Engine versioning

`TrainingProgramGenerator.EngineVersion` says which engine produced a plan. Every generated block stores it (`mesocycle.EngineVersion`), the
research samples and the intelligence summary group by it, and the engine baseline records it in each snapshot. It exists so that two plans can
be compared knowing whether the engine was the same. This page is the policy (incident INC-031); it describes what the project has done so far
and the rule to follow from now on.

## When it changes

| Change | Version |
|---|---|
| What the generator emits changes: exercises, sets, repetitions, reserve, rest, loads, approach sets, techniques, supersets, order | **minor** (`0.31.0` → `0.32.0`) |
| What is stored or shown about a session changes: the minutes (either duration model), the closure of a session, the notes the engine writes | minor |
| A rule that rewrites pending sessions or the next block changes: automatic adaptations, the guards that stop an increase, the learning between blocks, protections for limitations or pain | minor |
| The catalog fields the engine reads change (pattern, equipment, muscle contributions, repetition ranges, techniques, one-sided, reviewed) | minor |
| An existing rule is corrected so that the output changes **only where the rule was being broken** (the shoulder reserve of `0.28.1`) | **patch** (`0.31.0` → `0.31.1`) |
| Code, tests, documentation, translations, API contract or validations that do not change what is generated, stored or rewritten | none |

A major version is reserved for a change that needs the stored plans to be migrated.

## How it is enforced

- The golden of the classical plans (`tests/Trazo.UnitTests/Planning/Golden/classical-plans.txt`) records the engine version it was taken with.
  Regenerating it with `TRAZO_UPDATE_GOLDEN=1` is **refused** when any plan changed and the version is still the recorded one, and the
  comparison fails when the version of the file and the engine differ. A change in what the generator emits therefore cannot get in
  without a new version.
- The golden only sees generation. The other rows of the table (adaptation, guards, learning between blocks, closure) are not covered by it:
  a pull request that changes them says so in its description and raises the version; the review checks it.
- The engine baseline (`docs/engine-baseline.md`) takes a snapshot per version, so the effect of each bump can be read against the previous one.

## History

The version was raised in about thirty commits since `0.10.0`, always as `minor` except for the `0.14.x` series, `0.11.1` and `0.28.1`
(patches that corrected a rule). Two behavioural changes went in without a bump before this page existed: the guard that stops
increases while a pain pause is open (Trazo#333) and the learning between blocks that reads the pauses (Trazo#334); both
changed what later blocks and adaptations produce under the version `0.28.1`. Plans generated before and after them carry the same version. They are
not renumbered (it would rewrite the history of stored plans); the later versions (`0.29.0` to `0.31.0`) make the difference unambiguous from the
moment of Phase 1 on.

`0.33.0` (Block 3 of Phase 2): priority lifts. Plans without priorities are generated exactly as under `0.32.0` (the golden changes
only in its version line); the generator output changes only when a plan declares them, so the bump is `minor` by the rule above. The block snapshot's candidate
fingerprint includes the new `liftSpecificity` catalog property (`fingerprintVersion` 4).

`0.33.1`: correction of a broken rule (`patch`). The declared lift is chosen before the hamstring preferences of the hinge slot, so output
changes only in plans that declare the deadlift family where those preferences hid the lift or its variation.

`0.33.2`: correction of broken rules (`patch`), in what is shown with a session (`load-progression.md`): a heavier load follows the
progression (not one good set; with two or more sets prescribed, at least two have to be done), the estimate from several sessions never raises a load, and with assistance a pain never brings less help.
Generated plans are the same as under `0.33.1` (the golden changes only in its version line).

`0.34.0`: no next weight is computed without knowing it is available (`load-progression.md`, INC-089). Behaviour change (`minor`):
progressions, reductions, added weight and assistance are directions without a number, a new block only writes loads already lifted,
and the intensification phase keeps the load. Exercises, sets and repetitions are the same as under `0.33.2`.
Still `0.34.0` (not released before this): the next weight the person answers is a known load (decision D-P14); the rules that decide whether to move are unchanged.

`0.34.1`: correction of a broken rule (`patch`). An answer about the next weight is no longer lost because the same exercise was
done with another load in another repetition range or in a deload (`load-progression.md`, INC-090). Generated plans are the same as under
`0.34.0` (the golden changes only in its version line).

`0.35.0`: replacements are ordered also by how much of the replaced exercise they keep, muscle by muscle (INC-013). Generated plans do not
change; what changes is the list offered to swap an exercise and the replacement made when a new limitation rules one out.

`0.36.0`: the catalog states which functions of a muscle each exercise serves (the three parts of the deltoids, hip extension and
abduction, and the two actions of the hamstrings) and the quality report of a plan says which are covered. No plan changes: the
set counts, their coefficients and every selection rule are those of `0.35.0` (the golden changes only in its version line).

`0.37.0`: selection uses the muscle functions (`planning-engine.md`, "Selection and replacements"). Behaviour change (`minor`): shoulder
isolations spread over the parts of the deltoids, the hinge of a hypertrophy week prefers one that trains the hamstrings directly,
emphasized glutes may add a hip thrust or bridge, ties no longer favour machines, and each replacement says how it compares with what
it replaces. New plans and new blocks only; stored sessions are not rewritten. The set coefficients and weekly targets are unchanged.

`0.37.1`: correction of a broken rule (`patch`). Among equally good accessories, one that stays within the muscles the session trains
goes first: a face pull no longer takes the shoulder slot of a pushing day from a lateral raise (and appears twice in the week). 
Also: a hip thrust or bridge and a deadlift are `different` from each other in a replacement list, and each comes after its own kind.

`0.42.0`: what the adaptation reads as evidence (`planning-engine.md`). Behaviour change (`minor`): a session left out for a reason of the
agenda, sets left undone for the agenda and sessions from before a break of six weeks no longer count as stress or as an exposure;
a deload is not lightened a second time by a reserve increase; the longitudinal performance indicator reads the reserve when it is
written down and a fall counts from one repetition (`longitudinal-3.1`). Only the adaptation changes: no plan is generated differently.

`0.41.0`: nothing to pull with (`planning-engine.md`). Behaviour change (`minor`): such a plan is full body on at most three
days, instead of pushing on every upper day. Plans with something to pull with are unchanged. New plans and new blocks only.

`0.39.0`: home equipment (`planning-engine.md`). Behaviour change (`minor`): plans without machines can include a sliding leg
curl, a band straight-arm pulldown serves a lat priority, and a pull-up bar alone replaces the row with a vertical pull. Plans for
a full gym are unchanged. New plans and new blocks only.

`0.38.0`: weekly volume and session time (`planning-engine.md`). Behaviour change (`minor`): a generated session is no longer shown
longer than the person's maximum (rests are shortened first, sets and accessories only if that is not enough), a hypertrophy week
may add an accessory for a muscle under its range when there is time, and a shoulder priority goes to lateral raises. New plans and
new blocks only; stored sessions are not rewritten. Weekly targets, set ceilings and coefficients are unchanged.

`0.43.0`: order, main lift and beginners (`planning-engine.md`). Behaviour change (`minor`): one-leg work is ordered after the two-limb
compounds; a strength session is built around the squat, deadlift or bench press itself when the profile can do it, instead of letting
the plan seed pick a variation; without a declared lift, the squat and the bench press are also the second exposure of their pattern;
a beginner's block no longer starts with an extra repetition in reserve. New plans and new
blocks only; stored sessions are not rewritten.

The legacy configuration stays sealed at `0.42.0` (`EngineConfigManifest.LegacyEngineVersion`): its hashes are stored in production and do
not follow the running engine. A candidate published from now on records the running engine, so its manifest hash is not the one of an
earlier rehearsal (`f9-rehearsal-report.md` was regenerated). `RulesBeforeSpecificity` reproduces the rules of `0.42.0` for recorded
evaluations.

`0.44.0`: the first workouts after a break are read as a return (`return-after-break.md`). Behaviour change (`minor`): they never add
sets nor enter the learning between blocks, and stop counting for loads and fatigue once a normal workout replaces them. Only the
adaptation changes: no plan is generated differently (the golden changes only in its version line).
