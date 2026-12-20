# Deployment transition: windows, journal and interruptions

The root helper (`deploy/scripts/trazo-deploy-root.sh`, installed as `/usr/local/sbin/trazo-deploy`) switches the code of the service from one release to
another. This page says what it guarantees when the switch is slow, fails or is interrupted, and what it cannot guarantee.

## Time windows (one per stage)

| Stage | Limit | What happens at the limit |
|---|---|---|
| Migrations + engine capture + process start (the process is alive but `/health` does not answer yet) | `STARTUP_MAX_SECONDS`, default **300 s**, range 60–1800, polled every 5 s | the process is still starting, not "definitively failed": at the limit the deployment fails with *"the process is still starting after N s"* and rolls the code back |
| Crash loop or failed unit (`ActiveState` failed/inactive, or `NRestarts` ≥ 3) | none: **definitive failure at once** | rollback without waiting for the window |
| Readiness, engine identity, hashes, catalog (after `/health` answers) | 12 polls × 5 s = 60 s | rollback, with the reason |
| Functional smoke (`systemd-run`) | `FUNC_SMOKE_TIMEOUT` = 120 s, enforced by systemd (`TimeoutStartSec`, `RuntimeMaxSec`) | failure, rollback |
| Start of the previous version after a rollback | `ROLLBACK_START_SECONDS` = 120 s | the service is stopped, journal `failed` |

Only `STARTUP_MAX_SECONDS` is configurable, from the root-owned file `/etc/trazo/deploy-timeouts.env` (`STARTUP_MAX_SECONDS=600`); an invalid value is
ignored with a warning in the log. Migrations are not given a separate timer: they run in the start of the process, so they use the start window. The
three migrations of the engine configuration are additive (no data rewrite) and are expected to take well under a second; the real figure is
measured in the rehearsal on the restored copy before G3. **A rollback during a migration in progress restarts the service and interrupts it**; each
EF migration runs in its own PostgreSQL transaction by default, so what is left is "some migrations applied, the rest not" (never half of one). The
schema is never rolled back automatically: that is a separate, owner-authorised procedure.

## The journal

`/var/lib/trazo-deploy/state` (root, 0700) is written atomically (temporary file + rename) at each step:
`activating` → `verifying` → `done`, and `rolling-back` → `rolled-back` | `failed`. It records the version and the two release paths to return to.
`/var/lib/trazo-deploy/deploy.log` keeps what the helper said (also to the terminal, which may be gone).

* A journal left in `activating`, `verifying` or `rolling-back` means **the helper died in the middle of a switch**. The next run of the helper, under
  the same `flock`, first rolls the code back to the recorded previous release and exits 1 ("deploy again"). It does not deploy on top of an ambiguous state.
* `failed` means the previous version did not come back either (or there was none): the service is **stopped** and a person must intervene. The next
  deploy warns and continues (a new deployment is how a stopped service comes back).
* Two switches at once are impossible (`flock -n`), so there are no two rollbacks at once.

## Interruptions

From the moment the new release is linked ("point of no return") the helper ignores SIGINT, SIGTERM, SIGHUP and SIGPIPE (the children inherit it), keeps
writing to a log file instead of depending on the terminal, and carries on until the journal says `done`, `rolled-back` or `failed`. So a cancelled
job, a closed terminal or a dropped connection cannot leave an unverified version active: **the CI job may show "cancelled" while the helper finishes**
(look at the log / journal). An unexpected exit of the helper after activation also triggers the rollback.

What it cannot do: **SIGKILL of the helper, an out-of-memory kill, a kernel panic, a power loss or a reboot** cannot be handled by the helper itself.
The journal then stays in `activating`/`verifying`: the `current` link points to a version that was not verified (and the service, enabled with
`Restart=always`, may be running it). The state is visible (journal and log), the next run undoes it, and until then a person can read
`cat /var/lib/trazo-deploy/state` and run the previous release by hand. There is no boot-time recovery unit (it would need real-systemd rehearsal; it is a
proposal, not implemented). Tests of all this: `deploy/tests/deploy-transition.test.sh` (real bash processes, real signals, simulated service).
