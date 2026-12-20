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

## Pending for the next step (F5.4 onward)

- The generator now exposes its candidate lists, discards and choices through an optional, passive observer with proved parity (`selection-observation.md`). Still pending: a decider for the current engine that turns those events into `ShadowDecision`, and the decisive criterion, which the generator does not record.
- A synthetic candidate rule, used only in tests, to exercise every class.
- Everything that depends on professional content (real alternative rule, curated priorities) and on the owner's decisions.
