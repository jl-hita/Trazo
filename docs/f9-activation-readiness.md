# F9: readiness to activate the priority model by goal

> **Update (F9.1–F9.4, 2026-12-23):** the three technical blockers below (no production consumer, no storage of the candidate in the sealed priority model, no publish/activate/roll-back operation, and an activation-log validator nobody called) are resolved by the implementation described in [f9-implementation.md](f9-implementation.md). The classification C is kept as the record of the state on 2026-12-22; the owner decisions (D-28, D-39b) are still open. Nothing is activated or published in production. **Correction (2026-12-24):** the operations were first written with declared roles ("operator", "owner") that a person running the command could simply state; that was not authorization and was removed. Today the writing operations are refused on any database that is not provably a disposable rehearsal one, and real authorization (an authenticated path) is **not available**: it is a new blocker for activation (criterion 18). See [f9-activation-request.md](f9-activation-request.md).

Status of this document: a preparation report. It activates nothing, publishes nothing and changes no behaviour. It answers one question: can the F5.7 candidate replace the selection that engine 0.42.0 uses, and what exactly is missing if not.

**Final classification: C, not ready. There are three concrete technical blockers and one owner decision (section 8).** The candidate itself is well founded for a first, provisional use; what does not exist is the way to apply it.

## 1. What was checked (state on 2026-12-23)

* `main` = `05c3e7f5…` (merge of #417). Engine 0.42.0. Last deployment `4fd8348d…` (2026-12-20). `Deploy TRAZO` has only `workflow_dispatch`. PR #409 open and untouched.
* Active configuration: `configId 1` (legacy: contribution set 1, priority model 0, selection rule 0), written by the publisher at start-up. The activation log can hold only that line (`EngineConfigPolicy.F3` and the publisher).
* The candidate: rule `f5.7-candidate-1`, set id `priority-candidate-f5.7-1`, 205 hypertrophy cells and 612 lift cells, canonical hash `e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b` (the set of the 152 exercises of the historical D-35 report: `2d3079ad…`; see `seated-calf-evidence-d38.md` for a correction about which hash is which).

## 2. Readiness of the candidate

### 2.1 Architecture: what exists and what does not

| Piece | Where | State |
|---|---|---|
| Candidate data (cells, tiers, evidence, rationales) | `Trazo.Application/EngineConfig/PriorityCandidateData.cs`, `PriorityCandidateModel.cs` | In `src`, immutable, hashed, validated. Used by nothing in production. |
| The rule (hard filters by the caller, hole, tier, ordered preferences, deterministic tie-break) | `PriorityCandidateSelection.cs` | Pure function. "No engine code calls it": a test pins that no other production file names it. |
| Neutral steering seam (D-30) | `Trazo.Training/Engine/TrainingSelectionSteering.cs` | Implemented only by a pass-through. The generator honours an answer only if it is eligible; with no steering the output is byte-identical (tested). The evaluation implements it in the test project. |
| Projection of the candidate onto one integer per exercise | `PriorityCandidateProjection.cs` | Transitional, lossy; exists only so the offline shadow can use the real generator. Explicitly "never a proposal to activate integers". |
| Sealed priority model | `PriorityModelContent` (`legacyPriority`, `liftSpecificity`) | Cannot store the candidate: it has one integer per exercise, not a tier per muscle group or a role per lift. |
| Selection rule record | `SelectionRuleContent` (rule, engine version, string parameters) | Can describe a rule; rule 0 describes the code. Nothing reads its parameters to change behaviour. |
| Manifest, immutability, hashes, resolver, snapshot per request, readiness, deploy smoke | `EngineConfig*`, `/health/ready`, `trazo-deploy` | Complete and tested for the legacy configuration. |
| Writer of non-legacy rows or activation lines | none | **Does not exist** (guard test `OnlyThePublisherWritesTheFiveTablesOfTheConfiguration`). The log validator (`ActivationLog`) is called by no production code. |

How a rule version is identified and tied to a configuration: `ruleVersion` + `SetId` + set hash identify what decides (D-26 rejected a separate parameter manifest: the rule has no free parameter). A configuration would name it through `selectionRule` and `priorityModel` ids; the snapshot resolves one manifest once per request, so a request cannot mix versions. Nothing falls back silently: a missing, corrupt or incompatible configuration raises and is logged, never substituted.

### 2.2 Integrity

* Identity, version, hash: pinned (`F9IndependenceTests.TheCandidateIdentityAndHashArePinned`), reproducible in separate processes.
* Immutable: the cells, tiers, bases and rationale texts. Parameters of the rule: none (the fixed tables are part of `ruleVersion`; changing one is a new version).
* Catalog dependency: the hypertrophy cells exist exactly for the primary pairs (contribution 1) of the contribution set in force; the validator reports missing, extra and duplicated cells and every `DirectEvidence` cell must cite a reference.
* Invalid candidate: the validator rejects it and reports everything; the selector returns "no selection" with a reason for a hole it cannot rank. It never repairs and never falls back to the legacy integer.

### 2.3 Decisions that matter for activation

| Decision | Status | Consequence |
|---|---|---|
| D-24 candidate is input to shadow, not to activation | Approved | Activation needs a new decision (D-39 below). |
| D-25 curation criterion | Replaced by D-31 | None. |
| D-26 parameters as a manifest | Rejected | The rule has no free parameter. |
| D-27 strict hierarchy may yield to renewal | Rejected for this version (evidence in `selection-model-spec.md` 1.9) | The strict hierarchy is what would be activated. |
| D-28 productive use needs its own authorisation | Approved | **Pending owner decision**: this is the authorisation to build and use the production consumer. |
| D-29 material semantics | Implemented | None. |
| D-30 steering seam | Approved, implemented | A production consumer would use it or an equivalent. |
| D-31 curation by yield | Resolved in F5.11 | Scarcity of single-member tiers documented as real. |
| D-32 tolerance by date | Pending the owner (changes production) | Not a blocker: the limit is documented (section 3). |
| D-33 no profile/ROM fields | Approved | Redundancy judgement keeps its declared limit. |
| D-34, D-35, D-36, D-38 classification and additions | Approved and integrated | Candidate hash changes recorded. |
| F5.12 rear deltoid requirement | Discarded by the owner | INC-112 ceiling matters only if the pullover is activated (it is not). |

## 3. Functional conditions

| # | Condition | Evidence | State | Risk | Action |
|---|---|---|---|---|---|
| 1 | Hypertrophy and strength are independent models | A hole has exactly one axis (group or lift); cells are separate (`h` and `l`); invalid gap rejected | Met | Low | None |
| 2 | Hard filters before ordering | The rule receives only eligible candidates; material, limitations, level stay in the generator | Met | Low | None |
| 3 | Hierarchy and total order, no global sum | Selector code; ties end in seed hash then id; pinned equal to the engine's tie-break | Met | Low | None |
| 4 | `NotEvaluated` explicit | Neutral rank, `Provisional` flag, `UnevaluatedData` as decisive criterion | Met | Low | None |
| 5 | Preferences never become intrinsic priority | Tolerance, continuity and variety are applied only inside the best tier (tolerance may move one tier, never to the last-resort tier) | Met | Low | None |
| 6 | Reproducible | Same input gives same output; reports have equal SHA-256 in independent processes | Met | Low | None |
| 7 | No forbidden information, no circular dependency | Facts are passed in; the rule reads no history, clock or database; priorities depend on the contribution set only to say which pairs exist (section 5) | Met | Low | None |
| 8 | Continuity and renewal | 68 % of accessory holes of hypertrophy have a best tier with one member and repeat (real scarcity of the catalog); inside a tier no accessory repeats while an unused equal exists; D-27 rejected because the renewal it gives changes the trained portion | Met provisionally | Less accessory renewal than a rule that mixes tiers; not a safety risk | **Owner decision D-39b**: accept the strict hierarchy; watch the metric in section 7 |
| 9 | Redundancy and diversity | Seven relations (D-35); equivalent only by stated function, never by pattern or name | Met provisionally | The catalog cannot read profile, ROM or length (D-33), so close variants and different variants of the same job are not told apart | Declared limit; revisit with a source |
| 10 | Tolerance and history | Verified: effective horizon is the smaller of the last 40 sessions and 84 days (84 up to three sessions a week, 70 at four, 56 at five, about 47 at six); only declared discomfort or pain counts; no history means everyone preferred; tolerance never excludes and never reaches the last-resort tier | Met provisionally | The memory is shorter than documented for frequent trainees | D-32 stays a separate proposal; documented, not a blocker |
| 11 | Material | Four answers told apart (D-29); an empty list never means "has nothing"; home and gym scenarios use the same meaning | Met | Low | INC-133 is a labelling clarification of old reports |
| 12 | No history | First block has no previous block: continuity and variety neutral | Met | Low | None |
| 13 | Classification validated by professionals | Not done; the owner removed it as a blocker on 2026-12-20; evidence read mostly at abstract level; cells carry basis and confidence | Met provisionally | A wrong tier steers selection systematically | Review of the `High` cells and the single-member tiers after first use |
| 14 | The generator applies the rule in production | No production consumer exists (section 2.1) | **Blocking** | The candidate cannot run | Implement behind the configuration (F9.2) |
| 15 | The configuration can store the candidate | `PriorityModelContent` holds one integer per exercise | **Blocking** | Publishing it would lose the classification | New content schema and validators (F9.1) |
| 16 | A publication and activation operation exists | None; policy F3; no writer; log validator unused | **Blocking** | Nothing to run or to roll back with | F9.3 |
| 17 | Effect on real users | No real data; synthetic histories only | Met provisionally | Unknown | Metrics and a bounded first period (section 7) |

Nothing in this list is turned into a block by a known limit: rows 8, 9, 10, 13 and 17 are accepted provisionally with their detection.

## 4. Procedure for publication, activation, verification and rollback

This is the target procedure. The mechanisms marked "exists" are in the repository today; the marked ones must be built in F9.1 to F9.3 before the procedure can be followed. No step was executed.

### 4.1 Publication (writes immutable rows; changes no behaviour)

| Step | Mechanism | State |
|---|---|---|
| Build the priority model content (candidate cells as canonical content with its hash) and the selection rule record (`rule=f5.7-candidate-1`, engine version, set id and set hash) | content types and canonical form | Cell serialisation **to build** (F9.1) |
| Validate | `PriorityCandidateValidator` against the primary pairs of the contribution set in force; `EngineConfigValidator.PriorityModel`; manifest with `EngineConfigValidator.Manifest` (parent = configuration in force, changeKind `priorities`) | Exists, except the new content schema |
| Offline comparison before anything is written | `dotnet Trazo.Api.dll --engine-capture-dry-run` (legacy capture, read only); `EngineConfigService.ShadowSnapshotsAsync` and `OfflineShadowService` (not reachable by route) | Exists; a command for a candidate is **to build** |
| Insert contribution reference (same set id), model, rule and manifest rows | immutable tables with application guards and, on PostgreSQL, triggers refusing `UPDATE`, `DELETE`, `TRUNCATE` | Tables exist; the writer is **to build** (only the legacy publisher writes today) |
| Record hashes | manifest hash, model hash, rule hash, set hash, engine version; provenance outside the hash | Exists for legacy |
| Refuse incomplete publication | one transaction under an advisory lock, as the publisher does | Pattern exists |

Publishing never activates. Corrections are new versions.

### 4.2 Activation (appends one line to the log)

* Operation: one new `engine_activations` line, scope `global`, pointing at the new manifest, with actor role and reason. **To build**: no command or route exists, and `EngineConfigPolicy.F3` and the publisher refuse anything but legacy; the policy must be widened for `priorities` changes only.
* Validations before the line is written: manifest valid with its parent; the contribution set equals that of the configuration in force (rule V-E12, added in this delivery); the log still passes `EngineConfigValidator.ActivationLog` (it is append-only: V-E10); the candidate validates against the contribution set; `EngineMin` is not above the running engine; the candidate hash equals the one the owner authorised.
* Exactness: the manifest is read back and its hash compared with the authorised one.
* Atomicity: a single insert; a request resolves one snapshot (`TrainingPlanService` keeps one per request), so a request in progress finishes with the configuration it started with and the next one uses the new line. A line takes effect at its own instant, inclusive.
* History: nothing is edited; the log keeps every line. Plans store the `EngineConfigId` of their trace.
* Permissions: publication and activation are separate commands, never an HTTP route, and each would need the owner's written authorisation naming the manifest hash. No application role may call them. (Corrected 2026-12-24: the command line cannot verify who runs it, so it refuses these writes on any database that is not a disposable rehearsal one; real authorization needs an authenticated path that does not exist yet.)

### 4.3 Verification

Before: `GET /health/ready` returns 200 with `expectedHashes: matched`; `--engine-functional-smoke` (read only, applies no migration) passes on the configuration in force; offline comparison report archived; test suite of the release green in CI.
After: `/health/ready` 200 with the new `configId`, `priorityModel`, `selectionRule` and the same `contributionSet`; one plan generated per goal and material profile (manual) with trace `engineConfig` equal to the new manifest and no `LegacyFallback`; no error tickets for `engine-configuration-*` codes; the metrics of section 7 recorded for the first period.

### 4.4 Rollback

* Configuration rollback = **a new activation line** pointing at the previous manifest (design of the log; nothing is rewritten). The previous manifest stays published and valid because rows are immutable, and its contribution set is the same by V-E12, so no coefficient moves back or forth.
* It needs no deployment: the resolver reads the log at every request. Requests in progress finish on the old snapshot. Plans already generated keep the id of the configuration that made them and are not rewritten; they can still be resolved because their configuration remains in the tables.
* Check: `/health/ready` shows the previous `configId`; a plan generated afterwards carries it; the log shows both lines.
* This is different from a code rollback: `trazo-deploy` restores the previous release's code and frontend, does not revert the schema and does not touch the log; if the previous version also fails its smoke it stops the service.
* **Gap:** the command that appends the rollback line does not exist (F9.3). Until it does, a rollback would mean writing a row by hand, which this procedure does not allow.
* Abort criteria: any `engine-configuration-*` readiness failure, any fallback, a hash different from the authorised one, an error rate above the baseline in the first plans, or the owner's instruction.

## 5. Independence of priorities and contributions

* The manifest names three ids: `contributionSet`, `priorityModel`, `selectionRule`. A configuration changes exactly one kind (V-E05); priorities and coefficients are never activated together. F9 would be a `priorities` manifest: new model and new rule, **the same** `contributionSet` as its parent. Tests: `AManifestCannotChangeCoefficientsAndPrioritiesOrRulesAtOnce`, `TheF9ManifestChangesPriorityAndRuleAndKeepsTheContributionSetOfItsParent`, `AnF9ManifestThatAlsoChangesTheContributionSetIsRefusedWhateverItsKindSays`.
* The activation log adds V-E12 in this delivery: moving from one non-shadow line to the next may change the contribution set only for a `coefficients` configuration. A `priorities` manifest that pointed at another set is refused, even when its manifest hash is consistent. Tests: `AnActivationThatMovesTheContributionSetIsOnlyAcceptedForACoefficientsConfiguration`, `AShadowLineNeverCountsAsAStepOfTheContributionSet`, `ARollbackToTheParentIsALineThatKeepsTheContributionSet`.
* The two providers are independent: the same sealed contribution set with two different priority models gives identical contributions and different priorities (`TheContributionProviderDoesNotDependOnThePriorityModel`). Statistics and the rolling load read the contribution provider of the configuration of each record, so history keeps its own muscle model.
* The dependency is one way: the candidate is validated **against** the contribution set in force (it needs to know which pairs are primary) and never writes to it. A changed coefficient makes the candidate invalid instead of silently following it (`ChangingACoefficientMakesTheCandidateInvalidInsteadOfSilentlyFollowingIt`); the candidate is compatible with the set in force today (`TheCandidateSetIsCompatibleWithTheContributionSetInForceAndReadsOnlyItsPrimaryPairs`). Consequence for F12: any later change of coefficients must revalidate the priority model.
* Derived values (`selectionPriority`, `MuscleContributions`, `LiftSpecificity`, function labels) stay caches read by the API; sealed content is what the engine reads, and a test pins who may read the live columns.
* No route writes both: `OnlyThePublisherWritesTheFiveTablesOfTheConfiguration` pins that today only the legacy publisher writes any of the five tables.

## 6. Acceptance criteria to authorise F9

Each criterion is mandatory unless it says "provisional allowed". The evidence is kept in the pull request, the CI run and the dossier.

| Area | Criterion | How it is checked | Satisfactory result | Today |
|---|---|---|---|---|
| Functional | Selection by goal, hypertrophy and strength separate | Selector tests; sequential evaluation F5.9 | Each hole decided on one axis | Met |
| Functional | Hard filters respected, `NotEvaluated` neutral and reported, determinism | Selector and report tests; two-process hash | Equal hashes; no excluded candidate chosen | Met |
| Functional | Continuity, renewal, redundancy, tolerance, material, no history | Sequential evaluation on the production consumer | No avoidable repetition inside a tier; metrics of section 7 defined | Provisional allowed; production run not possible yet |
| Technical | Candidate identified and reproducible | Pinned id and hash | Hash equals the authorised one | Met |
| Technical | Configuration complete, engine compatible | Manifest validators; `EngineMin` | No issue | Not possible (blocker 15) |
| Technical | Publication immutable, activation atomic, no fallback | Tables and triggers; one insert; readiness | Row cannot change; no fallback source | Immutable and no-fallback met; activation not built (16) |
| Technical | Decisions traceable | Trace carries rule version, set hash, equivalence set, decisive criterion | Trace present for each decision | Met in evaluation; production trace not built (14) |
| Technical | Rollback verifiable | Rehearsal on a copy database | Previous configuration resolved after a new line, plans intact | Not possible (16) |
| Architectural | Same contribution set, statistics keep their historical model, no accidental muscle change | `F9IndependenceTests`, V-E05, V-E12, guard on writers | All green | **Met** (this delivery) |
| Architectural | Compatible with earlier versions | Rule 0 stays byte-identical; layout 5 traces readable | Parity test equal | Met for the legacy path; must be re-run with the consumer |
| Operational | Procedure, permissions, abort criteria | This document | Followed in a rehearsal | Documented; not rehearsable |
| Operational | Rollback proved in a safe environment | Postgres rehearsal in CI or a copy | Passes | Not possible |
| Owner | Authorisation of D-28 (productive use), D-39b (strict hierarchy) and the manifest hash | Written decision | Recorded | Pending |

## 7. First-period monitoring (detects an unwanted behaviour without real history)

Per generated block, from the existing trace: share of holes decided by each criterion, share of provisional (`NotEvaluated`) decisions, accessory repetition between consecutive blocks, holes with one candidate in the best tier, plans that fail to generate, and `engine-configuration-*` errors. Compare with the same measures under the legacy rule on the same inputs (the shadow evaluation does this offline). A sustained rise of failures or an unexplained jump in provisional decisions aborts.

## 8. Decision

**C. Not ready**, for these reasons only:

1. **No production consumer** of the rule (row 14).
2. **No storage** of the candidate in a sealed priority model (row 15).
3. **No publication, activation or rollback operation** and a policy that refuses anything but legacy (row 16); the log validator is not used by production code.
4. **Owner decision** D-28/D-39: authorise a productive use, and accept the strict hierarchy (D-39b).

What is ready: the candidate (identity, integrity, functional behaviour in evaluation), the independence guarantees (now with V-E12 and tests), the readiness and deploy smoke of the legacy configuration, and the procedure above.

Proposed order, each step reviewable on its own and none activating anything:

* F9.1 content schema for the candidate in the sealed priority model, its validator and canonical hash; rule record with set id and hash.
* F9.2 production consumer behind the configuration: with rule 0 the generator is byte-identical (parity test); with the candidate rule it decides through the existing seam, with the trace.
* F9.3 publication and activation commands (separate), widened policy for `priorities` only, V-E12 enforced, log validator called, rollback line command.
* F9.4 rehearsal on a copy database and a real-generator comparison; archive evidence.
* F9.5 request for authorisation with the manifest hash. Activation only after the owner's written yes.

Not part of the blockers: D-32, D-33, professional validation, the deltoid portions, the pullover, real-user data.
