# F13.5 — Android specification: explanations, suitability and volume parts

Status: **specification only**. No Android file, `minSdk` or recommended version was changed. Every field named here is already served by the backend chain (pull requests 449–451 and this one) or is marked as not served. Nothing here needs an owner decision to start, except where "decision" is written.

The Android code referred to is in the app repository: `data/model/Models.kt`, `data/api/Apis.kt`, `data/repo/PlanRepository.kt`, `ui/workout/WorkoutScreen.kt` (swap popup), `ui/plan/SessionViewModel.kt`, `ui/plan/SessionScreen.kt`. Today the app reads `similarity`, `lostMuscles`, `lostFunctions` and `lessLoadable` of an alternative and ignores everything else; unknown fields are ignored by the deserialiser, so a new server field cannot break an old app.

## 1. Suitability of alternatives (swap popup)

**Backend:** served now, optional field `suitability` on each alternative (`GET …/exercises/{id}/alternatives`).

**DTO** (additive, nullable so an older server works):

```kotlin
data class SuitabilityDimensionView(val dimension: String, val state: String)
data class SuitabilityView(val category: String, val dimensions: List<SuitabilityDimensionView>)
// AlternativeView gains:  val suitability: SuitabilityView? = null
```

**Rendering rules** (`WorkoutScreen.kt`, where `alt.similarity` is read today):

| `category` | Label key | Treatment |
|---|---|---|
| `matches` | `alt_suit_matches` | neutral label; "same on what the catalogue compares" in the detail |
| `close` | `alt_suit_close` | neutral label |
| `partial` | `alt_suit_partial` | neutral label + one line naming the main loss (from `dimensions` with state `lost`/`lower`) |
| `different` | `alt_suit_different` | neutral label + the loss line; choosing stays one tap |

* Colours are neutral (no red/green judgement); the label is text, not colour alone (accessibility).
* A `state` the app does not know is not shown. A dimension in `notCompared` is **not** shown as a good or a bad thing: the detail may say "not compared" or omit it.
* If `suitability` is null (older server) the current `similarity` presentation is kept unchanged.
* Never show "equivalent", "better", a percentage or a score.

**Strings:** one label key per category, one per dimension, in the 28 languages; new texts follow the existing process (default language first, translations marked for native review). **Decision before release:** the final wording of the four labels.

## 2. Explanation of an exercise

**Backend:** served by the chain once merged and deployed; consumed by nothing yet. Contract `explanation-api/1` in `f13-5-engine-facts-and-explanations.md`.

**Endpoint** (`Apis.kt`): `GET api/v1/plans/current/sessions/{sessionId}/exercises/{exerciseId}/explanation`; answers: 200, 402 (not premium on a locked plan — not expected here: lapsed users get 200 with `access = "history"`), 404 (no plan, session or exercise), 400 `not_allowed` (manual plan).

**DTOs:**

```kotlin
data class ExplanationFactView(val code: String, val values: Map<String, String>)
data class ExplanationSectionView(val aspect: String, val basis: String, val facts: List<ExplanationFactView>)
data class DecisionLinkView(val adaptationId: String, val author: String, val kind: String, val originalExerciseId: String?, val replacementExerciseId: String?, val decidedAt: String, val basis: String)
data class DecisionExplanationView(val exerciseId: String, val author: String?, val engineReasonApplies: Boolean, val basis: String,
                                   val sections: List<ExplanationSectionView>, val chain: List<DecisionLinkView>, val endedBy: String? = null)
data class EngineRecordView(val origin: String, val recordedAt: String, val engineVersion: String, val complete: Boolean, val decisionId: String? = null)
data class ExplanationResult(val contract: String, val access: String, val readOnly: Boolean, val explanation: DecisionExplanationView, val engineRecord: EngineRecordView? = null)
```

**Screen** (a bottom sheet opened from the exercise row of the session screen; Material 3; Premium entry point decided separately):

1. Header: exercise name (from the catalogue the app already has) and who decided (`author`: engine / you).
2. One block per `section` whose `basis` is not `NotApplicable`: aspect title, then one line per fact built from the fact code; `NotRecorded` shows "Not recorded" in a muted style; `Partial` shows the facts plus "incomplete".
3. `chain` as a short history (swap by you, replaced by the engine because of a limitation, …).
4. Footer: `engineRecord.origin` and date when present. If `access = "history"`, a quiet line "Premium ended: you can still read what was recorded".

**Fact codes the app must render** (unknown codes are skipped, never shown raw): `NEED.GAP`, `NEED.MUSCLE_BELOW_RANGE`, `DECISION.CRITERION`, `DECISION.CONSIDERED`, `ALTERNATIVE.LOST`, `PRIORITY.POOL_POSITION`, `CONSTRAINT.REMOVED`, `CONTINUITY.ROTATION`, `VOLUME.CHANGE`, `VOLUME.CAUSE`, `PARTICIPATION.NOT_ESTIMATED`, `PARTICIPATION.UNKNOWN`, `COMPARISON.FINDER`, `AUTHOR.*`, `UNCERTAINTY.*`. Each gets a template key `expl_<code>` with named placeholders filled from `values`; no arithmetic and no rounding in the app beyond locale number formatting (decimals use the user's locale, as elsewhere).

**Never**: infer a reason that the response does not carry; show a ranking position as a score; show anything for `NotApplicable`; call the route for a manual plan.

**Decisions before release:** where the entry point lives and how much detail is shown by default; whether to gate the row itself (Premium) or only the content (the route already answers by access).

## 3. Volume parts (direct, secondary, total equivalent, no magnitude, unknown)

**Backend today:** statistics (`ProgressView.muscles`) already serve per muscle and week: `setsByWeek` (effective sets, the total equivalent), `directSetsByWeek` (direct part), `notEstimatedSetsByWeek` and `unknownSetsByWeek` (null when none). Volume changes of a decision (`VOLUME.CHANGE`, `PARTICIPATION.*`) come in the explanation. **Not served and not to be invented:** performed volume per window (needs the owner's decision on audience, window, tier); the secondary part as its own field (it is `setsByWeek − directSetsByWeek` today, which the app may show as "indirect" but must not treat as an independent figure).

**DTO change** (`MuscleVolume` in `Models.kt`, additive and nullable): `directSetsByWeek: List<Double>? = null`, `notEstimatedSetsByWeek: List<Double>? = null`, `unknownSetsByWeek: List<Double>? = null`.

**Presentation rules:**

* Total equivalent = the existing figure; direct = the new list when present; indirect = total − direct, shown only when direct is present.
* "Takes part, amount not estimated" and "participation unknown" are shown as **separate notes with their set counts**, never as zero, never added to the total, and never hidden when non-zero.
* A null list means "this server/plan says nothing": the screen is exactly as today.
* Historical biceps/triceps targets and units are not changed by the app.

**Screens and strings affected:** the muscle volume chart/detail of the statistics screen and the block summary (`BlockMuscle` carries one figure; it stays as is until the performed-volume decision). New strings: direct, indirect, total equivalent, not estimated, unknown, and their short explanations, in the 28 languages.

## 4. Delivery, tests and validation

* One separate Android delivery (own branch and pull request in the app repository) after the backend chain is merged and deployed, so the app ships once with all three parts.
* Unit tests: DTO parsing with and without each new field (old server, new server); rendering rules per category/basis/state; unknown codes skipped.
* **Device validation (not done):** Xiaomi/HyperOS release candidate — popup labels, explanation sheet (all bases), volume notes, dark/light themes, large text, and a lapsed-Premium user.
* `minSdk` and the recommended version do not change with this delivery; if the delivery ever needs to, the owner is told with the exact values before anything is touched.

## Status after F13.6

Sections 1 (suitability), 2 (explanation sheet) and 3 (volume parts) are implemented in the Android F13.6 branch (not merged, not validated on a device). Deviations from this specification: the entry point is a link "Why this exercise?" on each exercise of the session screen (generated plans only); the volume parts are shown in the muscle rows of the progress screen (direct, secondary as total minus direct, and the equivalent total, plus separate notes for sets without a magnitude and with unknown participation); the block summary is unchanged. Remaining owner decisions: the final wording of the four category labels, whether the entry point should be gated by Premium in the interface (the route already answers by access), and the performed-volume policy (audience, window, tier), which is not implemented.

