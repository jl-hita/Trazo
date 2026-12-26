# F13 — Explainability contract (data, not text)

Status: contract and pure builder, tested. No endpoint, no screen, no text templates. It changes no behaviour.

## Level A — What it means for people

An explanation of "why is this exercise here" must come from something TRAZO actually decided and wrote down. The contract below says what an explanation may contain, and refuses to contain anything else:

* Nine separate aspects: the exercise's own priority; the need of the programme it covers; why it was chosen over the others; material and compatibility limits; continuity with earlier exercises; volume changes and why; direct and secondary work; what is uncertain; and who decided.
* Each aspect says how much of it can be shown: **demonstrated**, **partial**, **not recorded** (it exists but nothing stored proves it) or **not applicable** (it does not exist for this decision).
* If the user made the choice, the engine's reasons are **not applicable**. They are not shown even if the engine had recorded them for the exercise that was replaced.
* If the engine made the choice and nothing was recorded, the answer is "not recorded". No reason is invented afterwards.
* Work where an exercise takes part but nobody has estimated how much is stated as that; it is never shown as zero and never added to a total.
* Free users with a manual plan receive no explanation, because nothing was decided for them. A user whose Premium lapsed keeps reading the explanations already recorded for a generated plan.

## Level B — Technical contract

`src/Trazo.Application/Planning/DecisionExplanation.cs`.

* `ExplanationBasis`: `Demonstrated`, `Partial`, `NotRecorded`, `NotApplicable`.
* `ExplanationAspects`: `intrinsicPriority`, `programmaticNeed`, `choiceAgainstOthers`, `constraints`, `continuity` (the five engine reasons), `volumeChange`, `participation`, `uncertainty`, `authorship`.
* `ExplanationFact(code, values)`: a stable code and its values. There is no sentence anywhere in the contract. Templates, translations and the "never say" list belong to the catalogue of reason codes (F13.1), which is not part of this delivery.
* `DecisionExplanations.ForSlot(slot, decision, engineFacts, volume)` builds one `DecisionExplanation` (`decision-explanation/1`). Inputs are only stored things: the slot's authorship chain, the stored decision, the engine's recorded selection facts (null until the selection recorder exists) and the volume change read from stored prescriptions.
* Overall `basis` is demonstrated only if every applicable aspect is; partial otherwise; not recorded only if none of the applicable aspects is.

### Rules the builder enforces (each has a test)

1. Engine reasons exist only while `EngineReasonApplies` (nobody changed the exercise). Otherwise the five aspects are `NotApplicable` with no facts.
2. Engine facts absent → `NotRecorded`; truncated → `Partial`; never filled.
3. A swap by the user yields `AUTHOR.SWAP`, `AUTHOR.SUPERSEDED` (the engine's earlier selection and any earlier user decisions) and `COMPARISON.FINDER` with the search's own category. `similar` is not renamed and the word "equivalent" never appears.
4. Volume facts (`VOLUME.CHANGE`, `VOLUME.CAUSE`) carry before, after, difference, direct and secondary credit, the responsible exercises and the author. The cause of a swap is `SWAP` with author `user`.
5. `PARTICIPATION.NOT_ESTIMATED` and `PARTICIPATION.UNKNOWN` carry set counts, never an amount.
6. The `uncertainty` aspect lists, by aspect, what is not recorded or partial.
7. Same stored input → same output, whatever the order of the stored rows.

### Free and Premium

`ExplanationPolicy.For(premium, generatedPlan, lapsed)`: a manual plan never has explanations; Premium with a generated plan reads everything; a lapsed user with a generated plan reads the recorded history, read-only; a Free user without a generated plan reads nothing. Explanations accompany an automated decision and are not a decision: the contract contains no recommendation and no promise of adaptation.

### What is missing before a screen can exist

* F13.1: the reason-code catalogue with templates and translations.
* F13.2: the selection recorder that fills `EngineSelectionFacts` (priority, need, choice against others, constraints, continuity).
* F13.4: the read endpoint under the existing subscription filter.
* Owner decision: presentation (where it appears, short or expanded form) and the lapsed-user rule, which is a product choice.

## Update (F13.5)

The engine facts of the contract are now stored and read: see `f13-5-engine-facts-and-explanations.md` (table `plan_engine_facts`, schema `engine-facts/1`, answer layout `explanation-api/1` with the `engineRecord` provenance object). A section whose facts were not stored still reads `NotRecorded`; a record that is cut, whose observer failed, or that a later engine decision touched reads `Partial`.

## Update (F13.6)

Android now consumes the contract (Android repository, F13.6 pull request, not merged). What the app does with each part:

* `contract` must start with `explanation-api/1`; anything else reads as "unavailable". Fields are only ever added, and unknown ones are ignored.
* **Five states, never mixed:** recorded (complete engine record, or a stored decision of the user), incomplete (`engineRecord.complete = false`, every stored fact still shown), not recorded (an engine exercise with no `engineRecord`), manual plan (the app does not call the route; a 400 from the route is read as the same state), unavailable (error, unreadable answer, unknown contract).
* `access = "history"` (a lapsed Premium) shows the recorded reasons with one quiet line; the app invents no other rule.
* Fact codes are translated from one catalogue (`ExplanationModel`); a code the app does not know is kept with a fallback sentence that shows its code and values, never hidden. `NotApplicable` sections are left out, `NotRecorded` ones are named once.
* Numbers come as invariant text and are only formatted for the language (no arithmetic, no rounding beyond the locale).

Review of F13.5 questions made for this delivery: (1) deletion paths: account deletion removes the rows explicitly and the foreign keys cascade; no other path removes them. (2) Pairing by week and title: **a defect was found and fixed in the F13.6 backend branch** (sessions of one week with the same title cannot be told apart, so none of them is claimed; regression test added). (3) `complete = false` hides nothing: stored facts are still returned, only marked. (4) A new session time writes no new reasons and reads as "no new reasons", while a later decision on the session reads as "incomplete"; the two are different states.

