# Engine governance: administration, versioning, publication, activation and audit

Status: implemented on 28 December 2026. The panel and the audit exist in the code and are tested; **nothing has been published, activated or deployed with them**, and the switch that enables writing operations (`EngineConfig:AuthenticatedOperations`) is off by default.

## 1. Vocabulary

| Term | Meaning in TRAZO |
|---|---|
| User's training configuration | What a person chose (objective, days, equipment). It is data of the plan, not of this document. |
| Engine configuration | The internal, versioned content the engine reads: one contribution set, one priority model and one selection rule, named by a manifest. |
| Proposal | A reviewed declaration shipped with the code (`Seeds/engine-addition-*.json`). It is not a configuration: nothing is stored until it is published. |
| Sealed configuration | Rows written once that no application statement and, on PostgreSQL, no statement at all can change or delete. |
| Publication | The act that writes the sealed rows. In this backend sealing and publishing are one act. It changes nothing the engine does. |
| Activation | A new line in the append-only activation log. Only this changes what the engine uses. Going back is another activation. |

## 2. Lifecycle and states

States are derived, never stored as a flag the screen could set:

* **Proposal** (from the shipped declaration and the audit): *draft* (never validated), *validated* (last validation accepted), *rejected* (last validation or publication was refused), *sealed* (a configuration made from it exists).
* **Configuration** (from the activation log): *sealed and published, not activated*; *active* (the log resolves to it now); *historical* (it was in force and has been replaced).

```
declaration --validate--> validated --publish--> sealed (not active) --activate--> active --(another activation)--> historical
                \--refused--> rejected                                                  \--rollback to an earlier one--> a new line, never an edit
```

Components have their own numbering (set, model, rule versions). A configuration picks one of each; they are not necessarily published together. The exercise catalog is a live table, not a versioned component.

## 3. Screens (superadmin only, `/engine`)

* **Summary**: configuration in force (hash, since when, who activated it and why), the three versioned components, coverage of the active catalog (which active exercises the configuration in force does not know), the number of sealed-not-activated configurations, and whether operations are available to you and why not.
* **Configurations**: every sealed configuration with its state, parent, versions and hash.
* **Configuration detail**: manifest, the versions it chooses with their hashes and provenance, the hash checks the server recomputes at that moment, whether the engine can resolve it, its activations and audit events, and the activation panel.
* **Proposals**: the shipped declarations with their exercises; *Validate* (read only), the hashes the server shows, and the publication panel.
* **Compare**: any two configurations, per component: added, removed, modified, unchanged, hashes; which invariants hold; objective section and selection rule changes; limits of what is measured.
* **Audit**: filters by actor, period, operation, component, configuration and outcome; detail per event. No edit and no delete exist.

Operations that the backend would refuse are not offered; the reason is shown (`No disponible ahora`). This is advice only.

## 4. Operations and what protects them

Publish, activate and roll back share one gate in `AdminEngineConfigEndpoints.AuthenticateAsync`: the switch is on; a body with a proof is present; the account exists, is enabled and is a superadmin; two-factor authentication is on; and the proof (password or recent Google token, plus a one-use code) is accepted and consumed by that request. Then the operation re-checks under the database advisory lock and in one transaction:

* the manifest hash that was reviewed (`V-X11`, `V-X02`);
* the configuration that must be in force (`V-X12`: a stale request is refused);
* the parent hashes of a catalog addition (`V-X15`) and the three reviewed hashes (`V-X07`);
* the request id (`V-X08`: a repeat is recognised, not applied twice);
* the V-E05 / V-E12 / F9 policy and the content rules `V-A…`.

The panel adds nothing to this: it cannot declare a proposal valid, it sends the hashes it displayed from the server's own validation, it uses the id of the intention (the same for a rehearsal and its execution, a new one after an execution), it clears the password and the code after each attempt, and it shows the server's verdict as it is. The role is never sent: it comes from the session.

Publishing never activates. Activation is a separate request with its own proof.

## 5. Audit

Table `engine_audit_events` (migration `20261228100000_EngineAuditEvents`, purely additive). One event per validation, rehearsal (`execute=false`), executed operation and refused request:

| Field | Content |
|---|---|
| `EventId`, `OccurredAt`, `CorrelationId` | public id, instant, request trace id (to find the application log) |
| `Operation`, `Component` | validate, validate_catalog_addition, publish, publish_catalog_addition, activate, rollback · configuration / catalog |
| `ActorUserId`, `ActorRole`, `ProofKind` | who; the kind of proof accepted (`password+totp`, `google+totp`) or `none` when refused before |
| `ConfigId`, `PreviousConfigId` | the configuration operated on and the one that was in force or the parent |
| `HashesJson` | manifest, parent and new set/model, declaration, and the hashes the operator reviewed (`reviewed:*`) |
| `Outcome`, `RejectionReason`, `Reference` | executed, rehearsed, refused, validated, not_valid · first reason · the reference typed |

Never stored: passwords, one-use or recovery codes, tokens, bodies. Append-only: the application refuses to update or delete (`RejectEngineConfigChanges`) and the PostgreSQL triggers refuse UPDATE, DELETE and TRUNCATE. The event is written through its own context so a request that failed half-way still leaves its trace; if the write itself fails the error is logged and the operation's result is still returned (an operation that happened is not reported as if it had not). Indexes: time, actor+time, configuration+time, operation+time, unique event id. Retention: events are not deleted by the application; keeping or archiving them is a decision of the data controller (they contain the account id and email of administrators only).

Events from before this migration do not exist: the activation of configuration 1 and any earlier operation are only in the activation log, and the summary says so ("no consta en la auditoría propia").

## 6. API

Reused: `GET status`, `POST validate`, `POST catalog-addition/validate`, `POST catalog-addition/publish`, `POST publish`, `POST activate`, `POST rollback`.
New (read only, superadmin): `GET overview`, `GET configs`, `GET configs/{id}`, `GET compare?from&to`, `GET proposals`, `GET audit?actor&from&to&operation&component&configId&outcome&page&pageSize`, `GET audit/{eventId}`. The writing routes now also write the audit.

## 7. Invariants and forbidden operations

Nothing sealed is rewritten; a correction is a new version. A catalog addition adds exercises and changes nothing existing (see [catalog-addition.md](catalog-addition.md)). `coefficients` changes are refused by policy F9. There is no route that edits or deletes an audit event, a configuration or an activation line. The command line never publishes on a real database.

## 8. Procedures

**Validate**: *Proposals* → *Validate*. Read the findings, the exercises added, and the parent hashes (they must equal the reference hashes of the configuration in force in that environment). Nothing is written (an audit event is).
**Publish**: after an accepted validation, review the three hashes, tick the review, type the word, enter your password and a fresh code. The result shows what the server did. The configuration appears as *sealed, not active*.
**Activate**: configuration detail → *Activar*; the panel shows the reference configuration and the manifest hash; give a reason; "Comprobar sin aplicar" rehearses without writing (it still consumes a code). Verify afterwards in *Summary* (coverage, who activated).
**Return**: the same panel on a historical configuration (*Volver*): a new activation of an earlier configuration.

## 9. Extending with a new component

A new versioned component needs: its sealed table (append-only, with the trigger), its content type and validator, a field in the manifest, a change kind admitted by V-E05 and the F9 policy with its own content invariants, reads in `EngineGovernanceReader` (summary, comparison) and a label in the panel. Its operations must go through `AuthenticateAsync` and write audit events like the others; the guard tests that pin the writers and routes have to be updated deliberately.

## 10. Limitations

* Test results are not stored per configuration; they are in the continuous integration of the code.
* Impact measures come from the offline shadow comparison over synthetic profiles; the panel does not run them.
* There is no state "rejected" for a configuration (a refused publication writes nothing); it is a state of the proposal, from the audit.
* The panel proves identity with password + code; the Google variant of the server is not exposed in the screen.
* No Angular end-to-end test against a running server; the integration is covered by API tests with real authentication and by component tests against the API contract.


## Validation of the panel (28 December 2026)

The panel was exercised in a real browser against the real API, not only by tests. The environment is isolated and throw-away: `EngineGovernanceE2EHost` (a test project tool that only runs when `TRAZO_E2E_HOST_DIR` is set) starts the API on Kestrel with an SQLite database in a temporary folder, the catalog and configuration 1 captured as in production on 20 December, accounts of each role and the authenticated operations switched on; `ng serve` proxies `/api` to it. It reads no production setting and has no connection string. PostgreSQL behaviour (triggers, constraints) is **not** covered by that host: it is covered by the `test (postgres)` job of CI.

Verified in the browser, as superadmin with two-factor: login with a recovery code; *Resumen* (active configuration, components, coverage 152 of 153, the capabilities text); *Propuestas* (validation, the three reviewed hashes, publication refused with a wrong second factor and accepted with a correct one, state change to sealed); *Configuraciones* (detail of the new configuration, recomputed hash checks, activation, state change to active, activation row and audit events); *Comparar* (1 → 2: two added, 153 unchanged, invariants kept); *Auditoría* (four events, refused and executed, with actor email while the account exists). As `admin`: no *Motor* entry in the menu and a direct visit to `/engine` lands on `/reviews`. Through the API for every role: 401 anonymous, 403 `admin` and `user`, 200 superadmin (a superadmin without two-factor can read; only writing needs two-factor), 404 for unknown configurations and events, 400 for malformed filters, and an empty list for an unknown outcome.

Not verified visually: an expired session in the middle of an operation (covered by the existing HTTP interceptor tests), screen sizes other than the desktop pane, and keyboard/accessibility audits beyond the roles and labels the tree exposes.

Run it yourself: `TRAZO_E2E_HOST_DIR=<folder> dotnet test tests/Trazo.UnitTests --filter FullyQualifiedName~EngineGovernanceE2EHost`; the file `host.json` in the folder lists the accounts, the password and the one-use recovery codes; create a file named `stop` there to end it.

## Privacy of the audit and traceability of the catalog
See [account-deletion.md](account-deletion.md#engine-governance-audit) (what the audit keeps, how it behaves when an account is deleted, retention decision pending) and [catalog-traceability.md](catalog-traceability.md) (what can and cannot be known about the live catalog at the time of a publication). Executed operations now also record `catalog:activeCount` and `catalog:activeIdsHash` in their hashes. Typed email addresses in reasons and references are replaced by `[email removed]`.

## Audit actor pseudonym (28 December 2026, second change)
Events, sealed notes ("Author ...") and activation lines now carry a random audit identifier (`aa-...`) instead of the account id; the account link lives in `engine_audit_actors` and is deleted with the account. In the read API the audit event field is `actorId` (it was `actorUserId`) and the overview field `activatedByActorId`; the audit filter `actor` takes that identifier. Details, tests and limits: [account-deletion.md](account-deletion.md#engine-governance-audit). Retention proposal: [audit-retention-proposal.md](audit-retention-proposal.md). The migration is `20261228140000_EngineAuditActors` (additive; converts legacy events where there are any).
