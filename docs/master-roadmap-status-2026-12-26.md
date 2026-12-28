# Master roadmap — state of the work and order of execution (26 December 2026)

> **Update 29 December 2026:** the order of work is now in `roadmap-2026-12-29.md`. The state tables below are historical: the F12/F13 backend was deployed and the F13.6 Android build published on 28 December.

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

Classes: **Merged** (in `main`, deployed unless a row says it is not); **Merged into `main`, not deployed** (integrated on 27 December, waiting for a deployment decision); **Open PR** (implemented, not merged; only the Android PRs remain); **Needs integration** (built, not wired to its consumer); **Owner decision**; **External validation**; **Not blocking 1.0**; **Needed for 1.0**.

| Item | Status | Class | Evidence / note |
|---|---|---|---|
| Engine phases 0–7 (baseline, session closure, roles, muscle model, selection, volume, home catalogue, learning) | Merged and deployed | Merged | per the dossier master roadmap; professional validation pending |
| G3 engine configuration store and deploy smoke | Merged and deployed (20 Dec) | Merged | readiness in `/health/ready` |
| F5.x shadow comparison, F9 objective priorities (support) | Merged, not activated | Merged | activation is an owner decision |
| F5.8 hierarchical rule replay | Merged into `main` (27 Dec, PR 409), inert, not deployed | Merged | tests only; no production file
| Decimal contribution chain (F12 base) | Merged (PRs 428–435) | Merged | no active effect |
| Research rounds F12.x (registry versions, proposal editions) | Merged (27 Dec) through 443, 444–446 and 448 | Merged into `main`, not deployed | documents and tests; no coefficient is active |
| F13 design: Premium explanations | Merged into `main`, not deployed 447 (based on `main`) | Merged into `main`, not deployed | documents only |
| F12.19 estimability and policies | Merged into `main`, not deployed 448 | Merged into `main`, not deployed | candidate layer, inert |
| F12.20 declaration, volume breakdown, performed volume | Merged into `main`, not deployed 449 | Merged into `main`, not deployed | CI green; owner confirmed the declaration location (D-134) |
| F13.3 authorship, supersedes, explainability contract, suitability design | Merged into `main`, not deployed 450 | Merged into `main`, not deployed | based on 449; CI green |
| F13.4 all decision kinds recorded, selection recorder, explanation route, suitability classifier | This delivery | Merged into `main`, not deployed | based on 450; see `f13-4-recorder-api-suitability.md`; route not live until merged and deployed |
| Selection recorder (F13.2), composed observer and storage of the engine's reasons (F13.5) | Implemented, connected to new plans, next blocks and days changes, persisted in an append-only table, tested (PostgreSQL in CI) | Merged into `main`, not deployed | based on 451; inert until merged and deployed; plans generated earlier read "not recorded" |
| Reason catalogue (F13.1) | Fact codes defined in the contract; no user text | Needs integration | wording belongs to the apps |
| Explanation endpoint and Premium filter (F13.4, contract `explanation-api/1` in F13.5) | Implemented and tested (PostgreSQL variants run in CI) | Merged into `main`, not deployed | Premium / lapsed-history / manual-plan rules in place; reads the engine's stored reasons; no screen consumes it |
| Explanation screens (F13.5) | Not started | Needed for the Premium feature | owner decision on presentation first |
| Android presentation of the volume parts (D-137) | Specified (`f13-5-android-specification.md`), not built | Needs integration | server fields are additive and optional; apps ignore them today |
| Performed-volume endpoint or screen | Not started | Owner decision | audience, window, Free/Premium |
| Suitability of alternatives, backend field | Implemented and tested | Merged into `main`, not deployed | four categories; additive optional field |
| Suitability in the swap popup (Android) | Specified, not built | Needs integration | owner decision on labels, strings in 28 languages, device check |
| Explanation screen (Android) | Specified, not built | Needs integration | owner decision on entry point and detail; device check |
| Recording the remaining decision kinds (limitation swaps, day changes, durable adjustments, engine adaptations) | Implemented and tested | Merged into `main`, not deployed | regeneration semantics in `f13-4-recorder-api-suitability.md` |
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


### 9. Integration of the F12/F13 chain (27 December) — what is in `main` and what is not

Facts below were taken from the repositories on 27 December, not from the PR descriptions. Columns keep the distinctions that are easy to blur: an open PR is not integrated code, integrated code is not deployed, a published configuration is not an active one, an implemented API is not an available screen, and a green CI is not a device validation. **Nothing in this list is merged, deployed, published, sealed or active.**

**What happened.** The chain 436 to 453 was one linear line (every head an ancestor of the next; checked file by file before merging), plus two independent PRs. It was merged to `main` with merge commits, no squash, in tranches, retargeting each next PR to `main`:

| Tranche | PRs | `main` merge commit | Content | Production code |
|---|---|---|---|---|
| 1 | 447; 409 | `34e0a6f`; `ed1c3d8` | Premium explanation proposal (documents); F5.8 replay (tests; the one conflict, `engine-shadow-comparison.md`, resolved by keeping both appended sections in order F5.8, F5.9, F5.10) | none |
| 2 | 436 to 443 | `7db4ded` | research rounds, registry v3 to v9, proposal editions, their tests | none |
| 3 | 444 to 446, 448, 449 | `f20d991` | calibration framework and shadow evaluator (inert), estimability, declarations of participation without magnitude or unknown, volume breakdown, performed volume | additive consumers |
| 4 | 450 to 453 | `9406395` | authorship and supersedes, selection recorder, explanation route, suitability, engine facts table, composite observer, ambiguity fix | recorder, route, migration `20261227100000_PlanEngineFacts` |
| 5 | this PR (454) | see PR | contract test against the real responses; this section; deployment plan | tests only |

Backend CI was green on the head of every PR before merge and on `main` after each tranche (the push workflow runs for changes under `src` and `tests`). 436 to 446, 448 to 452 are closed because their head commits are ancestors of `main`; their history is in `main`.

**Status.** For every F12.16–F13.6 backend capability: *implemented yes, integrated in `main` yes, deployed NO, configuration published NO, configuration active NO*. Android 174 and 175 are not part of the backend merges: *consumed by Android and shown in the interface only when they are merged and released; device-validated NO*. Merging activates nothing: coefficients, priorities and the active engine configuration are untouched, and `deploy.yml` stays `workflow_dispatch` only.

**Pending migration.** `20261227100000_PlanEngineFacts` is in `main` and has not been applied anywhere beyond tests (SQLite and, in CI, PostgreSQL).

**Findings of the consolidation.**

| Id | Level | Finding | State |
|---|---|---|---|
| C-1 | P1 (Android, 28 languages) | the server names the deciding criterion with an eleven-value enum; the app worded seven (`Tolerance`, `TieBreak`, `UnevaluatedData`, `Undeclared` showed an English word in every language) | fixed in Android 175 |
| C-2 | P2 | Bosnian texts of F13.6 were a copy of the Croatian ones | rewritten in 175 (no native review) |
| C-3 | P2 | nothing tied the real JSON of the routes to what the app reads | `AppContractShapeTests` here and `BackendContractFixtureTest` in the app |
| C-4 | P3 | several PostgreSQL scenario classes use `[Fact]` and fail instead of skipping without `TRAZO_TEST_POSTGRES`; without a database they now skip (`ScenarioFact`), so a full local run is green without a filter | fixed (28 December) |
| C-5 | P3 | `AdminOverviewApiTests.OnlySuperadminsCanReadTheOverview` fails sometimes with a SQLite lock in a full run | known, passes alone |
| — | none | no P0, no other P1 found in the cross-layer reading | — |

## Deployment plan for the F12/F13 code in `main` (prepared, NOT executed)

Nothing below has been run. Deploying is a separate, explicit request (`Deploy TRAZO`, `workflow_dispatch`, a full commit id that is `main` or an ancestor validated by Backend CI). Merging to `main` never deploys.

**What a deploy of this code changes.** One additive migration (`20261227100000_PlanEngineFacts`: one new table `plan_engine_facts`, three indexes, an append-only trigger function; no existing table changes), a new route `GET api/v1/plans/current/sessions/{sessionId}/exercises/{exerciseId}/explanation`, the selection recorder observing each new generation (it records, it does not steer), and additive optional fields in the alternatives and progress answers. It does not change coefficients, priorities, the active engine configuration or any generated plan.

**Phases.**
1. *Before.* Back up the database (the runbook's rule for any migration). Confirm the commit is on `main` with a green Backend CI and the `record-tested-tree` check. Confirm `/health/ready` reports the current release healthy and note the active engine configuration id and its hash (readiness) so they can be compared afterwards.
2. *Compatibility.* The migration only adds a table, so the previous release keeps running during the switch (it neither reads nor writes it). Android clients older than the F13.6 build ignore the new fields; the F13.6 build against a server without the route shows the "unavailable" state, never a wrong explanation. No minimum Android version change is needed or made.
3. *Deploy.* `Deploy TRAZO` with the full commit id. The atomic helper applies the release, runs the smoke test and rolls back by itself if it fails.
4. *Smoke tests after.* `/health/ready` ok and the same active configuration id and hash as before; create a plan with a Premium test account and read `explanation` for one exercise (`contract` = `explanation-api/1`, `engineRecord.complete` true, author `engine`); the same for a plan created before the deploy (reads `NotRecorded`, never invented reasons); a manual plan answers a validation error, not reasons; another user's session is refused; a lapsed Premium reads the history read-only; the alternatives answer has `suitability` and the progress answer has `directSetsByWeek`.
5. *Permissions.* Free users and users without a plan cannot read explanations; administrators are not given a new route; `plan_engine_facts` rows appear in the account export and disappear with the account (covered by tests, verify once on a throw-away account).
6. *Rollback.* `sudo ln -sfn /opt/trazo/releases/<previous> /opt/trazo/current && sudo systemctl restart trazo`. The code goes back; the table stays, empty or not, and the previous release ignores it. Reverting the migration (`DROP TABLE plan_engine_facts`) loses only explanations, never a plan, and is only needed to remove the table.
7. *Hashes.* The selection fingerprint changes only for catalogs that declare participation without magnitude or unknown participation; none does today, so the fingerprints of the configuration in force must be identical before and after (compare in step 1 and 4).
8. *Not part of this deploy.* Publishing, sealing or activating any configuration set; changing coefficients or priorities; the Android release (it follows once the route is confirmed live).

## 10. Deployment attempt of 27 December (stopped by the functional smoke, rolled back)

* Requested: `Deploy TRAZO` for `1040082d2b76fb89b1696d6ba79c651faba404f0` (run 52105831260). Validation, build, audit and frontend build passed; the atomic helper started the release at 13:08:10, applied the schema, and ran the functional smoke.
* The smoke failed on two checks: `contribution-provider-covers-catalog` and `priority-provider-covers-catalog`, both **152/153 active exercises covered**. The exercise that the sealed configuration 1 does not contain is `seated-dumbbell-overhead-tricep-extension` (added to the seed on 22 December, active; `dumbbell-pullover` is inactive and not counted). Production was last deployed on 20 December, so the seed addition had never met the sealed configuration in production before.
* The helper rolled the code back by itself (release `4fd8348d78e36ba276b17974832cbbb1ac879bdd` is active again). `/health/ready` answers `ready`, configuration 1, hashes matched; the explanation route does not exist (404), as before. The schema is **not** reverted, which is by design: the `plan_engine_facts` table exists and is empty or unused by the old code; nothing was dropped.
* Side effect to know about: the new code's seeder ran once against production and added the two catalog rows (155 exercises, 153 active). The old release keeps running with them; the engine reads the sealed content, which does not contain them.
* Why it was not worked around: covering the exercise needs either a new sealed configuration (publication of a coefficient/priority set), or setting the exercise inactive in the seed (a product decision on D-35), or relaxing the smoke check (weakening a safety gate). None is within the deployment authorisation. Decision left to the owner; after it, the same deployment can be requested again.
