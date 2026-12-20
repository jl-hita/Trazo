# Engine readiness and the deploy smoke

Liveness and readiness are different questions, and a healthy answer to the first never hides a failure of the second.

| | Endpoint | Question | Answers 200 when |
|---|---|---|---|
| Liveness | `GET /health` | Does the process answer? | Always, while the process runs. It says nothing about the engine. |
| Readiness | `GET /health/ready` | Can the service generate plans and compute statistics? | The database answers **and** the engine configuration in force is valid (below). Otherwise **503**. |

## What readiness checks (in this order; the first failure wins)

1. The database answers. If not: 503 with the existing problem body.
2. A configuration is in force and exists (the activation log does not point at a missing one; its manifest and sealed sets exist). Code `engine-configuration-missing`.
3. Integrity: the manifest and the sealed content match their own hashes. `engine-configuration-corrupt`.
4. Compatibility: the manifest schema and its minimum engine version are supported by this build. `engine-configuration-incompatible`.
5. Completeness: the sealed contribution set and priority model are not empty and cover the same exercises. `engine-configuration-incomplete`.
6. Providers: both providers answer for every exercise the configuration contains. `engine-configuration-provider-unresolvable`.
7. Expected hashes (below). `engine-configuration-contribution-hash-mismatch`, `engine-configuration-priority-hash-mismatch`, `engine-configuration-expected-hashes-required`.
8. Anything else that stops the store from being read: `engine-configuration-unavailable`.

Nothing here ever falls back to the live catalog, the seed or another configuration: that would turn an invalid state into a ready one.

### Responses

Ready (200): `{"status":"ready","database":"available","engine":{"status":"valid","configId":1,"source":"Activation","contributionSet":1,"priorityModel":0,"selectionRule":0,"expectedHashes":"matched"}}`
Not ready (503): `{"status":"unavailable","database":"available","reason":"engine-configuration-missing"}`

The body carries identifiers and a stable code only: no hashes, no content, no exception text. The detail (which set, which exercise) is in the log (`The engine is not ready: …`), also without hash values.
The uptime monitor and the deploy smoke look for `"ready"` (with quotes): a failure body never contains it.

## Expected hashes

The sealed legacy contribution set and priority model are compared with the values the owner reviewed in the capture rehearsal. They are configured with the keys the capture already reads, through the usual environment mechanism:

| Setting (environment variable) | Meaning |
|---|---|
| `EngineConfig:ExpectedLegacySetHash` (`EngineConfig__ExpectedLegacySetHash`) | SHA-256 of the canonical legacy contribution set |
| `EngineConfig:ExpectedLegacyModelHash` (`EngineConfig__ExpectedLegacyModelHash`) | SHA-256 of the canonical legacy priority model |
| `EngineConfig:RequireExpectedHashes` (`EngineConfig__RequireExpectedHashes`) | exactly `true` or `false` (any case, no spaces). `true` makes absent hashes a failure. Missing = not required. **Any other value** (empty, `1`, `0`, `yes`, `no`, `on`, `off`, a typo, surrounding spaces) is an error: the capture refuses to seal anything and readiness answers 503 `engine-configuration-expected-hashes-setting-invalid`. It is never read as `false`. |

They are compared against the sealed legacy content whichever configuration is in force (it is immutable), case-insensitively.

**Policy when they are not configured** (tested): readiness is 200 and reports `"expectedHashes":"notconfigured"`. That is not a verification and it is never reported as `matched`. With only one of them configured it is checked and reported as `partial`. With `RequireExpectedHashes=true`, anything other than both configured and equal is 503.
The deploy smoke below accepts only `matched`, so a deployment of this version never counts as correct without both hashes.

## Deploy smoke (`deploy/scripts/trazo-deploy-root.sh`)

After restarting the service, the smoke for the **new** version (`smoke_test strict`) requires, besides what it always required (live, ready, catalog, frontend): `"status":"ready"`, `"engine":{"status":"valid"`, a numeric `configId`, and `"expectedHashes":"matched"`. A failure invokes the existing `rollback`.
The rollback re-checks the **previous** version with the historical smoke (no engine block: that version does not expose it).

### What the deployment really does on a failed smoke (read from the script, not run)

- It restores the previous release's code link and the previous frontend, restarts the service and runs the historical smoke on it. The database schema is **not** reverted and the activation log is untouched.
- If the previous version also fails the smoke, or there is no previous version (first deployment), it **stops the service** and exits 1.
- The installed helper is `/usr/local/sbin/trazo-deploy`, a root-owned copy installed by `provision-trazo-deploy.sh`; changing the script in the repository does **not** change the installed helper until it is re-provisioned by a person with root. Until then the old smoke runs.
- That the workflow reports failure on exit 1 is read from the workflow; it has not been exercised in production.

## Limitations

- Sealed content that was verified once is cached per process: tampering with the database after the first successful read is detected at the next process start, not by the next probe.
- Only the legacy hashes can be fixed today; there is no expected-hash mechanism for a future non-legacy configuration.
- The tests use synthetic data on SQLite (and the shell test uses synthetic response bodies). Nothing has been run against production.

## Before G3 (verification, not execution)

1. Repeat the read-only capture rehearsal and compare the two hashes with the values above.
2. Set `EngineConfig__ExpectedLegacySetHash`, `EngineConfig__ExpectedLegacyModelHash` and `EngineConfig__RequireExpectedHashes=true` in the service environment, before the first start of the new version.
3. Have `trazo-deploy` re-provisioned from this script, and confirm the installed helper contains `smoke_test strict`.
4. After the deployment: `GET /health/ready` must be 200 with `expectedHashes: matched`.

## The three names

The environment variables are exactly `EngineConfig__ExpectedLegacySetHash`, `EngineConfig__ExpectedLegacyModelHash` and `EngineConfig__RequireExpectedHashes`
(not `…ExpectedModelHash`: a wrong name leaves the hash unconfigured without an error; with `RequireExpectedHashes=true` that stops the capture and
readiness).
