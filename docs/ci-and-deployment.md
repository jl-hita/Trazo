# CI, integration and deployment

Three different things, deliberately separate:

| | What it is | When it runs | Does it touch production? |
|---|---|---|---|
| **CI** | `Backend CI` and `Admin Web CI`: build, tests, scorecard, PostgreSQL, scripts | On every pull request, on every push to `main` (merge) and on a manual replay | No. They run on GitHub-hosted runners |
| **Integration** | Merging a pull request into `main` | When someone merges, after the pull request's CI passed | No. A merge runs CI on `main` and nothing else |
| **Deployment** | `Deploy TRAZO`: builds one commit and activates it on the production host | **Only** when someone requests it (Actions → Deploy TRAZO → Run workflow) | Yes. It is the only path to production |

Before this change a successful `Backend CI` on `main` started `Deploy TRAZO` by itself, so every merge deployed (incident INC-128). Now nothing
does: the deployment workflow has no trigger other than `workflow_dispatch`, and a test pins that no other workflow can start it.

## Requesting a deployment
1. Choose the commit: the full 40-character id of `main` or of an ancestor of `main` (`git rev-parse origin/main`).
2. Actions → **Deploy TRAZO** → *Run workflow* → branch `main` → paste the id in `commit`. Tick `redeploy` only to run an already active release again.
3. The run is named `Deploy <id>`; its summary records the commit, who asked, the active release before and the result.

## What is checked before anything is built or touched (`deploy/scripts/verify-deploy-request.sh`)
It runs on the deployment runner from the tip of `main`, never from the requested commit:
1. the id is 40 lowercase hexadecimal characters (nothing else reaches a shell or a path);
2. the commit is `main` or an ancestor of `main` (GitHub's comparison says `identical` or `behind`): commits of branches, forks or pull requests are refused;
3. `Backend CI` finished successfully for that exact commit **as a push to `main`**. A failed, cancelled, unfinished or missing run refuses it (it waits up to 45 minutes for one that is still running). A commit that no push to `main` validated, for example one whose push touched no CI path, cannot be deployed: choose the nearest validated one;
4. it is not the release already active (`/opt/trazo/current`), unless `redeploy` is ticked.

Then the workspace is checked to be exactly that commit, and the existing steps follow unchanged: ASP.NET Core 10 runtime, restore, .NET vulnerability audit
(High/Critical stop it), build, publish, admin build with `npm audit`, the atomic helper (`trazo-deploy`: lock, journal, readiness, engine identity and hashes,
functional smoke, automatic rollback) and the public routes check.

## Controls against accidents
- No trigger but a manual request; only the definition on `main` runs (`github.ref == refs/heads/main`); pull requests can never reach the production runner (it is used by no other workflow).
- One deployment at a time, never interrupted (`concurrency: trazo-production`; the helper also holds `flock`).
- The commit is validated first and is the only version deployed (`TRAZO_VERSION`, release directory and catalog artifact carry its id).
- The input reaches the shell only through environment variables.

## Consulting the result
The run page (summary and logs). The log ends with `Despliegue correcto: <sha>`, `Backend activo: /opt/trazo/releases/<sha>`. On the host: `readlink -f /opt/trazo/current`,
`/var/lib/trazo-deploy/deploy.log`, `systemctl status trazo`. A green run proves the helper finished and its smoke passed; it is not a functional verification of every feature.

## Recovering a previous version
- Code: run `Deploy TRAZO` for the previous validated commit, or on the host `sudo ln -sfn /opt/trazo/releases/<previous-sha> /opt/trazo/current && sudo systemctl restart trazo` (the last 5 releases are kept). A rollback reverts code, **not** the schema: see `deployment-runbook.md` and `deploy-transition.md`.
- A failed deployment rolls back by itself (`deploy-transition.md`).

## Merging without deploying
Merge as usual. Nothing is deployed until a deployment is requested for a commit; a later request for any newer commit includes everything merged before it.

## Tests that guard this
`deploy/tests/ci-deploy-decoupling.test.sh` reads the workflows and proves what can start a deployment (and that validation comes before the build and the helper);
`deploy/tests/deploy-request.test.sh` runs the validation script against a fake GitHub API (format, ancestry, CI states, active release). Both run in `Backend CI`.

## First deployment that contains the engine governance (not requested yet)

This is a procedure to follow **when the owner decides to deploy**; nothing here has been run. It matches the workflow as it is: `Deploy TRAZO` has only `workflow_dispatch`, inputs `commit` (full 40-character id, required) and `redeploy` (boolean, default false), runs only from `main`, and one deployment at a time.

1. **Choose and check the commit.** `git fetch origin && git rev-parse origin/main` gives the full id. It must have a successful `Backend CI` run as a push to `main` (the validation script refuses anything else). Open the run and check all jobs, including `test (postgres)`.
2. **Know what the release carries.** The migration `20261228100000_EngineAuditEvents` (new table `engine_audit_events` plus its append-only triggers) is applied by the API at start-up (`DatabaseInitialization` → `MigrateAsync`), inside the deployment, not by hand. It only creates a table: the previous release keeps working if the code is rolled back, and a rollback of code does **not** remove the table.
3. **Back up first** if there is any doubt (`docs/backups.md`): the schema change is additive but a rollback never reverts the schema.
4. **Run it.** Actions → *Deploy TRAZO* → *Run workflow* → branch `main` → paste the id in `commit`; leave `redeploy` unticked (tick it only to run the already active release again). The run is named `Deploy <id>`.
5. **Read the result.** Success ends with `Despliegue correcto: <sha>` and `Backend activo: /opt/trazo/releases/<sha>`; the summary records who asked and the result. On failure the helper rolls the code back by itself and says why; read the failing step (validation, runtime, audit of dependencies, build, helper smoke, public routes warning).
6. **Known interaction to check beforehand.** The helper's functional smoke refuses a catalog whose active exercises the configuration in force does not cover (the two exercises of the D-35 proposal, `dumbbell-pullover` and `seated-dumbbell-overhead-tricep-extension`, are the known case; see [catalog-addition.md](catalog-addition.md)). Whether that refusal happens depends on the catalog the target release seeds on the production database, which was not inspected for this procedure; read the smoke log and do not weaken the smoke to get past it.
7. **After a successful deployment** (all read-only, as superadmin): `/engine` loads; *Resumen* shows configuration 1 in force and the coverage; *Auditoría* is empty; `GET /health/ready` reports the engine `valid`. Writing operations stay off: `EngineConfig:AuthenticatedOperations` is a separate decision made in `/etc/trazo/trazo.env` followed by `sudo systemctl restart trazo`, never as part of the deployment.
8. **If it fails or must be undone.** Code: run `Deploy TRAZO` for the previous validated commit, or the manual symlink rollback above. Schema: not reverted (and nothing needs reverting for this release).

Merging a pull request does not deploy; the same holds for this change.
