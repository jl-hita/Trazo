# Dumbbell loads: what a logged weight means today (audit, no behaviour change)

Status: audit of 28 December 2026. **Superseded on 29 December 2026 by `docs/dumbbell-load-convention.md` (the owner adopted the convention and it is implemented); this file stays as the record of the audit.**

Original status: audit of 28 December 2026. Read-only: nothing in the runtime, the catalog or the stored data was changed. It supports roadmap item X-2 (PR #466 is untouched); the decision it asks for belongs to the owner.

## Finding
**TRAZO has no convention.** Every consumer treats the logged weight (`WeightKg` of a set) as an opaque number "counted the way the person logs it": `LoadAvailability` says so in its own documentation ("per hand, total, stack mark"), and nothing multiplies or divides it by a number of implements.

| Consumer | What it does with the weight | Effect of the missing convention |
|---|---|---|
| Next-load recommendation and load questions | Takes loads only from what the person answered (available loads) and from their own history; never from the kind of equipment | Consistent, as long as the person is consistent for that exercise |
| Estimated one-repetition maximum (Epley, `LoadEstimation`, `ProgressCalculator`) | `weight × (1 + reps/30)` on the logged number | The estimate is of the *logged quantity* (one dumbbell or the pair); it cannot be compared with a barbell lift |
| Tonnage (`ProgressCalculator`, sum of weight × repetitions) | Sum of the logged numbers | A dumbbell exercise logged per dumbbell counts half of the same work logged as a pair; tonnage is also not comparable between exercises |
| Progression and history | Relative to the person's previous logs of the same exercise | Fine within one exercise; a change of habit looks like a jump or a drop |
| Hypertrophy stimulus, volume and priorities | **None**: they use sets, never kilograms | No effect |
| Catalog | No field says how many implements an exercise uses. `isUnilateral` does not say it either (a bilateral curl uses two dumbbells, an overhead triceps extension or a pullover uses one held with both hands) | The convention cannot be derived from the data |

Android shows and asks for the number without saying what it is.

## Inventory
30 of the 155 catalog exercises list a dumbbell as required equipment: 25 bilateral and 5 unilateral (`bulgarian-split-squat`, `dumbbell-single-leg-calf-raise`, `reverse-lunge`, `single-arm-db-row`, `walking-lunge`), including the two D-35 exercises (both bilateral by the flag, both one dumbbell in practice). No exercise carries a load-mode field in the seed. A classification of "one implement", "two implements", "one implement held with both hands" would have to be done exercise by exercise by someone who decides it; it is not inferable.

## Why nothing was implemented
* The indicator the owner asked for (a small "i" saying whether the weight is per dumbbell or the sum of both) would have to state a rule that does not exist. Showing one without it would present a guess as the convention.
* Recorded history cannot be interpreted: nothing says which convention each person used. The roadmap forbids reinterpreting it silently, and so does this audit.

## Decision needed (owner)
1. The convention for entry and display. Recommended: **weight of one dumbbell** for two-dumbbell exercises, and the weight of the single implement when only one is used. Reasons: it is how dumbbells are labelled and picked up, it matches the available loads people can name (a pair of 20 kg is "20"), and it keeps the next-load recommendation in the numbers on the rack. Alternative: the sum of both, which is better for tonnage and for comparison with a barbell, and worse for everything the person actually handles.
2. Whether the two-implement / one-implement classification is stored per exercise (a new catalog field, needed to show the right hint and to compute an honest total tonnage) or only stated in the hint text.
3. What happens to history: kept as logged (recommended), with the hint explaining the convention from a date on.

Once decided, the work is small: the field and its seed values, the hint on the set entry screen (contextual, one line, like the hypertrophy "i" of the wizard), tonnage shown separately as a derived total, and regression tests of the three places above. Until then, the only honest statement the app can make is the current one: the weight is the one you type.
