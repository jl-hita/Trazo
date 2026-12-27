# F9.5 — Authorized operations on real configurations: design and recommendation

Status: **alternative A is implemented (see section 8), switched OFF by default and not deployed**; B remains a proposal. Real activation is still not authorized (decision D-28 is conditional). The command line stays fail-closed
([f9-implementation.md](f9-implementation.md) 4.1): `publish`, `activate` and `rollback` are refused on any database that is not provably a disposable rehearsal one, and
no option, flag or variable lifts that. This document says what has to be built, and in what order, so that the owner can authorize a real activation safely.

## 1. What exists today (read from the code)

| Fact | Where | Consequence |
|---|---|---|
| Accounts have a role (`user`, `admin`, `accountant`, `commercial`, `superadmin`) checked on **every** request against the database, so a disabled account or a changed role takes effect immediately | `Program.cs` (`OnTokenValidated`), `SetupEndpoints.SuperadminPolicy` | a superadmin session is already a strong, revocable identity |
| Access tokens last one hour; the role claim is re-read each request | `Program.cs` | a stolen token is useful for at most an hour, but an hour is plenty for one activation: a **fresh proof** is needed per operation |
| Two-factor authentication (TOTP, single-use time steps, recovery codes) exists but is **optional per account**; nothing requires it for a superadmin | `AuthenticationEndpoints`, `Reauthenticator` | "superadmin with second factor" is not what the system enforces today; it has to be enforced for this operation |
| `Reauthenticator` already implements a step-up proof for irreversible actions: password **or** a Google ID token no older than five minutes, **plus** a TOTP/recovery code when two-factor is on; failures count towards the sign-in lockout | `Security/Reauthenticator.cs` (used to delete an account) | the building block for alternative A exists and is tested |
| The activation log stores `ActorRole` (30 characters) and a free `Reason`; no actor id, no manifest hash, no proof | `EngineActivation` | a real authorization needs more columns, hence one **migration** |
| The command line has no identity at all and reaches the database with the host's credentials | `Program.cs` | nothing typed on it can be believed (done in F9.3) |
| Admin endpoints are HTTP routes under the superadmin policy, with tests that every endpoint demands the role | `Admin*Endpoints.cs`, `Endpoints_RequireTheSuperadminRole` tests | the pattern, and its guard tests, already exist |

## 2. The two alternatives

### A. Operation of the web application: superadmin + fresh second factor

A superadmin, signed in, calls three endpoints (`validate/publish`, `activate`, `rollback`). Each call carries a **fresh proof** (`Reauthenticator`, with the second factor
**mandatory** for this operation, not optional), the exact manifest hash that was reviewed, the configuration expected in force, a request id and a reason. The server checks the
proof, the role and all the checks that already exist in `EngineConfigOperations` (hash, expected-active, integrity, policy, log validators), and writes the line with the
authenticated actor.

| Aspect | Assessment |
|---|---|
| Threats covered | someone with the URL but no account; a low-role account; a stolen access token (the fresh proof is separate); replay of a request (single-use TOTP step + request id); an operator typing the wrong thing (hash + expected-active); two people at once (advisory lock) |
| Threats **not** covered | a compromised superadmin **account including its second factor** (phishing the code in real time, the device); a compromised application host or database (whoever controls the process or the database can write the log without any endpoint); a malicious or coerced owner |
| Keys and custody | no new secret: reuses the TOTP key already protected by data protection and the password/Google identity |
| Replay and expiry | TOTP step usable once; proof valid for the single request; request id unique in the log; the request names the manifest hash, so it cannot be redirected to another configuration |
| Separation publish / activate / rollback | three endpoints, each checked on its own; publish may stay at superadmin, activate and rollback may additionally require the proof to be younger than N minutes (suggest 2) |
| Change between review and execution | the request carries the manifest hash and the expected-active id; the server recomputes both under the lock and refuses a difference |
| Recovery from errors | rollback is a new line (already built); an endpoint that fails writes nothing |
| Operations | an owner in a browser, no host access needed; the same panel that already runs the backups and the Drive restore |
| Cost | small: one migration, three endpoints reusing existing checks and `Reauthenticator`, one flag to require 2FA, tests |

### B. Signed authorization verified with a key that is not on the host

The owner signs, **offline**, a statement `{ configId, manifestHash, expectedActive, activationId, notBefore, notAfter, operation }` with a private key kept on a hardware key or
an offline machine. The host holds only the **public** key (a deployment-time setting, not in the repository). The command (or an endpoint) verifies the signature, the validity
window, the hash and the id against the database, then writes the line with the key fingerprint as the actor.

| Aspect | Assessment |
|---|---|
| Threats covered | everything A covers **plus** a compromised account or application host: without the private key nobody can produce a valid authorization; a coerced insider with only server access |
| Threats **not** covered | theft of the private key itself; the host operator replacing the **public** key in the settings (so the key's integrity must be protected by a second channel: the fingerprint is recorded in each line and published out of band); writing the log directly in the database (no signature can stop whoever has database credentials unless the database refuses it, see section 5) |
| Keys and custody | a new secret to generate, back up, rotate and revoke; loss of the key means no real operation until a new public key is deployed (a deploy, deliberately) |
| Replay and expiry | explicit: `activationId` unique, `notAfter` short (suggest 30 minutes), `operation` inside the signed statement |
| Separation | one signed statement per operation; different keys per operation are possible |
| Change between review and execution | the manifest hash is inside the signature |
| Recovery | rollback needs its own signature, so the key must be reachable in an emergency (a cost of B) |
| Operations | heavier: the owner signs outside the system and pastes the statement; a tool to produce it is needed |
| Cost | larger: signature format, canonical encoding, key rotation, a CLI/endpoint to verify, tests with generated test keys (never a real one in the repository) |

### Are they equivalent? No.

A protects against **outsiders and stolen sessions** and costs little; it trusts the application host and the owner's account. B protects against **a compromised host or
account** and costs more; it adds a secret to keep. Neither protects against someone who has database credentials and writes the rows by hand: that is the job of section 5.

## 3. Recommendation

1. **Build A first**, restricted to the three operations, with the second factor **required** for the actor and a fresh proof per call. It closes the gap that matters today (an
   authenticated, accountable actor in the log) with existing infrastructure and one migration.
2. **Treat B as the second layer for the activation only** (not for publishing), to be added when a second person has access to the host or the owner wants protection against a
   compromised host. Design the log columns now so that B can be added without another migration (`proofKind`, `proofRef`).
3. Keep the rehearsal-only rule of the command line permanently: even with A, **the command line never writes to a real database**. Real operations happen only through the
   authenticated surface. Nothing is enabled by a flag.

## 4. Contract and flow for A (to implement later, after the owner chooses)

**Migration (as first designed; the implementation did not need it, see section 8):** `engine_activations` gains `ActorUserId uuid null`, `ManifestHash varchar(64) null`, `ProofKind varchar(20) null`, `ProofRef varchar(100) null`,
`RequestId varchar(64) null` (unique where not null). The existing trigger that refuses UPDATE and DELETE keeps protecting them. `engine_configs` gains `AuthorUserId uuid null`.
Lines written by the legacy capture keep `null` and remain valid.

**Endpoints** (all under the superadmin policy, none anonymous, none reachable by the web console roles of lower rank):

| Request | Body (all required) | Effect |
|---|---|---|
| `POST /api/v1/admin/engine-config/validate` | none | dry run: the same report as the command line, with the manifest hash |
| `POST /api/v1/admin/engine-config/publish` | `expectedManifestHash`, `requestId`, `proof{password or idToken, code}` | writes model, rule, manifest (never the log) |
| `POST /api/v1/admin/engine-config/activate` | `configId`, `manifestHash`, `expectedActive`, `requestId`, `reason`, `proof` | one log line |
| `POST /api/v1/admin/engine-config/rollback` | `configId` or `toPrevious`, `manifestHash`, `expectedActive`, `requestId`, `reason`, `proof` | one log line |

**Order of checks:** policy role → actor account enabled, role superadmin, **two-factor enabled** → fresh proof valid (counts failures) → request id unused → then the checks that
`EngineConfigOperations` already does under the advisory lock. The actor id, the manifest hash and the proof kind go into the line. Any refusal writes nothing and is itself
logged as an operational event (not in the activation log).

**Not allowed:** a request body that names a role, an actor or "authorized"; a header-based service credential; a toggle of the proof requirement; skipping the second factor
for an account that has not enabled it (the answer is "enable two-factor first").

## 5. Hardening that applies to both

* **Database role of the application.** The user the application connects with should be unable to `UPDATE`/`DELETE` the five engine tables (the triggers already refuse it) and,
  if feasible, `INSERT` into `engine_activations` only through a function that checks its inputs; that would also stop a direct write that skips the endpoint.
* **Alerts.** Every new line of the activation log raises a notification to the owner (the push channel of the backups can be reused); an unexpected line is then noticed.
* **Dual control (optional).** The activation could require two distinct superadmins (propose / confirm); only worth it when a second superadmin exists.

## 6. Tests the implementation has to bring

1. A request without a session, with a non-superadmin role, with a disabled account, and with a superadmin who has not enabled two-factor: refused, nothing written.
2. A valid session but no proof, a wrong password, a reused TOTP step, a Google token older than five minutes: refused; failures count towards the lockout.
3. A request that names a role, an actor or an "authorized" field: refused by the contract (unknown property).
4. The manifest hash of another configuration, a stale expected-active, a repeated request id, two simultaneous valid requests: exactly one line.
5. The line records the authenticated actor, the hash and the proof kind; a second activation by another actor shows both.
6. The command line still refuses the three operations on every non-rehearsal database, and no option or setting changes that (the F9.3 tests stay).
7. Every admin engine route is covered by the "requires the superadmin role" guard tests; a source guard that nothing else writes `engine_activations`.
8. On PostgreSQL (CI): the migration, the unique request id, the triggers on the new columns, concurrency.
9. A rehearsal of the whole flow against a disposable database with a test account and a test TOTP key (never a real account).

## 7. What is needed to enable a real operation (checklist)

| # | Item | Owner of the item |
|---|---|---|
| 1 | The owner chooses A (recommended), B or both | owner |
| 2 | D-28 and D-39b decided | owner |
| 3 | Endpoints + tests of section 6 implemented and reviewed (done in the implementation pull request; no migration, see section 8) | engineering |
| 4 | Two-factor enabled on the owner's superadmin account | owner |
| 5 | Production build with the above deployed (a separate, explicit act) | owner |
| 6 | Verified backup, `/health/ready` green, configuration in force = 1 | operations |
| 7 | The owner reviews the manifest hash printed by `validate` and authorizes that hash | owner |
| 8 | F9.5 runs (the procedure in [f9-activation-request.md](f9-activation-request.md)) through the authenticated surface | owner + engineering |

Until items 1–5 exist, **real activation is not possible, by design**.

## 8. What is implemented (alternative A)

`AdminEngineConfigEndpoints` (`/api/v1/admin/engine-config`): `GET status` and `POST validate` (read only, superadmin) and `POST publish | activate | rollback`.

* **Switch.** The three writing routes answer 403 `engine_operations_disabled` unless the deployment sets `EngineConfig:AuthenticatedOperations=true`. It is off by default; nothing in the repository turns it on.
* **Order of checks** (each refusal happens before anything about the configurations is read or written): switch, proof present, account (exists, enabled, role superadmin), two-factor **enabled** (else 403 `two_factor_required`), then the proof, consumed by the request: password or a fresh Google token **plus** a one-use TOTP or recovery code (failures count towards the sign-in lockout). The operations then re-check hash, expected-in-force, integrity, policy and the log validators under the database lock.
* **Contract.** Unknown properties in the body (a role, an actor, "authorized") are refused with 400. The request carries the reviewed manifest hash, the configuration expected in force, an activation id (a repeat is recognised, not applied twice) and a reason; there is no way to name an actor.
* **Record.** The actor is not taken from the request: `EngineOperationActor` is built in exactly one place (a source test guards it). The log line carries `ActorRole = superadmin` and the actor id, the proof kind and the manifest hash in its reason; a published configuration carries the author id in its note.
* **Command line.** Unchanged and still refuses every write outside a disposable rehearsal database; it cannot build an actor.

Deviation from section 4: **no migration**. The activation id is already unique and replay-protected, and the actor id, proof kind and hash fit the existing text columns (`Reason` 500, `Note` 500). Dedicated columns (`ActorUserId`, `ManifestHash`, `ProofKind`) can be added later without changing this contract. Alternative B (offline signature) is not implemented.

Tests: `F95FailureSafetyTests` (a failure on the last write of a publish, an activation or a rollback leaves no partial rows and the configuration in force unchanged) and `F95AuthenticatedOperationsTests` (roles, switch, missing two-factor, wrong or missing proof, unknown body properties, a proof that cannot be reused, the whole publish → activate → repeated request → hash-mismatch cycle on a database the command line refuses, and the source guards).
