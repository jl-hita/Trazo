# Catalog alternatives (D-35)

Status: the research and the what-if evaluation changed nothing in the production catalog, the experimental candidate set (hash `513a9784b2197c764390f0e7e375ff6273673cc99f9bc017818a495903ad606c`), the coefficients, the selection rule or the active configuration. A later, separate decision of the owner added two exercises to the seed; see "Owner-authorised additions" below. The research conclusions and the historical A/B/C results are unchanged by it.

## What was done

Thirty-two candidate alternatives were reviewed in two levels (equivalent first, functional only if no equivalent exists) for calves, lats, triceps, quadriceps, deltoids, chest and hamstrings. Most candidates the brief named already exist in the catalog (mostly classified `Medium`); eight do not exist.

## Findings

* No candidate has enough exercise-specific hypertrophy evidence to enter the experimental set. Absence of a trial is recorded as "pending evidence", never as rejection.
* The selection hierarchy is not relaxed (D-27): adding a `Medium` exercise to a group whose best tier is already `High` changes nothing; only a single-member best tier gains from a new member, and a new `High` needs evidence.
* A test-only what-if (five hypothetical exercises added to a copy of the catalog) lowers exact repetition of hypertrophy accessories from 80.7 % to 70.2 %. Most of that drop comes from a two-leg standing calf raise that is the same stimulus as the existing one-leg exercise, so it is not reported as a gain. The dumbbell pullover adds a real option (lat isolation without a cable); its value as stimulus is not demonstrated.
* Deltoid portion coverage is unchanged (96.9 / 86.9 / 56.9 %). The dumbbell lateral raise is still not promoted.
* The catalog cannot distinguish leg-curl postures or knee position in calf raises; that needs an attribute and a validated source (INC-130).

## Evaluation code

`tests/Trazo.UnitTests/EngineConfig/Sequential/SeqAlternatives.cs` (test project only). The report is written when `TRAZO_D35_REPORT_DIR` is set and is byte-identical across processes. Nothing under `src` references the hypothetical exercises (guarded by a test).

## Decisions left to the owner

1. Whether to add any of the evaluated exercises to the catalog (recommended: at most the dumbbell pullover, provisionally).
2. Whether to remove the equipment requirement of the Nordic curl.
3. Whether to introduce posture and knee-position attributes.
4. Whether to raise any `Medium` exercise to `High`, which needs evidence and a professional review.

## Owner-authorised additions (later decision)

After the research, the owner authorised adding two exercises provisionally. The authorisation covers only these two; it does not raise any priority, change any coefficient or answer the open decisions below. Existence in the catalog, the muscle function attributed, the intrinsic priority, availability for selection and the scientific evidence are kept apart.

| | Dumbbell pullover | Seated dumbbell overhead triceps extension |
|---|---|---|
| Id | `dumbbell-pullover` | `seated-dumbbell-overhead-tricep-extension` |
| Material | dumbbell, bench | dumbbell, bench (with a backrest) |
| Pattern / mechanic | `Accessory` / isolation | `Accessory` / isolation |
| Counts as a set for | Lats (1); Chest and Triceps listed at 0 | Triceps (1) |
| Muscle functions stated | none | none |
| Minimum experience | Intermediate (loaded overhead shoulder range) | Beginner (sibling of the standing exercise) |
| Selection priority | 50 (below `straight-arm-pulldown`, 58) | 50 (below `overhead-tricep-extension`, 66) |
| Candidate cell | none while it is not active | Triceps = Medium / indirect evidence / low / `OVERHEAD-ANALOGY` |
| Available for selection | **no** (`isActive: false`) | yes |

**Pullover.** A shoulder extension from an overhead position with one dumbbell, lying across or along a bench. It is classified as a functional alternative that works the shoulder extensors with a potential emphasis on the lats, not as equivalent to a pulldown, pull-up or row. The lats share the work with the pectoral (sternal fibres), the teres major, the long head of the triceps and the posterior deltoid, and the model cannot tell how the load divides. The dumbbell version has a resistance that is greatest when the arms are near horizontal and small at the stretched end; it is limited by the grip and by shoulder mobility. No trial of hypertrophy was found; only EMG and isometric work, which is not evidence of growth. If the cell is added on activation, the most prudent one the system can express is Lats = Medium / reasonable inference / low / `ISOLATION`.

**Seated overhead extension.** An elbow extension with the shoulder elevated and the back supported. The only trial on this position compared cable extensions overhead and with the arm neutral and found more triceps growth overhead (Maeo 2023, abstract only); it did not test a seated dumbbell version, so the cell is indirect, low confidence and Medium, not High. It is not equivalent to a lying extension (different shoulder angle) or to a cable extension (different resistance profile). The standing dumbbell exercise already allows sitting, so this is a close variant whose real differences are back support and the need for a bench; the model has no attribute for either.

**Why the pullover is not active.** Making it selectable changes what the productive generator builds. In the block-to-block continuity guard (`BlockVarietyTests`) the pairs that lose all direct rear-deltoid work rise from 8 to 20 (ceiling: `FunctionContinuityRule.MaxDirectLosses`); the twelve new ones are all home plans of 3 days with dumbbell and bench, because the first lat isolation available to them now takes a slot that went to a rear-deltoid exercise. Raising a reviewed ceiling is not part of the authorisation, so the exercise stays in the seed but not selectable. A test reproduces the comparison and fails when the pullover could be activated. Activating it is a one-line change (`isActive`) plus the cell above, once the owner decides what to do with that ceiling.

**What the sequential evaluation shows** (`TRAZO_D35_REPORT_DIR`, file `evaluacion-incorporaciones.txt`, the pullover activated only in a test copy): the pullover replaces `straight-arm-pulldown` (162 holes, partial overlap) and the chest fly (68 holes, a chest slot becomes a lat slot); exact repetition of hypertrophy accessories falls from 80.7 % to 77.3 %; the seated extension is chosen only in strength (12 holes) and only in place of the standing one, because it is ranked Medium against a High. Deltoid portion coverage does not change. A lower repetition is not reported as a better stimulus.

## Final state after D-38

The text above is the history and is kept. The current state is:

* Candidate set hash of the whole current catalog (155 exercises): `e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b`; the set of the 152 exercises of the historical report is `2d3079ad243ff57edbe39f268947638efe46d21bf80a37e355ac18e2ba032312` (it was `513a9784…`). Each differs from its previous value by one cell only: `seated-calf-raise` passed from indirect to direct evidence; see `docs/seated-calf-evidence-d38.md`. The historical report is still reproduced exactly by putting that cell back.
* Pullover: decided to stay inactive, without a cell; see `docs/pullover-decision-d38.md`. The "decision left to the owner" about the pullover and its ceiling is closed.
* Translations of the two added exercises were reviewed in the 28 languages (`docs/d35-translation-review-d38.md`); no native review.
