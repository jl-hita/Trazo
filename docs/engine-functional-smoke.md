# Engine functional smoke

Three different questions after a deployment, answered by three different things:

| Question | Answer | Where |
|---|---|---|
| Is the service ready? | `/health/ready` (database + engine configuration + expected hashes) | `docs/engine-readiness.md` |
| Does the deployment respond? | the deploy smoke (`smoke_test strict`: health, readiness, catalog, frontend) | `deploy/scripts/trazo-deploy-root.sh` |
| Can the engine still do its job? | **the functional smoke**: `dotnet Trazo.Api.dll --engine-functional-smoke` | this document |

## What it does

It runs in a separate process (the same way as `--engine-capture-dry-run`: the web host is built, never started) and:

1. resolves the engine configuration in force once (`EngineConfigService.SnapshotAsync`), exactly as a request does;
2. reads the active catalog without tracking;
3. checks that both providers cover every active exercise, and maps the catalog into candidates with the configuration;
4. generates one block for three **synthetic** profiles (fixed seed 7, fixed block, fixed start date; hypertrophy intermediate 3 days with gym equipment, strength intermediate 4 days upper/lower with gym equipment, hypertrophy beginner 3 days without equipment);
5. for each: the generation succeeded, every prescribed exercise exists, both providers know it, there are no empty sets or repeated exercises in a session, and the weekly dose computed from the providers' coefficients has no impossible values.

19 verdicts in all (`catalog-readable`, `contribution-provider-covers-catalog`, `priority-provider-covers-catalog`, `candidates-mapped` and five per profile). Nothing is validated scientifically: it catches operational integration failures.

## Guarantees (pinned by tests)

* Pure core (`EngineFunctionalCheck`, Application): no database, clock, random source, file, network, log or write. Deterministic (two runs give identical verdicts).
* The service (`EngineFunctionalSmokeService`) only reads (`AsNoTracking`), never saves, migrates, publishes or activates.
* Reached only by the command, never by an HTTP route; the engine's internals are not exposed.
* It prints no hash: only the configuration id and counts. Exit code `0` all passed, `1` a check failed, `2` it could not run.
* No real user, workout or statistic is read or written; Golden is not touched.

## In the deployment

`trazo-deploy-root.sh` runs it **after** `smoke_test strict`, only for the new version, through `systemd-run --wait --pipe` with the service's user, environment file and hardening (`NoNewPrivileges`, `ProtectSystem=strict`, `ProtectHome`, `PrivateTmp`), limited to 120 s. Anything other than exit 0 with `"passed": true` is a failure and triggers the existing rollback (code only, the schema is not reverted). The rollback itself never runs it (the previous version does not have the command): it keeps using the historical smoke.

Failures that roll back: any failed check, the command not running (database down, configuration unavailable, time out, `systemd-run` missing). Failures that only alert: none yet; there is no alerting channel in the helper, which is why every failure is treated as a rollback.

The helper is a root-owned copy: this only takes effect after it is reprovisioned (see the G3 dossier). The `systemd-run` invocation is covered by a shell test with a simulated `systemd-run`; it is also run against a **real systemd** in a throw-away CI runner (`deploy/tests/systemd-run-real.test.sh`: user, environment file, hardening, exit codes, timeout, a missing binary or user, cancellation of the caller, cleanup of the transient unit, no persistent writes, no interference with another service). That test uses a fake `dotnet`: it proves the invocation, not the engine on the production database; the engine on a restored copy is still part of the G3 rehearsal.

## By hand

```
sudo systemd-run --wait --pipe --collect -p User=trazo -p Group=trazo -p EnvironmentFile=/etc/trazo/trazo.env \
  -p WorkingDirectory=/opt/trazo/current /usr/bin/dotnet /opt/trazo/current/Trazo.Api.dll --engine-functional-smoke
```
