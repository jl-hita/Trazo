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


### 9. Consolidation of the open chain (27 December) — one reading of what is open

Facts below were taken from the repositories on 27 December, not from the PR descriptions. Columns keep the distinctions that are easy to blur: an open PR is not integrated code, integrated code is not deployed, a published configuration is not an active one, an implemented API is not an available screen, and a green CI is not a device validation. **Nothing in this list is merged, deployed, published, sealed or active.**

**The chain is one line.** PRs 436 to 446, 448 to 453 form a single linear ancestry on `main` (`6f30fdd1`): every head is an ancestor of the next, so the head of 453 contains every commit of every earlier PR, and no file added by an earlier PR is missing at the tip (checked file by file). 447 is independent (documents only, merges cleanly with the tip). 409 is independent (tests and one document) but conflicts with current `main` in `docs/engine-shadow-comparison.md` (two sections appended at the end of the file on both sides: keep both).

| PR | Head | Content | Code in production paths | Needed for | Class |
|---|---|---|---|---|---|
| 436–443 | `f3e0fd5` … `ae83c64` | research rounds: registry versions v3 to v9, coefficient proposal editions, tests that pin them | none (documents and tests) | the evidence trail the decimal model is read against | A, stacked, history |
| 444–446 | `9e6fa30` … `006fe7b` | calibration framework, shadow evaluator, integrated manifest v2 (`Trazo.Training/Calibration`) | none referenced from Application or Infrastructure (checked: nothing outside the folder uses it) | the shadow evaluation of the decimal model | A, inert |
| 448 | `e413703` | estimability states and policies; consumers ready for relation states | yes, additive (volume consumers) | 449 | B |
| 449 | `f8a1e54` | declaring participation without a number or unknown; volume breakdown; performed volume | yes, additive: same output for every catalog without declarations (the selection fingerprint only changes when a declaration exists) | 450, Android volume parts | B |
| 450 | `dfbd85f` | authorship and supersedes of user swaps; explainability contract | yes (records) | 451 | B |
| 451 | `2cedafa` | decision coverage, selection recorder, explanation route, suitability classifier | yes (new route, recorder) | 452, Android | B |
| 452 | `79e1e1a` | engine facts persisted (new append-only table, migration `20261227100000`), composite observer, `explanation-api/1` | yes (generation path now also records; account export and deletion include the table) | Android explanations | B |
| 453 | `72f6dfd` | a session whose week and title are shared is never given engine reasons | yes (fix) | correctness of 452 | B |
| 447 | `c49b63e` | Premium explanation proposal | none | none (design record) | C |
| 409 | `c833941` | F5.8 replay of the hierarchical rule | none (tests) | the shadow evidence for the priority rule | D, conflicts in one document |
| Android 174 | `b46c2da` | explanation sheet, suitability in the swap popup, volume parts | n/a | the user-visible part of 450 to 453 | needs the route of 451 and the fields of 449 |
| consolidation (this) | see PR | contract test against the real responses; fixes below | tests only on the backend | none | — |

**Behaviour surface.** What changes when the chain is merged and then deployed: a new table and route, the recorder observing every new generation, and additive fields in three answers. What does not change: coefficients, priorities, configuration in force, the generated plan of an existing catalog (pinned by the chain's own tests; the full suite passed on the integrated tree, see section 10), and `deploy.yml` (only `workflow_dispatch`).

**Findings of the consolidation.**

| Id | Level | Finding | State |
|---|---|---|---|
| C-1 | P1 (Android, 28 languages) | the server names the deciding criterion with an enum of eleven values; the app worded seven. `Tolerance`, `TieBreak`, `UnevaluatedData`, `Undeclared` were shown as an English word in every language | fixed on the Android consolidation branch (wording in 28 languages, test over every value) |
| C-2 | P2 | Bosnian texts of F13.6 were a copy of the Croatian ones | rewritten (still without native review) |
| C-3 | P2 | nothing tied the real JSON of the explanation, alternatives and progress routes to what the app reads | backend `AppContractShapeTests` (names that must stay, writes the fixtures) and Android `BackendContractFixtureTest` (reads them with the app's model) |
| C-4 | P3 | several PostgreSQL scenario classes (also on `main`) use `[Fact]`, so without `TRAZO_TEST_POSTGRES` they fail instead of being skipped; the full local run needs `--filter "Category!=Postgres"` | not changed (outside the chain; CI has PostgreSQL) |
| C-5 | P3 | `AdminOverviewApiTests.OnlySuperadminsCanReadTheOverview` fails sometimes with a SQLite lock when the whole suite runs | known, unrelated, passes alone |
| — | none | no P0 and no other P1 found in the cross-layer reading (see the layer table in the report) | — |

**Recommended integration (needs the owner's authorisation, none of it done).** Merge by *risk tranche*, not one PR at a time, using heads that already exist as the boundaries; at each step retarget the next PR to `main` (the commits already merged disappear from its diff), merge with a merge commit (never squash, so each head stays an ancestor and the stack keeps its identity), wait for CI:

1. 447 (documents; independent, any time) and, after resolving its one document, 409.
2. Tranche 1, up to 443: documents and tests only. No code. One CI.
3. Tranche 2, 444 to 446: inert calibration code. One CI.
4. Tranche 3, 448 and 449: the first production-path change (additive volume consumers and declarations). One CI, deploy and observe separately.
5. Tranche 4, 450 to 453: records, table, route, composite observer. Deploy only after tranche 3 is observed. The migration is one new table and no change to an existing one.
6. Android 174 only after tranche 4 is deployed, so the app meets the real route; then the Android consolidation branch (it is stacked on 174).

Why this and not the others: merging 17 PRs one by one repeats CI 17 times for 8 of them that carry no code; merging the tip once puts every behaviour change in one revert; the tranches give four CI runs and four independent revert points. The chain cannot be split in other places without rebuilding commits. Closing 436 to 453 after their content is in `main` loses nothing (the commits are in `main`'s history); closing them before is not advised.

**Per-capability columns** (Implemented / Integrated in `main` / Deployed / Active / Android consumes / Shown / Device-validated): every F12.19–F13.6 row is *implemented yes, integrated no, deployed no, active no (nothing here activates behaviour)*; Android consumption and display are *yes in 174, not merged*; device validation is *no* (plan in `f13-6-explanations-suitability-volume.md` of the app).
