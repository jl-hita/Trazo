# Shadow comparison (stage F5): types, decision port and offline runner

Status: infrastructure only. Nothing here is connected to plan generation, to the database, to Android or to the admin panel, and no
selection rule, priority or coefficient is defined or changed by it.

## What exists

| Piece | File | Role |
|---|---|---|
| Types and classifier (F5.1) | `Application/EngineConfig/ShadowComparison.cs` | Describes one decision (`ShadowDecision`) and classifies how two decisions for the same gap differ (`ShadowComparer`): a `DifferenceKind`, a structural `DifferenceSeverity` (informational, relevant, potentially critical), a `Comparability` (comparable, incomplete, not comparable) and stable note codes. |
| Decision port (F5.2) | `Application/EngineConfig/ShadowRunner.cs` | `IShadowCandidateSource` obtains the candidates of a gap (hard filters included); `IShadowDecider` decides from them. They are separate, so both sides always receive the same facts. `RecordedDecisions` replays exported decisions and contains no rule. |
| Offline runner (F5.3) | `Application/EngineConfig/ShadowRunner.cs` | `ShadowRunner.Run` runs two deciders over a set of gaps and returns an identified, deterministic result (`ShadowRunResult`): run id, rule, configuration and engine version of both sides, a hash of every input, the issues found, and the comparison. |

## Guarantees (tested)

- Pure: no database, clock, randomness, file, logger or `Trazo.Infrastructure` reference in either file (a source scan test pins it).
- Deterministic: the same inputs give the same bytes whatever the order of the gaps and of the candidates.
- A failing decider or source is a technical error for that gap; the run goes on; the exception message never reaches the report.
- Unknown data (`Evaluated = false`) is carried and reported, never read as zero.
- A difference without a declared decisive criterion stays `Unexplained`; nothing is forced into a class.
- Two engine versions, or a decision with no configuration id, make the comparison `NotComparable` (excluded from the change counts, counted apart).

## What it does not do

- It does not decide whether an alternative is better. Severity is about how much human attention a difference deserves, from structure only.
- It contains no selection rule. A decider is whatever implements `IShadowDecider`; the tests use synthetic doubles, so their results are not engine output.
- Legacy against legacy proves nothing about two different rules. A run whose sides are the same rule and configuration is reported as an invalid comparison.
- It stores nothing and handles no user data: gaps and candidates are identifiers.

## Context of both sides (F5.3)

`EngineConfigService.ShadowSnapshotsAsync(candidateConfigId)` returns a `ShadowSnapshotPair(Active, Candidate)`: the configuration in force (A) and a
published configuration named by the caller (B), each an ordinary `EngineSnapshot` (context + stamp). It is the only way a shadow comparison obtains
its two contexts, so neither side can be built from the catalog columns or from a second source of truth.

- A is exactly what `SnapshotAsync` answers (same resolution, same checks).
- B goes through the same build as A (`BuildSnapshotAsync`: manifest, schema and minimum-engine checks, hash, sealed contribution set and priority
  model). Its stamp says `ConfigSource.Shadow`, so a trace cannot take it for the configuration in force. A shadow line in the activation log does
  not make a configuration the one in force.
- B may be A's own id (`SameConfiguration`): the two contexts then give the same coefficients, priorities and lift specificities.
- A candidate that does not exist, does not match its hash, is of another schema or needs a newer engine, or whose sets are not sealed, is an
  `EngineConfigurationUnavailableException` with the failure (`Missing`, `Corrupt`, `Incompatible`) and the candidate's id. It is never answered with A,
  with the legacy configuration or with the catalog. A failure of A is an error too, whatever B is.
- It only reads: no activation, no publication, no lock, no write. It has no caller in production code yet (a test pins it); F5.4 is the first.

It resolves **configurations**, not selection rules: nothing here decides an exercise, and `selectionRule` is still only recorded in the stamp.

## Offline execution over the synthetic grid (F5.4)

`OfflineShadowService.RunAsync(candidateConfigId, runId, grid?)` is the first consumer of `EngineConfigService.ShadowSnapshotsAsync`: it resolves the configuration in force (A) and a published candidate (B) together, reads the catalog without tracking and hands everything to `OfflineShadowEvaluator.Run`, which is pure (no database, clock, randomness, file or network).

- **Grid.** `ShadowGrid.Standard()` (`standard-v1`): goal (2) x experience (3) x schedule (3 days / 4 days upper-lower) x equipment (full gym / dumbbells and bench / none) x seed (2) = 72 synthetic profiles, fixed order, unique stable names. No user, history, limitation, exclusion or priority lift.
- **What runs.** For each scenario and each side, two consecutive 4-week blocks with the real `MesocycleGenerator` and a recording observer carrying the scenario as correlation id and the stamp of the side. The traces are projected with `DecisionProjector` and replayed by the offline runner under the roles `active` and `candidate`, so a candidate that is the configuration in force is a valid comparison that must show zero differences instead of the runner's "same rule and configuration" refusal.
- **Isolation.** Each side maps the catalog once with ITS context and generates only from that. The scenarios are processed in name order whatever the order of the grid. Tests prove that what A does next to B is what A does next to itself, and the same for B.
- **Errors.** An invalid candidate (missing, tampered, another schema, a later engine, sealed content that is not there) is answered with the F5.3 failure class and no report; it is never replaced by A. Inside a run a scenario that cannot be generated on a side is reported with a class and code (`Configuration` = the side could not supply candidates or its mapping failed; `Evaluation` = the generator refused the request; `Infrastructure` = something unexpected threw) and is counted as compared, one-sided or generated on neither side. The second block is not attempted after a failed first one and says so. Cancellation throws; there is no partial report.
- **Report.** `OfflineShadowReport.ToText()` is deterministic (no date, user or path) and `Hash()` its SHA-256. It names both configurations (ids, sets, model, rule, hash prefix, source), the engine version, the number of catalog items, candidates and skipped exercises of each side, every scenario with its outcome, descriptive program metrics (sessions, slots, distinct exercises and patterns, muscles with primary work, repeats, and the continuity between block 1 and 2), the runner's comparison and the limitations. It always says its evidence: an offline execution over a synthetic grid, not an observation of production.
- **No writes, no activation, no callers.** The service writes nothing, takes no lock and is reachable from no route or job; a test pins that no other production file mentions the evaluator or the service.
- **Not part of F5.4.** A synthetic candidate rule for tests (F5.5), persistence and real shadow observation (F5.6), real content (F5.7), any activation, and any decision about what a difference means.

## A synthetic candidate rule for tests (F5.5)

`tests/Trazo.UnitTests/EngineConfig/SyntheticCandidateRule.cs` holds a **test double**, not a selection rule: `SyntheticBaselineRule` (the current side: eligible candidates by id, first one chosen) and `SyntheticCandidateRule` (the alternative). In each of its modes the candidate chooses another eligible exercise than the baseline (when there is one) and declares one decisive criterion: one mode per criterion the comparator can map (intrinsic priority, muscle coverage, lift specificity, tolerance, continuity, rotation, equipment, tie-break, weekly variety, unevaluated data), plus a mode that declares nothing, one that agrees with the baseline and one that throws. The mode of a gap comes from a hash of its key, so the report is reproducible byte for byte. What the candidate declares is declared by construction and never verified: the comparator trusts the declaration of the side that decided, and the tests show it does so, and says "unexplained" when there is none.

- **Facts.** `CatalogFactSource` takes the candidates of a gap from the real seed catalog (same pattern and goal; discarded by level and by material; a fixed hashed seventh of the ids simulated as "data not evaluated", since every seed exercise is reviewed). The gap set is pattern x goal x level x material x week x seed (720 gaps).
- **What the tests prove.** Every class the comparator can produce appears (all but the reserved `ExpectedByNewRule` and `NotComparable`, which another engine version produces in its own test); every gap gets exactly the class its mode and facts imply, computed independently of the comparator; no gap is left without a class; a difference with no declared criterion stays `Unexplained` and potentially critical; unknown data is provisional and never zero; a throwing candidate is a technical error only at its own gaps and its detail never reaches the report; severity follows the class and never judges the candidate; the report is identical whatever the order of the gaps and changes when the rule or a mode changes.
- **It cannot be reached from the product.** Reflection pins that the product assemblies implement a decider or a source only in the two F5.4 types (a replay of recorded decisions and a source of already-mapped facts); no file under `src/` mentions the synthetic types and nothing registers a decider in dependency injection. It owns no configuration: it cannot be published, resolved or activated.
- **What it is not.** It says nothing about the engine, about real alternatives or about science, and a class is a statement about how two decisions differ, never about which is better. F5.5 changes no production code and no engine version.

## Weighting of the offline grid (F5.6, stage 0)

`ShadowWeighting.cs` re-reads the per-gap classification of an offline report (F5.4/F5.5) under weights over the scenarios of the grid. It is **pure analysis**: no database, clock, file or network, nothing collected, persisted or exposed, and no caller outside tests. It changes neither the comparator, the runner, the evaluator nor the engine.

- **What a weight is.** A share of the grid's scenarios. It describes users only if it comes from an existing, documented aggregate (basis `Aggregate`); no such aggregate with usable numbers exists in the repository or its documentation, so the stage-0 experiment uses only the `Reference` (equal weights, the grid as it is) and `Hypothetical` weightings, named as such. A dimension without a source is "not covered" and is spread neutrally; absence of data is never read as a frequency of zero.
- **Method.** Per covered dimension (goal, level, schedule, equipment) a marginal; combined under independence (an assumption, stated). A scenario's weight is the product of its marginals divided by the number of scenarios sharing the covered combination, so seeds and uncovered dimensions split a context's weight instead of multiplying it. A scenario's weight is split equally among its gaps (both blocks), so a scenario with more gaps does not count more. Scenarios without gaps are reported as unobserved mass and the rest is renormalised.
- **Refused, not repaired.** Negative, non-finite, empty or all-zero marginals; a covered dimension that leaves a category of the grid out (it would read as zero); duplicated scenarios; gaps of an unknown scenario. An explicit zero is allowed and reported; categories outside the grid are counted and dropped.
- **Outputs.** Class shares, changed / first-candidate-changed / unexplained / technical-error shares, effective number of scenarios, weight of the top scenarios, share of the changed mass in the top three, breakdown by dimension and by pattern (the pattern is described, never weighted by a frequency of its own) and leave-one-context-out shifts. The text is deterministic.
- **Not part of stage 0.** Collecting any data, `ResearchConsent`, tables, migrations, jobs, routes, real shadow observation, candidates, configurations.

## Pending for the next steps (F5.6 onward)

- The decider for the current engine (trace projection) and the offline execution over the grid exist (F5.2 delivery 8 and F5.4). Still pending: the grid beyond the two-block, history-free profiles, and a decider for any real rule other than the engine's own.
- Persistence and real shadow observation (F5.6, owner decision on privacy) and real content (F5.7).
- Everything that depends on professional content (real alternative rule, curated priorities) and on the owner's decisions.

## Candidate selection priorities per goal (F5.7, not active)

F5.7 adds a **candidate** set of selection priorities for hypertrophy and strength. It is designed, implemented and tested; it is **not published, not activated and not read by any engine code** (a test walks `src/` to prove it). It changes no training, no coefficient, no manifest, no schema and no seed.

- **What it is**: `PriorityCandidateSet` (`src/Trazo.Application/EngineConfig/PriorityCandidate*.cs`): hypertrophy potential per (exercise, muscle group) for the primary pairs (High / Medium / Low / NotEvaluated), and a specificity x transfer relation per (exercise, lift) for squat, deadlift, bench press and overhead press, from which a role is derived by a fixed table. Every cell carries its basis (direct, indirect, reasoned inference, ...), a qualitative confidence and a rationale key; every cell is a proposal. Surface EMG is not a basis.
- **The rule** (`PriorityCandidateSelector`): hard filters are the caller's; one axis per hole (muscle group or lift); the best tier with candidates is the equivalence set; then tolerance, continuity (principal slots) or renewal (accessories), weekly distribution and finally the engine's seeded tie-break. There is no global sum, no weight, no use of `selectionPriority`, `fatigueCost`, `TrainingStimulus` or contribution coefficients. NotEvaluated is neutral and declared provisional, never a penalty and never a reward.
- **How it is evaluated**: (1) catalog-level holes through `ShadowRunner` against a reduced reference of the rule in force; (2) the real generator through `OfflineShadowEvaluator`, with the candidate **projected** onto the one-integer priority model (lossy, transitional, only for the shadow), once per goal. Reports are written only when `TRAZO_F57_REPORT_DIR` is set. A difference is a statement about what changes and which rule explains it, never about whether the candidate is better.

## The F5.7 rule replayed on the real generator (F5.8, not active)

F5.8 asks what the F5.7 hierarchical rule would have chosen at each hole the REAL generator opened, with the same eligible candidates and the same facts, and measures what changes. It lives entirely in the test project (`GeneratorReplay`, `StimulusRedundancy`, `GeneratorReplayEvaluation`): no product file references it, an architecture test fails if one ever does, and the generator, the configuration in force, the engine version (0.42.0) and every stored value are untouched.

- **How**: the generator runs four chained blocks per scenario exactly as production does (each block receives the previous block's exercises) with an observer that only records (F5.2). For each resolved hole the replay takes the candidates the generator itself presented (`GapResolved.Considered`), builds the facts the rule reads (previous block, weekly use at that hole, tolerance, seed) and asks `PriorityCandidateSelector` for its choice. No integer projection is involved; the tiers are kept.
- **What it is not**: a second generation. The generator's later holes were decided knowing its own earlier choices, so a difference at one hole is not propagated to the next. The "candidate chain" only changes the continuity fact (the previous block is the candidate's own selection). A hole the rule cannot rank (a strength accessory, a pattern without lift cells, a goal without a candidate) is reported as not comparable with its reason and never filled with the legacy choice.
- **Axis of a hole**: hypertrophy main slot = the primary group most of its candidates share; accessory or shortfall = the group the generator itself decided to fill; strength = the lift whose pattern the main slot has. The accessory axis is therefore the generator's, so the replay measures "which exercise for this muscle", never "which muscle".
- **Reading the results**: a difference is a classification of how two decisions differ, never a verdict on which is better. No acceptance threshold is applied to continuity or renewal; more of either is not better. The report is deterministic (same bytes and hash on every run) and is written only when `TRAZO_F58_REPORT_DIR` is set.
- **Redundancy** (`StimulusRedundancy`) reads only what the catalog states (muscle contributions, stated functions, pattern, mechanic, emphasis) and says which dimensions it could not read (resistance profile, range of motion, muscle length). It selects nothing and changes no coefficient.
- **Tolerance as built today**: only reported discomfort or pain, at least two complaints among the last six exposures inside 84 days, a flat priority penalty of 30; the plan service reads the last 40 workout logs first. It cannot tell adaptation, recent exposure and plain repetition apart.

## The F5.7 rule walked through four blocks of the real generator (F5.9, not active)

F5.8 replayed the rule on holes the generator had already resolved, so what the rule chose never reached the next hole or the next block. F5.9 walks the generator itself twice, from the same initial state: walk A is the rule in force, walk B is the same generator whose holes are decided by the F5.7 rule. Each walk gives its own blocks to its own next block and shares nothing mutable with the other; a third control runs the rule in force from B's state at every block, so the effect of the rule and the effect of the inherited state can be told apart.

The rule decides inside the generator's flow through one neutral seam, `ISelectionSteering`: an observer that also implements it is asked, at each main, accessory or shortfall hole, which eligible candidate it prefers. The answer is honoured only if it is one of the eligible candidates and the generator still applies time, ceilings and the following holes. No production observer implements it, a run without steering is identical to one that never knew it existed, and the candidate and everything that uses it live in the test project only; architecture tests pin both.

What it measures, without a score and without naming a winner: per-block differences, continuity of principal slots and accessories, renewal, redundancy inside a session (from catalog data only; resistance profile, range of motion and muscle length are not readable), how often an accessory repeats and why, and three experimental variants of the best-tier rule that are hypotheses, not decisions. Material is stated unambiguously (an empty list says nothing, `none` says no material). Histories are synthetic and are not evidence about real people. The tolerance horizon is the smaller of the last 40 sessions and 84 days. The report is deterministic: the same SHA-256 in two independent processes.

### Why the steering seam stays (decision D-30, accepted)

The generator had no point through which an outside rule could decide a hole during a generation, so a sequential evaluation could only imitate the decisions after the generator had already computed the next context. `ISelectionSteering` is that point and nothing else: one method, `Prefer(SteeringPoint)`, answered with the id of an eligible candidate or null.

Guarantees, each pinned by a test: the interface and its point name no rule, priority, tier, tolerance, threshold or option; the F5.7 rule and everything that uses it live in the test project only; the only production type that implements the interface is `ConstraintDeclaringObserver`, as a pass-through that exists only when a caller passes an observer; nothing in production registers, constructs or configures a steering component, so there is no way to activate one by accident; without steering (no observer, an observer that does not steer, or one that answers null, something not eligible or throws) the plan is byte-identical; each walk creates its own observer per block and no state is shared between walks.

Accepting the seam does not approve the F5.7 rule or any use of it in production. It can be reconsidered if the evaluation is no longer needed, or if a generator extension point with a different shape replaces it. Whether the strict hierarchy may yield to accessory renewal (D-27) is a separate decision and stays pending.

## From evaluation to a specified model (F5.10, not active)

The sequential evaluation led to a written functional specification of the selection model and to the resolution of the open decisions: see `selection-model-spec.md`. In short: the strict hierarchy of the F5.7 rule is kept (the study of renewal from the contiguous tier lowered repetition only by changing which portion of the muscle is trained, and with the portion preserved found no valid alternative); the material answer now has four told-apart states (`[]`, `["any"]`, `["none"]`, a list) with no migration; the tolerance horizon is documented as the smaller of 40 sessions and 84 days. The candidate remains inert and unactivated.

