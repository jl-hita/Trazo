# Catalog addition: adding exercises to a sealed configuration without touching what exists

Status: implemented and tested on 28 December 2026. **Not sealed, published or activated anywhere**, and not deployed.

## 1. What it is, and why it has its own kind

A configuration is the muscle contribution set, the priority model and the selection rule the engine reads. A new catalog exercise is unknown to every sealed configuration, and the deployment smoke rightly refuses a catalog whose active exercises the engine cannot read (the case of 27 December). Covering it needs a new set **and** a new priority model, which the rule "a manifest changes only one thing" (V-E05) forbids, and a coefficients change is refused by policy F9.

`catalog_addition` is the one explicit, narrow exception. The name says what it does (it adds to the catalog); "extension" was rejected because it would also describe changing what is already there, and "coefficients" would be false because no coefficient changes.

## 2. What it may change and what it may not

| May | May not |
|---|---|
| Add exercises that no earlier content knows, each declared in full: id, active or not, at least one contribution on the published scale, priority 0 to 100, lift specificity (`none` is a statement) | Change, remove or reorder any contribution, priority, lift specificity or declared state of an exercise that exists |
| Add inactive exercises (they are in the content, never required to be covered) | Change the global rules of the priority model (the objective section), or the selection rule |
| | Infer, default or complete anything: a missing or unknown property in the declaration is an error |
| | Re-declare an existing exercise, even with the same values |

The rules are the codes `V-A…` of `CatalogAdditionValidator`: they are checked on the **content**, not on the manifest, so they hold for what is stored: when the configuration is published, again when it would be activated, and the manifest rule V-E05 accepts the kind only if it moves the set and the model together and never the selection rule. Any other kind is still refused when it moves coefficients and priorities together.

Hashes: the new content is canonical JSON (four decimals, ordinal order) hashed with SHA-256, so the same declaration over the same parent always gives the same hashes. The parent's rows are not rewritten (sealed tables refuse updates and deletes); the proof that the previous configuration is intact is that its own hashes are unchanged and that every entry of it is byte-identical in the new content.

## 3. The four things that are kept apart

| Step | What it does | Writes | Who |
|---|---|---|---|
| Prepare | A reviewed declaration is shipped in the code (`Seeds/engine-addition-<id>.json`); the id picks a file by name, never a path | nothing | a change to the repository |
| Validate | Builds the content, applies every V-A rule, compares the declaration with the catalog rows and with the hashes of the configuration in force, reports the manifest it would publish | nothing | any superadmin |
| Publish (seal) | In one transaction under the advisory lock: the new set, the new priority model and the manifest. Needs the reviewed hashes of the parent set, parent model and manifest; refuses if any differs. Idempotent | three immutable rows | an authenticated superadmin, second factor, fresh proof |
| Activate / roll back | Appends a line to the activation log: hash of the manifest reviewed, configuration expected in force, a request id, a reason. Rolling back is a new line that points to an ancestor | one log line | the same |

Publishing is not activating: the engine changes nothing until the log has the line.

## 4. Routes

`POST /api/v1/admin/engine-config/catalog-addition/validate` (superadmin, reads) and `.../catalog-addition/publish` (superadmin, proof). Activation and rollback use the existing `activate` and `rollback`. Bodies that name a role, an actor or anything unknown are refused, not ignored. The command line cannot publish on a real database (it refuses anything that is not a disposable rehearsal one).

## 5. Identity, second factor and audit

* The identity comes from the signed-in session; the role is read from the database on each request. The account must be enabled and have two-factor authentication on. Then the request must carry a **fresh proof** (password or a recent Google token, plus a one-use code) that this request consumes; failures count toward the sign-in lockout. A refusal says only that the proof was not accepted.
* The routes answer 403 until `EngineConfig:AuthenticatedOperations` is switched on at deployment. It has never been switched on in production.
* Replays and stale requests: a spent code cannot be reused; the activation id makes a repeated request recognisable (`V-X08`); `V-X12` refuses a request whose "expected in force" is not what is in force; the manifest hash binds the request to one configuration; all checks run under one advisory lock in one transaction. The routes are rate limited (the API is called with bearer tokens, so there is no cookie to forge: CSRF does not apply).
* Audit: the sealed rows carry author role, author id, proof kind and the declaration hash; the activation line carries role, actor id, proof kind, manifest hash, previous configuration, reason and reference, and the log is append-only (application and PostgreSQL triggers). Refused attempts are only in the application log. **Update (28 December 2026):** a dedicated append-only audit table and the administration screen now exist ([engine-governance.md](engine-governance.md)).
* Which configuration is active and who activated it: `GET .../status` and the activation log.

## 6. Recovery

A rollback to the previous configuration is a new log line pointing at it; the activation validator allows the set to move backwards only toward an ancestor of the configuration being left. The sealed rows of both configurations stay, unchanged. A failed publication writes nothing (one transaction). A configuration that does not resolve after publication is reported (`V-X03`).

## 7. Shadow comparison

`SealedCatalogExtensionProposalTests` runs the offline shadow evaluator (the real generator, the real catalog) with configuration 1 as the active side and the addition as the candidate, over the 72-scenario standard grid. See section 10 of [sealed-catalog-extension-proposal.md](sealed-catalog-extension-proposal.md) for the measured result. It is an offline execution over synthetic profiles, not an observation of production.

## 8. Limitations that remain

* The addition is refused on top of a configuration that already carries objective priorities (an objective section would need cells for the new exercises); publish the addition first.
* Only exercises can be added: nothing existing can be corrected by this kind. A correction is a `coefficients` change, still refused by policy F9.
* The administration screen and the dedicated audit now exist: see [engine-governance.md](engine-governance.md).
* The tests of the endpoint run on SQLite; the PostgreSQL triggers and migrations are exercised by the PostgreSQL tests of CI.

## The seeder holds uncovered exercises inactive
A new exercise the seed marks active is inserted inactive while the configuration in force does not cover it (see "How the first release passes the smoke" in [ci-and-deployment.md](ci-and-deployment.md)). The validation of a declaration therefore accepts one difference: the catalog row inactive and the declaration active, for an exercise the configuration in force does not know (V-A41). After the addition is activated, the exercise is switched on by the next seeder run (the next API start).

## Operator runbook: publishing and activating the D-35 addition
Nothing below has been run. The content of the declaration was authorised provisionally on 22 December 2026 (D-35; see `alternatives-d35.md`, `pullover-decision-d38.md`); **publishing and activating it on production is a separate operation that the owner performs or explicitly orders.** The console shows "No disponible ahora" until steps 1 and 2 are done; that message is correct, not a defect.

1. **Two-factor on the account.** In the admin console, in the account security section, turn on two-factor authentication for the superadmin account and keep its recovery codes. The operations refuse accounts without it, and it cannot be simulated or bypassed.
2. **Switch the operations on, for the shortest time.** On the server, add `EngineConfig__AuthenticatedOperations=true` to `/etc/trazo/trazo.env` (root-only file; keep a copy first) and `sudo systemctl restart trazo`. Check `/health/ready` afterwards.
3. **Validate** in *Motor → Propuestas* (catalog addition `d35-two-exercises`). Read the findings and the three hashes it shows (parent set, parent model, manifest). Nothing is written.
4. **Publish** with a fresh proof (password or recent Google token plus a one-use code). The publication is bound to the hashes of that validation; if anything changed in between it is refused. Publishing activates nothing.
5. **Activate** with a second proof, a reason and a reference. Configuration 2 is then in force; roll back with the panel's rollback (a new line in the log, nothing is deleted) if anything looks wrong.
6. **Restart the service** (`sudo systemctl restart trazo`): the seeder then switches `seated-dumbbell-overhead-tricep-extension` on, now that it is covered. Check `/api/v1/exercises` lists 153 active exercises and `/health/ready` shows `configId` 2.
7. **Switch the operations off again**: remove the line, restart, and check the panel shows them unavailable. Leaving them on permanently widens the attack surface for no benefit between operations; the gate (superadmin, two-factor, fresh proof, hashes) stays in force while they are on.

Rollback of the whole thing: roll back the activation (step 5), restart; the exercise is held inactive again by the seeder (an active seed exercise the configuration in force does not cover is held inactive).
