#!/usr/bin/env bash
set -uo pipefail
# Behaviour of deploy/scripts/verify-deploy-request.sh against a fake GitHub API (a `curl` shim that answers from fixtures).
# Nothing here reaches GitHub, the network or production: the script only decides whether a deployment may start.

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCRIPT="$ROOT/deploy/scripts/verify-deploy-request.sh"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/bin" "$WORK/fx" "$WORK/releases"
SHA="$(printf 'a%.0s' $(seq 1 40))"
OTHER="$(printf 'b%.0s' $(seq 1 40))"

# The shim: compare URLs read fx/compare, run listings read fx/runs; a missing fixture is an HTTP failure (curl -f).
cat > "$WORK/bin/curl" <<'SHIM'
#!/usr/bin/env bash
url="${@: -1}"
case "$url" in
  */compare/*) f="$FX/compare" ;;
  */backend-ci.yml/runs*) f="$FX/runs" ;;
  *) exit 22 ;;
esac
[[ -f "$f" ]] || exit 22
cat "$f"
SHIM
chmod +x "$WORK/bin/curl"

pass=0; failed=0
run() { # name expected(0|1) sha [env...]
  local name="$1" expect="$2" sha="$3"; shift 3
  env PATH="$WORK/bin:$PATH" FX="$WORK/fx" GITHUB_REPOSITORY=owner/repo CI_ATTEMPTS=1 CI_SLEEP=0 CURRENT_LINK="$WORK/current" "$@" bash "$SCRIPT" "$sha" >"$WORK/out" 2>&1
  local code=$?; [[ $code -ne 0 ]] && code=1
  if [[ $code -eq $expect ]]; then pass=$((pass+1)); else failed=$((failed+1)); echo "FAIL: $name (exit $code, expected $expect)"; sed 's/^/    /' "$WORK/out"; fi
}
compare() { printf '{"status":"%s"}' "$1" > "$WORK/fx/compare"; }
runs() { # sha event status conclusion branch
  printf '{"workflow_runs":[{"head_sha":"%s","event":"%s","status":"%s","conclusion":%s,"head_branch":"%s"}]}' "$1" "$2" "$3" "$4" "$5" > "$WORK/fx/runs"
}
good() { compare behind; runs "$SHA" push completed '"success"' main; rm -f "$WORK/current"; }

# --- the request itself
good; run "full id accepted" 0 "$SHA"
good; run "short id refused" 1 "${SHA:0:7}"
good; run "uppercase refused" 1 "${SHA^^}"
good; run "injection refused" 1 "$SHA; touch $WORK/pwned"
[[ ! -e "$WORK/pwned" ]] && pass=$((pass+1)) || { failed=$((failed+1)); echo "FAIL: injection executed"; }
good; run "empty refused" 1 ""
good; run "branch name refused" 1 "main"

# --- main or an ancestor of main
good; compare identical; run "tip of main accepted" 0 "$SHA"
good; compare behind; run "ancestor of main accepted" 0 "$SHA"
good; compare ahead; run "commit ahead of main refused" 1 "$SHA"
good; compare diverged; run "diverged commit (a branch) refused" 1 "$SHA"
good; rm -f "$WORK/fx/compare"; run "unknown commit refused" 1 "$SHA"

# --- Backend CI of exactly this commit, as a push to main
good; runs "$SHA" push completed '"failure"' main; run "failed CI refused" 1 "$SHA"
good; runs "$SHA" push completed '"cancelled"' main; run "cancelled CI refused" 1 "$SHA"
good; runs "$SHA" push in_progress null main; run "unfinished CI refused (no wait left)" 1 "$SHA"
good; runs "$OTHER" push completed '"success"' main; run "CI of another commit refused" 1 "$SHA"
good; runs "$SHA" pull_request completed '"success"' main; run "CI of a pull request refused" 1 "$SHA"
good; runs "$SHA" push completed '"success"' feature; run "CI of another branch refused" 1 "$SHA"
good; rm -f "$WORK/fx/runs"; run "no CI answer refused" 1 "$SHA"
good; printf '{"workflow_runs":[]}' > "$WORK/fx/runs"; run "no CI run refused" 1 "$SHA"
good; printf '{"workflow_runs":[{"head_sha":"%s","event":"push","status":"completed","conclusion":"failure","head_branch":"main"},{"head_sha":"%s","event":"push","status":"completed","conclusion":"success","head_branch":"main"}]}' "$SHA" "$SHA" > "$WORK/fx/runs"; run "a rerun that succeeded is enough" 0 "$SHA"

# --- already active (needs real symlinks: skipped where the platform cannot make them, e.g. Git Bash without developer mode)
good; mkdir -p "$WORK/releases/$SHA" "$WORK/releases/$OTHER"; ln -sfn "$WORK/releases/$SHA" "$WORK/current"
if [[ -L "$WORK/current" ]]; then
  run "the active release is refused" 1 "$SHA"
  run "the active release with redeploy is accepted" 0 "$SHA" REDEPLOY=true
  run "the active release with redeploy=false is refused" 1 "$SHA" REDEPLOY=false
  ln -sfn "$WORK/releases/$OTHER" "$WORK/current"
  run "another release being active does not block" 0 "$SHA"
  # The helper never overwrites a release: a commit whose release directory exists is refused up front, active or not, with or without redeploy.
  ln -sfn "$WORK/releases/$SHA" "$WORK/current"
  run "the active release with redeploy is refused when the host already has its release" 1 "$SHA" REDEPLOY=true RELEASES_DIR="$WORK/releases"
  ln -sfn "$WORK/releases/$OTHER" "$WORK/current"
  run "a retained older release is refused" 1 "$SHA" RELEASES_DIR="$WORK/releases"
  rm -rf "$WORK/releases/$SHA"
  run "a commit with no release on the host is accepted" 0 "$SHA" RELEASES_DIR="$WORK/releases"
else
  echo "SKIPPED: symlinks are not available here (the already-active cases run in CI)."
fi

echo "deploy request checks: $pass passed, $failed failed"
[[ $failed -eq 0 ]]
