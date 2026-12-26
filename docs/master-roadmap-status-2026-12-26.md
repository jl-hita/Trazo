# Master roadmap — state of the work and order of execution (26 December 2026)

This is the repository's statement of where the training-engine and explainability work really stands, what blocks what, and the order that minimises waiting and repeated work. It records a state; it decides nothing for the owner. Where something is only documented or sits in an open pull request, it is not called done.

## Level A — Reading guide for people

TRAZO's engine is the part that builds and adapts training plans. The work since the last roadmap fell into four streams:

1. **The muscle model** (how much each exercise works each muscle, and how that is declared): the data model, validation and reading are built and tested; the numbers themselves were researched and are not changed by this work; a candidate set exists but is **not active**. The transition from the current "explicit fallback" policy to excluding unestimated work from volume is **not proposed** until the conditions listed in the F12.20 document hold.
2. **Who decided what** (authorship and substitutions): recorded for every plan-changing operation in the open pull request chain (swaps, additions, edits, day and limitation changes, regenerations, adaptations); not live until merged and deployed.
3. **Explanations** (a Premium feature): the data contract, the builder, the route with its Premium rules and the recorder exist and are tested; the engine's own reasons are not yet stored, and the text and screens do not exist.
4. **Suitability of alternatives in the swap popup**: the backend classification and field are built and tested; the popup in the app does not show it yet.

Four things need people rather than code: owner decisions, a physical-device check on Xiaomi/HyperOS, native-speaker translation review and the professional review of the engine. They are listed separately so they never hold back work that does not depend on them.

## Level B — State, dependencies and order

### 1. Status by item

Classes: **Merged** (in `main`); **Open PR** (implemented, not merged); **Needs integration** (built, not wired to its consumer); **Owner decision**; **External validation**; **Not blocking 1.0**; **Needed for 1.0**.

| Item | Status | Class | Evidence / note |
|---|---|---|---|
| Engine phases 0–7 (baseline, session closure, roles, muscle model, selection, volume, home catalogue, learning) | Merged and deployed | Merged | per the dossier master roadmap; professional validation pending |
| G3 engine configuration store and deploy smoke | Merged and deployed (20 Dec) | Merged | readiness in `/health/ready` |
| F5.x shadow comparison, F9 objective priorities (support) | Merged, not activated | Merged | activation is an owner decision |
| F5.8 hierarchical rule replay | Open PR 409, inert | Open PR | preserved untouched |
| Decimal contribution chain (F12 base) | Merged (PRs 428–435) | Merged | no active effect |
| Research rounds F12.x (registry versions, proposal editions) | Open stacked PRs 436–446 | Open PR | documents and tests; no coefficient is active |
| F13 design: Premium explanations | Open PR 447 (based on `main`) | Open PR | documents only |
| F12.19 estimability and policies | Open PR 448 | Open PR | candidate layer, inert |
| F12.20 declaration, volume breakdown, performed volume | Open PR 449 | Open PR | CI green; owner confirmed the declaration location (D-134) |
| F13.3 authorship, supersedes, explainability contract, suitability design | Open PR 450 | Open PR | based on 449; CI green |
| F13.4 all decision kinds recorded, selection recorder, explanation route, suitability classifier | This delivery | Open PR | based on 450; see `f13-4-recorder-api-suitability.md`; route not live until merged and deployed |
| Selection recorder (F13.2), composed observer and storage of the engine's reasons (F13.5) | Implemented, connected to new plans, next blocks and days changes, persisted in an append-only table, tested (PostgreSQL in CI) | Open PR | based on 451; inert until merged and deployed; plans generated earlier read "not recorded" |
| Reason catalogue (F13.1) | Fact codes defined in the contract; no user text | Needs integration | wording belongs to the apps |
| Explanation endpoint and Premium filter (F13.4, contract `explanation-api/1` in F13.5) | Implemented and tested (PostgreSQL variants run in CI) | Open PR | Premium / lapsed-history / manual-plan rules in place; reads the engine's stored reasons; no screen consumes it |
| Explanation screens (F13.5) | Not started | Needed for the Premium feature | owner decision on presentation first |
| Android presentation of the volume parts (D-137) | Specified (`f13-5-android-specification.md`), not built | Needs integration | server fields are additive and optional; apps ignore them today |
| Performed-volume endpoint or screen | Not started | Owner decision | audience, window, Free/Premium |
| Suitability of alternatives, backend field | Implemented and tested | Open PR | four categories; additive optional field |
| Suitability in the swap popup (Android) | Specified, not built | Needs integration | owner decision on labels, strings in 28 languages, device check |
| Explanation screen (Android) | Specified, not built | Needs integration | owner decision on entry point and detail; device check |
| Recording the remaining decision kinds (limitation swaps, day changes, durable adjustments, engine adaptations) | Implemented and tested | Open PR | regeneration semantics in `f13-4-recorder-api-suitability.md` |
| Policy C to B transition | Not proposed | Owner decision | seven conditions, several unmet |
| Biceps and triceps target recalibration | Pending | Owner decision / External validation | blocked by evidence and decision, not by code |
| Native-speaker translation review (28 languages) | Pending | External validation | does not block code; blocks claiming review quality |
| Physical validation on Xiaomi/HyperOS | Pending | External validation | closed-test build; one device class |
| Professional review of the engine | Pending | External validation | provisional acceptances stand; see section 4 |
| Legal text, security review C-2, D6 | Pending | Needed for 1.0 | owned by the launch roadmap (issue 48) |
| Final validation of generation, substitution, progression, recovery and statistics | Pending | Needed for 1.0 | one scenario set across all five |
| Final documentation block (history, plain-language, architecture, commented code) | Pending | Needed for 1.0 | already required by the owner |

### 2. Dependencies

| Work | Needs first |
|---|---|
| Engine reasons in the explanation route | storing the recorder's facts (additive column) and an observer composite; owner decision |
| F13.5 screens | F13.4; owner decision on presentation |
| Remaining decision kinds recorded | F13.3 record (done); each is independent |
| Swap-popup suitability, backend | Done in the open chain |
| Swap-popup suitability, Android | Backend field |
| Performed-volume endpoint | Owner decision (audience, window, tier) |
| Android volume parts | Owner decision on whether to show them; backend already serves them |
| C to B transition | Biceps/triceps decision, inherited-value marking, Android parts, regression and reversibility evidence |
| 1.0 | Closed-test results, legal text, security review, device validation, final validation set |

### 3. Recommended order

1. Merge the open chain in order (409 on its own; 436→446; 447 on `main`; 448; 449; this delivery). Merging is the owner's, and nothing in it activates behaviour.
2. Backend, done in the open chain: the swap-popup suitability function and field; the other decision kinds recorded; the explanation route.
3. Wire the selection recorder to storage (owner decision), then expose engine reasons.
4. Owner decisions in one sitting: popup labels; presentation and lapsed-user rule for explanations; performed-volume audience; whether to show volume parts in the app.
5. One Android release carrying the popup suitability, the volume parts and the explanation entry point, so the app is released once for all of them and the physical-device check covers them together.
6. Final validation set across generation, substitution, progression, recovery and statistics.
7. 1.0 preparation: legal, security, closed-test exit, documentation block.

Parallel from the start: translation review and professional review requests (long lead time, no code dependency).

### 4. How review does not become an open-ended block

* **Needs external validation before 1.0:** the physical-device check (one device class), the native review of the languages the product presents as supported, the legal text.
* **Can be settled with evidence already available:** the volume and decision contracts (tested), the alternatives presentation (measured on the catalogue), the migration-free storage of decisions.
* **Provisionally accepted and carried to 1.0 as documented limitations:** the engine's professional review (each phase records its provisional acceptance), the estimated coefficients of the candidate set, the 0.5 credit limits for biceps and triceps. Each has a named reopening condition, so none is blocked indefinitely.

### 5. Proposed exit criteria for 1.0 (for owner approval)

1. The closed test has run its required period with no unresolved crash or data-loss defect.
2. Legal text and security review done.
3. Device validation on Xiaomi/HyperOS of the release candidate, including the swap popup, the volume parts and the explanation entry (if shipped).
4. The final validation set passes across generation, substitution, progression, recovery and statistics, on the final engine version.
5. Every provisional acceptance listed with its limitation in the user-facing and technical documentation.
6. Subscriptions and Premium gating verified: no explanation or adaptation reaches a Free manual plan.
7. The documentation block delivered.

### 6. What the F13.4 and F13.5 deliveries did and did not do

F13.5 (based on 451, pull request 452): composed observer; storage of the engine's own reasons connected to new plans, next blocks and days changes; explanation contract `explanation-api/1`; Android specification. Not done: a screen, a session-time recording, reasons for plans generated earlier, performed volume.

F13.4:

Did: record every plan-changing decision kind with authorship and regeneration links; build and test the selection recorder against the real engine; add the explanation route with the Premium, lapsed-history and manual-plan rules; implement the four-category suitability and its optional field; add end-to-end persistence tests (SQLite locally, PostgreSQL in the pipeline).

Did not: store the engine's reasons; change generation, volume targets, coefficients or priorities; activate policy B or any candidate set; add a screen; touch Android, workflows or deployment; merge, deploy, publish, seal or activate anything.

### 7. Per-capability status (what exists where)

A capability is not called complete because one column is filled. "Chain" means the open pull requests 449–452; nothing in them runs in production until the owner merges and deploys.

| Capability | Implemented | Integrated in generation | Persisted | Exposed by API | Consumed by Android | Shown in the interface | Validated on a device |
|---|---|---|---|---|---|---|---|
| Authorship of every decision kind | yes (chain) | n/a (operations) | yes, in the adaptation record | via the explanation route | yes, as the authorship section (Android F13.6 branch, not merged) | yes, in the explanation sheet | no |
| Engine's own reasons per exercise | yes (chain) | yes: new plan, next block, days change | yes, append-only table | via the explanation route | yes (Android F13.6 branch) | yes, "Why this exercise?" on the session screen | no |
| Explanation route and Premium rules | yes (chain) | n/a | n/a | yes (not deployed) | yes: full, history, manual and error states kept apart | yes | no |
| Alternative suitability (4 categories) | yes (chain) | n/a | not stored (recomputed) | yes, optional field (not deployed) | yes, optional field (older server: earlier presentation kept) | yes, in the swap popup | no |
| Volume parts (direct, secondary, total, no magnitude, unknown) in statistics | yes (merged chain F12.20 on 449) | yes | in prescriptions | yes, nullable fields; secondary = total - direct | yes, nullable fields | yes, in the muscle rows of the progress screen | no |
| Performed volume | service only | n/a | n/a | no | no | no | no |

Android work for the three rows above is the pull request of the Android repository titled F13.6 (open, not merged). Nothing in the chain or in that pull request runs for users until the owner merges and deploys both sides.

### 8. Validation still needing people

Physical-device check on Xiaomi/HyperOS of the release candidate (popup suitability, volume parts, explanation entry if shipped); native review of the translations; security review of the new route (user isolation is tested; the review is part of the 1.0 security work).
