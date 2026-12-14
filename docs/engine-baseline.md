# Engine baseline

A reproducible picture of what the generator produces, to see what a change improves, harms or only moves around. It is a
measuring instrument: **its indicators are not targets, thresholds or acceptance criteria**, and the C01-C20 battery
([expert-review/criterios.md](expert-review/criterios.md)) is unchanged.

Code: `tests/Trazo.UnitTests/Planning/Baseline/`.

The reference snapshot kept with the project documents was taken with **engine 0.28.0** (commit cd989d4). It describes that version,
not the current engine; every snapshot records its own engine version and commit in `manifest.json`.

## Sample (matrix version 1)

770 synthetic profiles, seeds 1, 2, 3, 7 and 42, on the seed catalog.

| Group | Profiles | What varies |
|---|---|---|
| base | 450 | goal (hypertrophy, strength) × 3 levels × 2-6 days × 5 materials × 40/60/90 minutes |
| limitation | 72 | goal × level × 3/4 days × gym or home × shoulder, knee, lower back (75 minutes) |
| priority | 240 | level × 2/3/4/6 days × gym or home × 60/90 minutes × one emphasised muscle |
| cases | 8 | C01-C08 |

Every profile and seed is generated as accumulation, intensification (last block, so week 4 is the final taper), preparation and
deload. The **subset** (C01-C08 and the 50 intermediate 60 minute base profiles) is also generated in sequence mode and put
through the pure editing functions: swap of the first and of the last exercise, shoulder, knee and lower back limitations
declared mid-plan, removing an exercise and adding a set, adding an exercise, and the automatic adaptations of a pending session
(fewer sets, sets given back, a lighter session, more reserve, one set more). Like the service, every route ends with the single
closure of the session (`SessionClosure`: approach sets by one rule, stored minutes by one model), so `defect.storedDurationOutdated`
stays at zero on all of them; a route that skipped the closure would show up there. The indicator itself is computed apart, with the
generator's own model, so it does not just repeat the closure.

The adaptation routes were added after the first snapshot (engine 0.28.0 does not have them). Comparing an older snapshot with a
newer one lists those runs as "only after" and leaves every other comparison as it was; the matrix itself (770 profiles, seeds and
phases) is unchanged.

Not covered: routes that need the service and a database, dense and prebuilt programs, techniques, load history, successive
blocks and runtime adaptation.

## Take a snapshot

```powershell
$env:TRAZO_BASELINE_OUT = "C:\path\to\new-folder"
dotnet test tests/Trazo.UnitTests -c Release --filter FullyQualifiedName~EngineBaselineTests.TakeSnapshot
```

The folder gets every routine (`runs.jsonl.gz`), the profiles, the catalog (indicator attributes and the seed file), a
`manifest.json` with engine version, commit, catalog hash and file hashes, a readable `summary.md` and the C01-C08 routines for a
blind review. A snapshot is never overwritten, and reading one fails if its files changed. **Keep it**: later versions of the
engine cannot be relied on to reproduce it.

## Compare two snapshots

```powershell
$env:TRAZO_BASELINE_BEFORE = "C:\path\to\baseline"
$env:TRAZO_BASELINE_AFTER = "C:\path\to\candidate"
$env:TRAZO_BASELINE_REPORT = "C:\path\to\report"
dotnet test tests/Trazo.UnitTests -c Release --filter FullyQualifiedName~EngineBaselineTests.CompareSnapshots
```

- `comparison.md`: profiles by verdict, then everything that got worse, what got better and what changed without a direction.
- `profiles.csv`: every profile, kind and phase with its verdict (`same`, `changed`, `improved`, `worsened`, `mixed`).
- `changes.csv`: every indicator that moved, with the seeds that went each way and the mean before and after.

There is no overall score. A profile that is better in one thing and worse in another is `mixed`, and so is an indicator that
improves in some seeds and worsens in others.

## Indicators

Computed from the stored routines at comparison time, so one added later also reads old snapshots. `sets.*` counts both sides
with the coefficients of the *before* snapshot; `nominalSets.*` with each side's own, so a change of accounting is visible as such.

| Prefix | Meaning | Reading |
|---|---|---|
| `technical.` | generation failed, empty or invalid session, repeated or unknown exercise, material, limitation, press protection, the engine's own time estimate over the declared one | lower is better; the small always-run test blocks on them for generated plans |
| `defect.` | known defects of the current engine: model time over the limit, the displayed time over the limit, outdated stored duration, percentage ramp on more than six repetitions, heavy squat or hinge without approach sets | lower is better, never blocking |
| `presence.`, `priority.` | a muscle, knee flexion or lateral delt work is present; sets an emphasis adds over the same profile without it | higher is better, never blocking |
| everything else | volume, exposures, patterns, openers, order, concentration, time use, approach sets | no better or worse |

`time.sensitivityOverLimit` is an assumption (second side of unilateral work, 1.5 minutes per approach set beyond two), not a
measurement of real sessions.

## Reading the technical indicators

- In editing routes they describe what the pure function leaves, which is not always a fault: an exercise the user adds may go
  over the declared time, and withdrawing a vetoed exercise may leave a session empty on purpose.
- The first baseline (engine 0.28.0, commit cd989d4) shows a violation in the plans it generated: with a shoulder limitation, some
  presses reach one repetition in reserve in the peak week (`technical.pressNotProtected`). That describes engine 0.28.0 only: the
  fix came later (engine 0.28.1, #333), so a snapshot of the current engine is expected to differ from the baseline there. The small
  test does not include such a profile; the engine is not changed here.

## Two durations

The engine decides with one estimate of a session (work, rest, transitions, the ramp of a heavy lift, techniques and supersets) and the
person is told another: the same one plus the approach sets that are really prescribed (the first two are covered by the fixed allowance
of the session, each one beyond takes 90 s) and the second side of the exercises that are done one side at a time. The second one is
what is stored (`SessionClosure`); the first one still limits the allocation, the techniques and the reorganisation of the days, until
the allocation is changed to use the second. Since engine 0.38.0 a last step fits every generated session to the maximum as shown (dense programs excepted, INC-062). So:

- `technical.overDeclaredTime` (blocking) judges the engine's own estimate: the plan the engine builds must fit.
- `defect.displayedOverDeclaredTime` (informative) counts the sessions whose displayed duration is over the declared maximum. It is
  expected to be zero for generated blocks since engine 0.38.0 (routes where a person adds work to a session may still exceed it).
- `defect.storedDurationOutdated` compares the stored minutes with the displayed estimate worked out again from the stored routine,
  independently of the closure. Snapshots taken before the two durations were separated (engine 0.31.0) read as outdated on it where
  they had approach sets beyond two or one-sided exercises, because they did not count them.

The approach sets and the displayed duration are provisional conventions (decisions D-P01 and D-P02), not figures from a guideline.

## Always run in CI

The sample definition, determinism, the technical limits on a few cases, and that the comparer reports a provoked harm, a provoked
catalog change and an altered snapshot. The full sample and the comparison do nothing without their variables.
