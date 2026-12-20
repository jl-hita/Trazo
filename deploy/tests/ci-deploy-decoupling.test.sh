#!/usr/bin/env bash
set -uo pipefail
# Static proof that nothing starts a production deployment by itself: it reads the workflows and checks WHEN each can run, not only that
# the YAML parses. A real run of the triggers is GitHub's; what can be shown offline is that no trigger path leads to the deploy.

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
WF="$ROOT/.github/workflows"
pass=0; failed=0
check() { if eval "$2"; then pass=$((pass+1)); else failed=$((failed+1)); echo "FAIL: $1"; fi; }

# Events of a workflow: the two-space-indented keys under the top-level `on:` block.
events() { awk '/^on:/ {on=1; next} on && /^[^ #]/ {on=0} on && /^  [a-z_]+:/ {sub(/^  /,""); sub(/:.*/,""); print}' "$1" | sort | tr '\n' ' '; }

check "deploy.yml is started by workflow_dispatch and by nothing else" '[[ "$(events "$WF/deploy.yml")" == "workflow_dispatch " ]]'
check "Backend CI runs on push, pull_request and a manual replay only" '[[ "$(events "$WF/backend-ci.yml")" == "pull_request push workflow_dispatch " ]]'
check "Admin CI runs on push and pull_request only" '[[ "$(events "$WF/admin-ci.yml")" == "pull_request push " ]]'
check "the uptime monitor only observes (schedule and manual)" '[[ "$(events "$WF/uptime-monitor.yml")" == "schedule workflow_dispatch " ]]'

check "no workflow reacts to the end of another (workflow_run)" '! grep -rqE "^\s*workflow_run:" "$WF"'
check "no workflow can be called by another (workflow_call)" '! grep -rqE "^\s*workflow_call:" "$WF"'
check "no workflow uses repository_dispatch" '! grep -rqE "repository_dispatch" "$WF"'
check "no workflow starts another one (gh workflow run, the dispatches API)" '! grep -rqE "gh workflow run|actions/workflows/[^ ]*/dispatches|createWorkflowDispatch" "$WF" "$ROOT/deploy" --include=* --exclude=ci-deploy-decoupling.test.sh'
check "no workflow calls the privileged deployment helper except deploy.yml" '[[ -z "$(grep -rlE "trazo-deploy" "$WF" | grep -v "/deploy.yml$")" ]]'
check "the production runner is used by deploy.yml and by nothing else" '[[ -z "$(grep -rlE "self-hosted" "$WF" | grep -v "/deploy.yml$")" ]]'
check "pull requests never reach the production runner (no pull_request in deploy.yml)" '! grep -qE "pull_request" "$WF/deploy.yml"'

DEPLOY="$WF/deploy.yml"
check "the deployed version is the requested commit, never the tip of the branch" '! grep -qE "github\.sha|workflow_run" "$DEPLOY"'
check "the job only runs from the definition on main" 'grep -qE "if: github.ref == .refs/heads/main." "$DEPLOY"'
check "concurrent deployments are serialised and never interrupted" 'grep -q "group: trazo-production" "$DEPLOY" && grep -q "cancel-in-progress: false" "$DEPLOY"'
check "the commit input is required" 'awk "/inputs:/{i=1} i&&/commit:/{c=1} c&&/required: true/{print \"y\"; exit}" "$DEPLOY" | grep -q y'
line() { grep -n "$1" "$DEPLOY" | head -1 | cut -d: -f1; }
v="$(line 'run: bash deploy/scripts/verify-deploy-request.sh')"; r="$(line 'ref: \${{ inputs.commit }}')"; b="$(line 'name: Build$')"; d="$(line 'trazo-deploy-atomic.sh')"; a="$(line 'name: Audit .NET dependencies')"
check "validation comes before the checkout of the commit, the build and the deployment" '[[ -n "$v" && -n "$r" && -n "$d" && "$v" -lt "$r" && "$r" -lt "$b" && "$b" -lt "$d" ]]'
check "the dependency audit and the build still precede the deployment" '[[ -n "$a" && "$a" -lt "$b" && "$b" -lt "$d" ]]'
check "the validation script is the one on main (the first checkout has no ref)" '[[ "$(sed -n "$((v-12)),$((v))p" "$DEPLOY" | grep -c "ref:")" -eq 0 ]]'
check "the workspace is compared with the validated commit" 'grep -q "git rev-parse HEAD" "$DEPLOY"'
check "the atomic helper, the runtime check and the public-routes check are still part of the deployment" 'grep -q "trazo-deploy-atomic.sh" "$DEPLOY" && grep -q "Verify ASP.NET Core 10" "$DEPLOY" && grep -q "check-trazo-public-routes.sh" "$DEPLOY"'
# No ${{ inputs.* }} inside a shell script body (a `run:` line or the lines of a `run: |` block): inputs reach the shell only as env values.
interpolated_inputs() {
  awk '/^ *run: *\|/ {r=1; next} /^ *- / {r=0} /^ *run:/ && /\$\{\{ *inputs\./ {print; bad=1} r && /\$\{\{ *inputs\./ {print; bad=1} END {exit bad}' "$1"
}
check "the commit input never reaches a shell by interpolation, only through env or with:" 'interpolated_inputs "$DEPLOY" >/dev/null'
check "the validation script checks the id format, main ancestry, Backend CI and the active release" 'for k in "\^\[0-9a-f\]\{40\}\\$" "compare/main" "backend-ci.yml/runs" "CURRENT_LINK"; do grep -qE "$k" "$ROOT/deploy/scripts/verify-deploy-request.sh" || exit 1; done'
check "Backend CI still runs the deploy script tests" 'grep -q "deploy-request.test.sh" "$WF/backend-ci.yml" && grep -q "ci-deploy-decoupling.test.sh" "$WF/backend-ci.yml"'

echo "ci/deploy decoupling checks: $pass passed, $failed failed"
[[ $failed -eq 0 ]]
