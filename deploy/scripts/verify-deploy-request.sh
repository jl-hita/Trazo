#!/usr/bin/env bash
set -euo pipefail

# Validates a request to deploy one commit, BEFORE anything is built or touched. It runs on the deployment runner from the tip of main
# (never from the commit being requested). A deployment is accepted only if:
#   1. the commit is a full 40-hex id (nothing else reaches a shell or a path);
#   2. it is main itself or an ancestor of main (a commit of a branch, a fork or a pull request is refused);
#   3. Backend CI finished successfully for that exact commit, as a push to main (a failed, cancelled or missing run refuses it);
#   4. it is not the release already active, unless REDEPLOY=true is explicit;
#   5. the host has no release directory for it: the deployment helper never overwrites a release, so a commit whose release exists (the active one included, with or
#      without REDEPLOY) would be built and tested for nothing and refused at the very end. It is refused here, before anything is built.
# Environment: GITHUB_REPOSITORY (required), GH_TOKEN, GH_API_URL, CI_ATTEMPTS (default 180), CI_SLEEP (default 15),
# CURRENT_LINK (default /opt/trazo/current), RELEASES_DIR (default /opt/trazo/releases), REDEPLOY, GITHUB_STEP_SUMMARY (optional).

fail() { echo "REFUSED: $*" >&2; [[ -n "${GITHUB_STEP_SUMMARY:-}" ]] && echo "**Deployment refused:** $*" >> "$GITHUB_STEP_SUMMARY"; exit 1; }

sha="${1:-}"
[[ "$sha" =~ ^[0-9a-f]{40}$ ]] || fail "the commit must be a full 40-character lowercase hexadecimal id."
repo="${GITHUB_REPOSITORY:?GITHUB_REPOSITORY is required}"
api="${GH_API_URL:-https://api.github.com}"
get() { curl -fsS -H "Authorization: Bearer ${GH_TOKEN:-}" -H "Accept: application/vnd.github+json" "$1"; }

# 2. main or an ancestor of main: compare main...sha says "identical" or "behind" (the commit is behind main).
status="$(get "$api/repos/$repo/compare/main...$sha" | jq -r '.status' | tr -d '\r')" || fail "GitHub could not compare $sha with main (unknown commit?)."
case "$status" in
  identical|behind) ;;
  *) fail "$sha is not main or an ancestor of main (comparison: $status)." ;;
esac

# 3. Backend CI for this exact commit, as a push to main.
runs_url="$api/repos/$repo/actions/workflows/backend-ci.yml/runs?head_sha=$sha&branch=main&event=push&per_page=20"
attempts="${CI_ATTEMPTS:-180}"; pause="${CI_SLEEP:-15}"
passed=false
for attempt in $(seq 1 "$attempts"); do
  if response="$(get "$runs_url")"; then
    if jq -e --arg sha "$sha" '[.workflow_runs[] | select(.head_sha == $sha and .head_branch == "main" and .event == "push")] | any(.status == "completed" and .conclusion == "success")' <<< "$response" >/dev/null; then
      passed=true; break
    fi
    if jq -e --arg sha "$sha" '[.workflow_runs[] | select(.head_sha == $sha and .head_branch == "main" and .event == "push")] as $r | ($r | length) > 0 and ($r | all(.status == "completed"))' <<< "$response" >/dev/null; then
      fail "Backend CI finished for $sha without a successful run."
    fi
    echo "Waiting for Backend CI of $sha (attempt $attempt/$attempts)..."
  else
    echo "GitHub did not answer (attempt $attempt/$attempts)..."
  fi
  sleep "$pause"
done
[[ "$passed" == true ]] || fail "no successful Backend CI run of $sha was found (a commit that no push to main validated cannot be deployed)."

# 4. Already active?
active="$(basename "$(readlink -f "${CURRENT_LINK:-/opt/trazo/current}" 2>/dev/null || true)")"
if [[ "$active" == "$sha" && "${REDEPLOY:-false}" != "true" ]]; then
  fail "$sha is already the active release; set redeploy to run it again."
fi

# 5. No release of that commit on the host (the helper: "la versión ... ya existe; no se sobrescriben releases").
releases="${RELEASES_DIR:-/opt/trazo/releases}"
if [[ -e "$releases/$sha" ]]; then
  fail "a release of $sha already exists on the host and the deployment helper never overwrites a release. To run the same code again use the manual rollback by symlink (docs/ci-and-deployment.md), or deploy a newer commit."
fi

echo "Deployment of $sha accepted (main: $status; Backend CI: success; active release: ${active:-none})."
if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  { echo "Commit \`$sha\` accepted: $status with main, Backend CI succeeded, active release before: \`${active:-none}\`."; } >> "$GITHUB_STEP_SUMMARY"
fi
