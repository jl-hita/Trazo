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
2. Actions → **Deploy TRAZO** → *Run workflow* → branch `main` → paste the id in `commit`. `redeploy` only lets the *validation* accept the release that is already active: the host helper never overwrites a release directory, so a commit whose release exists on the host (the active one and the last five kept) is refused before anything is built (check 5 below). To run the same code again use the symlink rollback of "Recovering a previous version", or deploy a newer commit.
3. The run is named `Deploy <id>`; its summary records the commit, who asked, the active release before and the result.

## What is checked before anything is built or touched (`deploy/scripts/verify-deploy-request.sh`)
It runs on the deployment runner from the tip of `main`, never from the requested commit:
1. the id is 40 lowercase hexadecimal characters (nothing else reaches a shell or a path);
2. the commit is `main` or an ancestor of `main` (GitHub's comparison says `identical` or `behind`): commits of branches, forks or pull requests are refused;
3. `Backend CI` finished successfully for that exact commit **as a push to `main`**. A failed, cancelled, unfinished or missing run refuses it (it waits up to 45 minutes for one that is still running). A commit that no push to `main` validated, for example one whose push touched no CI path, cannot be deployed: choose the nearest validated one;
4. it is not the release already active (`/opt/trazo/current`), unless `redeploy` is ticked.
5. the host has no release directory for it (`/opt/trazo/releases/<id>`), because the helper (`trazo-deploy`) never overwrites a release. Before this check existed such a request passed the validation, spent the whole build and was refused by the helper at the end. A failed deployment removes its own release directory after rolling back, so retrying the same commit is allowed.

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

This is a procedure to follow **when the owner decides to deploy**; nothing here has been run. It matches the workflow as it is: `Deploy TRAZO` has only `workflow_dispatch`, inputs `commit` (full 40-character id, required) and `redeploy` (boolean, default false, see above), runs only from `main`, one deployment at a time.

**What a deployment does, in order** (`deploy.yml`, `trazo-deploy-root.sh`): validate the request → check the workspace is that commit → ASP.NET Core 10 runtime → restore → .NET vulnerability audit → build → publish → admin build with `npm audit` → helper: lock and journal, stage the release, switch `current`, `systemctl restart trazo` → the API starts and **applies pending migrations, then captures the engine configuration if absent, then seeds the catalog** (`DatabaseInitialization`) → strict smoke (`/health`, `/health/ready` with the engine `valid`) → the engine functional smoke (`--engine-functional-smoke`) → public routes check (a warning only) → catalog snapshot artifact. Any failure after the switch rolls the **code** back (the schema is not reverted), removes the failed release directory and leaves the journal in `rolled-back` (or `failed`: needs a person).

1. **Choose and check the commit.** `git fetch origin && git rev-parse origin/main` gives the full id. It must have a successful `Backend CI` run as a push to `main`. Open the run and check all jobs, including `test (postgres)`.
2. **Migrations this release applies on production** (pending today): `20261228100000_EngineAuditEvents` (table `engine_audit_events` with append-only triggers) and `20261228140000_EngineAuditActors` (table `engine_audit_actors` with a foreign key to `users` ON DELETE CASCADE, a nullable column `AuditActorId` on the events, and a conversion statement that changes nothing where there are no events). Both are additive and run, in that order, inside the API start-up; no manual step. A code rollback leaves both tables in place and harmless.
3. **Back up first** if there is any doubt ([backups.md](backups.md)): a rollback never reverts the schema.
4. **Rehearse the smoke on a copy (recommended, it is what removes the surprise of point 6).** Restore the latest backup (procedure in [backups.md](backups.md); `deploy/scripts/rehearse-trazo-restore.sh` restores into a throwaway database on the server and deletes it at the end, so it does not leave a copy to test against) into a PostgreSQL that is **not** the production one, point a build of the release at it (`ConnectionStrings__Trazo`) and run `dotnet Trazo.Api.dll` once so it migrates and seeds, then `dotnet Trazo.Api.dll --engine-functional-smoke`, and read the report. Never against the production database.
5. **Run it.** Actions → *Deploy TRAZO* → *Run workflow* → branch `main` → paste the id in `commit`; leave `redeploy` unticked. The run is named `Deploy <id>`.
6. **The blocker already known: the D-35 exercises.** Configuration 1 was captured on 20 December from a catalog that did not contain `dumbbell-pullover` (inactive in the seed) and `seated-dumbbell-overhead-tricep-extension` (active). The release seeds them. The functional smoke asks that **every active exercise is covered by the configuration in force** (`contribution-provider-covers-catalog` and `priority-provider-covers-catalog`, each `152/153 active exercises covered`), so it failed and the helper rolled the code back (the failure of 27 December); the seeder guard below removes that cause. The check is correct (an active exercise the configuration cannot read is unusable by the engine) and was not relaxed. The check stays as it is: an active exercise needs a configuration in force that covers it, which needs the catalog addition **published and activated** (publishing alone does not change what is in force). The scenario is reproduced by a test (`TheDeploymentSmokeRefuses...`), and the seeder guard (next section) keeps a new release from bringing in an uncovered active exercise.
7. **Read the result.** Success ends with `Despliegue correcto: <sha>` and `Backend activo: /opt/trazo/releases/<sha>`. On failure the log says which step and why (for the smoke: the JSON of `functional.json` is printed). Diagnose on the host with `readlink -f /opt/trazo/current`, `/var/lib/trazo-deploy/deploy.log`, `journalctl -u trazo -n 200`.
8. **After a successful deployment** (read-only, as superadmin): `/engine` loads; *Resumen* shows configuration 1 in force and the coverage; *Auditoría* is empty; `GET /health/ready` reports the engine `valid`. Writing operations stay off: `EngineConfig:AuthenticatedOperations` is a separate decision made in `/etc/trazo/trazo.env` followed by `sudo systemctl restart trazo`, never as part of the deployment.
9. **If it fails or must be undone.** Code: the helper already rolled back; or run `Deploy TRAZO` for the previous validated commit if its release was pruned, or use the manual symlink rollback above if it is still on the host. Schema: not reverted, and nothing needs reverting for this release.

### How the first release passes the smoke: the seeder guard
Decided and implemented (option B of the previous analysis). **The seeder never brings in an active exercise that the configuration in force does not cover**: a new exercise that the seed marks active but that the configuration's contribution set and priority model do not both know is inserted **inactive**, and the start-up log says so (a warning that lists the ids). The coverage test is the one the engine and the smoke use (`IEngineFieldGuard.CoverageAsync`, the same sealed content as `ProtectedExerciseIdsAsync`); nothing is relaxed in the smoke.

* It holds back new rows, and also an existing **active seed exercise that the configuration in force is known not to cover**: the engine skips such an exercise as a candidate and the smoke refuses the catalog while it is active. This second case is what the rows left by the release of 27 December need (that release inserted the two D-35 exercises before the smoke rolled the code back; the rows stayed). Nothing is switched off when the coverage cannot be read. No scientific data, coefficient, priority or relation is touched, and the seeder never publishes, seals or activates a configuration.
* An existing row that is inactive while the seed says active (a held exercise) stays inactive while it is uncovered; the seeder switches it on at the first run after a configuration that covers it is in force. Seed exercises cannot be switched on from the exercise library (the seed owns them), so that run, at the next API start, is how the exercise appears.
* On a new installation (no configuration captured yet) nothing is restricted: the first capture is taken from that very catalog. If the coverage cannot be read, new exercises are held inactive.
* The catalog-addition validation accepts exactly one difference this creates: the catalog row inactive, the reviewed declaration active, and the exercise unknown to the configuration in force (check V-A41). Every other disagreement is still refused.

**Procedure for D-35 (and any future new exercise).** (1) Deploy: the seeder inserts `seated-dumbbell-overhead-tricep-extension` inactive (and `dumbbell-pullover`, inactive by the seed); the smoke passes. (2) With `EngineConfig:AuthenticatedOperations` on, publish and then activate the catalog addition through the governance procedure. (3) Restart the service (or the next deployment): the seeder activates the exercise, now covered. Until step 3 users simply do not see it. Where to look: a seed-active exercise that is inactive in the library is held; the warning in `journalctl -u trazo` names it.

Merging a pull request does not deploy; the same holds for the pull request that contains this text.

## Deployment record: 28 December 2026
* **Deployed:** `f6704aba7e04e202c05a905e3a1e93872abff453` (main after the pull request that makes the seeder hold an active exercise the configuration does not cover), by *Deploy TRAZO* run 52281734299, `redeploy` off. Result: success (deploy and catalog-snapshot jobs).
* **First attempt, same day:** `3aa58bb` (run 52270414344) failed at the engine functional smoke and rolled the code back. Cause: the two D-35 exercises were already in the database (inserted by the rolled-back release of 27 December, one of them active), so the guard for new rows had nothing to hold. Fixed by the seeder holding an active, uncovered seed exercise inactive. The smoke was not changed.
* **Migrations:** `PlanEngineFacts`, `EngineAuditEvents` and `EngineAuditActors` are applied by the API start-up; the readiness check and the smoke ran against the migrated schema. The migration history table was not read directly from here.
* **After:** `/health/ready` reports the database available and the engine `valid`, configuration 1 in force, hashes matched. The functional smoke passed on its third launch: the first two failed to start the transient systemd unit (`Connection reset by peer`, a host problem, retried by the procedure and logged as a warning). The public catalog lists 152 active exercises, so `seated-dumbbell-overhead-tricep-extension` and `dumbbell-pullover` are held inactive. No configuration was published, sealed or activated; `EngineConfig:AuthenticatedOperations` stays off.
* **Open:** to bring the D-35 exercises in, switch the authenticated operations on, publish and activate the catalog addition, then restart the service (see "How the first release passes the smoke"). Look into the systemd-run launch failures if they recur.
