# Master roadmap — state of the work and order of execution (26 December 2026)

This is the repository's statement of where the training-engine and explainability work really stands, what blocks what, and the order that minimises waiting and repeated work. It records a state; it decides nothing for the owner. Where something is only documented or sits in an open pull request, it is not called done.

## Level A — Reading guide for people

TRAZO's engine is the part that builds and adapts training plans. The work since the last roadmap fell into four streams:

1. **The muscle model** (how much each exercise works each muscle, and how that is declared): the data model, validation and reading are built and tested; the numbers themselves were researched and are not changed by this work; a candidate set exists but is **not active**. The transition from the current "explicit fallback" policy to excluding unestimated work from volume is **not proposed** until the conditions listed in the F12.20 document hold.
2. **Who decided what** (authorship and substitutions): now recorded for the user's swaps and additions. Other operations are not yet recorded.
3. **Explanations** (a Premium feature): the data contract and a tested builder exist; the part that records the engine's own reasons, the text, the endpoint and the screens do not.
4. **Suitability of alternatives in the swap popup**: designed, based on measurements of the real catalogue; not built.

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
| F13.3 authorship, supersedes, explainability contract, suitability design | This delivery | Open PR | based on 449 |
| Selection recorder and reason catalogue (F13.1, F13.2) | Not started | Needed for explanations | the explanation contract waits for it |
| Explanation endpoint and Premium filter (F13.4) | Not started | Needs integration | after F13.1–F13.3 |
| Explanation screens (F13.5) | Not started | Needed for the Premium feature | owner decision on presentation first |
| Android presentation of the volume parts (D-137) | Not started | Needs integration | server fields are additive and optional; apps ignore them today |
| Performed-volume endpoint or screen | Not started | Owner decision | audience, window, Free/Premium |
| Suitability of alternatives in the swap popup | Designed | Needs integration | see `alternative-suitability-design.md`; owner decision on labels |
| Recording the remaining decision kinds (limitation swaps, day changes, durable adjustments, engine adaptations) | Not started | Needed for explanations | additive, uses the same record |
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
| F13.4 endpoint | F13.1 catalogue, F13.2 recorder (for engine reasons), F13.3 (done in this delivery) |
| F13.5 screens | F13.4; owner decision on presentation |
| Remaining decision kinds recorded | F13.3 record (done); each is independent |
| Swap-popup suitability, backend | Nothing (pure function over the finder's output); owner decision on labels only for Android |
| Swap-popup suitability, Android | Backend field |
| Performed-volume endpoint | Owner decision (audience, window, tier) |
| Android volume parts | Owner decision on whether to show them; backend already serves them |
| C to B transition | Biceps/triceps decision, inherited-value marking, Android parts, regression and reversibility evidence |
| 1.0 | Closed-test results, legal text, security review, device validation, final validation set |

### 3. Recommended order

1. Merge the open chain in order (409 on its own; 436→446; 447 on `main`; 448; 449; this delivery). Merging is the owner's, and nothing in it activates behaviour.
2. Backend, no decision needed: the swap-popup suitability function and field; the other decision kinds recorded; F13.1 catalogue.
3. F13.2 selection recorder, then F13.4 endpoint behind a server flag.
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

### 6. What this delivery did and did not do

Did: record user swaps and additions with authorship and supersedes; define and test the explanation contract and access policy; add a guard for the paired volume states; measure the alternatives search on the real catalogue and design the popup suitability.

Did not: change generation, volume targets, coefficients or priorities; activate policy B or any candidate set; expose a new endpoint or screen; touch Android, workflows or deployment; merge anything.
