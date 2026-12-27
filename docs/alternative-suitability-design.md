# Suitability of alternatives in the swap popup (functional design)

Status: approved for the roadmap; **design only**. The alternatives search and the current popup are unchanged. This document defines what can be shown from data that already exists, what cannot, and what a first backend and Android delivery would be.

Proposal as approved: show, for each alternative exercise in the swap popup, how far it keeps the purpose of the exercise it replaces.

## Level A — What it means for people

Today the popup lists replacements and the backend already knows, for each pair, one of three statements: **same**, **similar** or **different**, plus which primary muscles and direct functions the replacement loses and whether it takes clearly less load. The app can show this as a small label and an optional detail so that a user who swaps understands what they give up.

What can be said honestly, and what cannot:

* The catalogue can compare movement pattern, primary muscles, the muscles each exercise works and how much, the functions served, and how far each can be loaded. That is all it knows.
* The catalogue cannot say two exercises build the same muscle equally well. No exercise has its own evidence for that (the catalogue alternatives study reached the same conclusion). "Same" therefore means "identical on everything the catalogue compares", not "equivalent". Measured on the real catalogue, 53 % of the pairs the search returns are "same"; calling those "equivalent" would claim a lot more than the data supports.
* Working the same muscles is not enough to be called a good replacement: the search only calls a pair "same" when the muscles, their weights, the functions and the loading ability all match.

### Proposed presentation

Four levels, each derived by a fixed rule from facts the search already returns. They are a presentation, not a scientific classification.

| Level (working label) | Rule | Pairs in the real catalogue* |
|---|---|---|
| Same on what the catalogue compares | search says same | 638 |
| Close | similar, and not clearly less loadable | 56 |
| Partial: keeps the muscles, takes less load | similar and clearly less loadable | 260 |
| Changes the stimulus | different (a primary muscle or a direct function is lost) | 240 |

\* 1,194 pairs: every exercise against its best ten alternatives, no exclusions, no profile filters (a measurement, repeated by a test).

Each alternative would also show: the muscles and functions it **keeps**, the ones it **loses**, and a plain warning when the level is partial or changes the stimulus ("you lose X"; "you will not be able to load it as much"). Equipment is not a level: the search already offers only what the user's material allows.

Not adopted, and why:

* **"Equivalent"** as a name: it would present a catalogue match as equal hypertrophy, which no data shows. The first level keeps the catalogue's wording.
* **"Poorly suited"** as a name: a different exercise can be exactly right for a user (an injury, a missing machine). "Changes the stimulus" states the fact without judging the choice.
* A numeric score: arbitrary, and it hides which fact produced it.

## Level B — Technical design

### Source of truth

`TrainingExerciseAlternativeFinder` returns, per alternative: `Similarity` (`same`, `similar`, `different`), `LostMuscles`, `LostFunctions`, `LessLoadable`. Nothing in this design changes how it ranks or what it returns today.

### Compatibility with D-35

D-35 is about curating the catalogue: it classifies candidate exercises by evidence, in two levels (equivalent, functional). That research found no per-alternative hypertrophy evidence and added nothing. It is a different question from "how close is this swap" and does not feed the popup. The popup must not borrow D-35's word "equivalent": the two meanings would be confused.

### Data checks (test `AlternativeSuitabilityDataTests`)

On the real catalogue: a pair called "same" never loses a muscle or function and is never less loadable; any pair with a loss is "different"; the finder is deterministic over the whole catalogue. The distribution above is written by the test.

Findings that shape the design: 260 of the 316 "similar" pairs are similar only because the replacement takes clearly less load, so splitting "similar" by that flag turns one vague bucket into two meaningful ones; of the 240 "different" pairs, 131 lose a primary muscle and 106 a direct function (some both; a few are hinge-versus-thrust pairs), and the lists already name what is lost.

### Proposed contract (additive, optional)

On the existing alternative item of the swap endpoint, an optional object, absent for older servers and ignored by older apps:

```
suitability: {
  level: "same" | "close" | "partial" | "changesStimulus",   // derived by the rule above, never stored
  keptMuscles: [...], lostMuscles: [...],
  keptFunctions: [...], lostFunctions: [...],
  lessLoadable: bool,
  basis: "catalogComparison"                                   // says where it comes from
}
```

* The level is a pure function of `Similarity` and `LessLoadable`; kept lists are the original's primary muscles and direct functions minus the lost ones.
* Codes are stable identifiers; all wording and translations live in the app's string resources and the server's reason-code catalogue.
* The decision record of a swap (`COMPARISON.FINDER`) already stores the finder's statement; the level is recomputed from it, never stored separately, so an old swap keeps the meaning it had.
* No change to `minSdk` or to the recommended app version.

### Android design (for a later delivery)

In each row of the popup: the level as a short label with a neutral colour (no red/green judgement), one line naming the main loss when there is one, and an expandable "what changes" with kept and lost items. Choosing an alternative stays one tap; a partial or changes-the-stimulus choice shows the warning before confirming, not instead of letting the user decide.

### Information the catalogue lacks

* Progression ability beyond the loading ability tier.
* Known limitations of an alternative (posture or knee-position attributes: open item INC-130).
* Any hypertrophy equivalence per pair.

None is needed for the first delivery. If an attribute is wanted later, the minimum model is a coded, validated attribute on the exercise (not on a pair), with a named source, a professional review, a test over the real catalogue and a catalogue hash change recorded; no relation or coefficient is introduced without evidence.

### Deliveries

1. Backend: the pure level function, the optional contract field, tests (pure function, the real-catalogue invariants, golden of the distribution), no change to ranking.
2. Android: popup row, detail and warning; translations; screenshots.
3. Optional: attribute work above, only if the owner approves the source.

### Owner decisions before building

* Final wording of the four labels (the working labels above are not user text).
* Whether to keep "close" and "partial" separate (recommended: yes).
* Whether the level also appears in the swap's history entry (recommended: yes, recomputed from the stored finder statement).

## As built (F13.4)

The backend classification is implemented (`TrainingAlternativeSuitability`) with the owner's four categories: *matches*, *close*, *partial*, *different* (Spanish: Coincide, Cercana, Parcial, Diferente). The category is a pure function of the finder's output and the dimensions list; the field is `AlternativeView.suitability`, optional. It differs from the proposal above in two points: the level is carried as `category` with a `dimensions` list (state per dimension) instead of kept/lost lists, and the three dimensions the catalogue cannot compare are always `notCompared`. See `f13-4-recorder-api-suitability.md`. The Android popup is not implemented.

## Android implementation (F13.6)

The swap popup now shows the four categories (Matches, Close, Partial, Different) from the `suitability` field, on the same card as before and without a second search. Each category keeps its own label (no number, no order); a short hint is added for matches, partial and different only. From `dimensions`: the primary muscles and direct functions are said as kept only when the state is `kept`; losses reuse the existing "no longer works directly" line; a different pattern and a lower load are stated from their own dimensions; the three dimensions the catalogue cannot compare are named once as "not compared" and never as good or bad. An older server (no `suitability`) or a category the app does not know keeps the earlier similarity presentation unchanged. The word "equivalent" is not used anywhere.

Texts are in all 28 languages and need native review (see the Android pull request).

