#!/usr/bin/env bash
# Prints tested=true when Backend CI already passed for exactly this source tree in a pull request of this repository,
# and tested=false otherwise, including on any error. Needs GH_TOKEN, GITHUB_REPOSITORY and GITHUB_REPOSITORY_ID.
set -uo pipefail
tree="${1:?tree sha}"

no() { echo "$1" >&2; echo "tested=false"; exit 0; }

artifacts="$(gh api "repos/$GITHUB_REPOSITORY/actions/artifacts?name=tested-tree-$tree&per_page=30" \
  --jq ".artifacts[] | select(.expired == false and .workflow_run.head_repository_id == ${GITHUB_REPOSITORY_ID:?}) | .workflow_run.id")" \
  || no "The artifacts could not be listed."

for run in $artifacts; do
  # Anyone can name an artifact: the run behind it has to be a successful pull request run of the backend workflow.
  found="$(gh api "repos/$GITHUB_REPOSITORY/actions/runs/$run" \
    --jq 'select(.path == ".github/workflows/backend-ci.yml" and .event == "pull_request" and .conclusion == "success") | .html_url')" || continue
  if [ -n "$found" ]; then
    echo "Tree $tree already passed in $found" >&2
    echo "tested=true"
    exit 0
  fi
done
no "No successful run for tree $tree."
