#!/usr/bin/env bash
# Checks tools/update-citation.sh, which tools/semantic-release-prepare.sh runs.
#
# CITATION.cff must follow stable releases only: a stable version on main sets
# version and date-released, a beta version or a release on develop leaves the
# file byte-identical. Everything runs on copies in a temp directory.
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)
script="$root/tools/update-citation.sh"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

failures=0

check() {
  local label="$1"
  local want="$2"
  local got="$3"
  if [[ "$got" != "$want" ]]; then
    echo "FAIL: $label (expected $want, got $got)" >&2
    failures=$((failures + 1))
  else
    echo "ok: $label"
  fi
}

today=$(date -u +%Y-%m-%d)

fresh() {
  cp "$root/CITATION.cff" "$work/CITATION.cff"
}

# --- stable release on main -------------------------------------------------

fresh
GITHUB_REF_NAME=main bash "$script" 1.19.0 "$work/CITATION.cff" >/dev/null
check "stable on main succeeds" 0 "$?"
check "stable on main sets the version with the v prefix" "version: v1.19.0" \
  "$(grep -E '^version:' "$work/CITATION.cff")"
check "stable on main sets date-released to today (UTC)" "date-released: $today" \
  "$(grep -E '^date-released:' "$work/CITATION.cff")"
check "stable on main keeps cff-version" "cff-version: 1.2.0" \
  "$(grep -E '^cff-version:' "$work/CITATION.cff")"
check "stable on main changes only version and date-released" "" \
  "$(diff "$root/CITATION.cff" "$work/CITATION.cff" | grep -E '^[<>]' | grep -vE '^[<>] (version|date-released):' || true)"

fresh
GITHUB_REF_NAME=main bash "$script" v2.0.0 "$work/CITATION.cff" >/dev/null
check "a leading v in the argument is not doubled" "version: v2.0.0" \
  "$(grep -E '^version:' "$work/CITATION.cff")"

# --- prepare script end to end ----------------------------------------------

fresh
cp -r "$root/tools" "$work/tools"
printf '# Changelog\n' >"$work/CHANGELOG.md"
(cd "$work" && GITHUB_REF_NAME=main bash tools/semantic-release-prepare.sh 1.20.0 >/dev/null)
check "prepare script: stable updates CITATION.cff" "version: v1.20.0" \
  "$(grep -E '^version:' "$work/CITATION.cff")"

fresh
(cd "$work" && GITHUB_REF_NAME=develop bash tools/semantic-release-prepare.sh 1.20.0-beta.1 >/dev/null)
check "prepare script: beta succeeds" 0 "$?"
check "prepare script: beta leaves CITATION.cff unchanged" 0 \
  "$(cmp -s "$root/CITATION.cff" "$work/CITATION.cff"; echo $?)"

# --- prereleases and non-main branches skip ---------------------------------

fresh
GITHUB_REF_NAME=develop bash "$script" 1.19.0-beta.1 "$work/CITATION.cff" >/dev/null
check "beta on develop succeeds" 0 "$?"
check "beta on develop leaves CITATION.cff unchanged" 0 \
  "$(cmp -s "$root/CITATION.cff" "$work/CITATION.cff"; echo $?)"

fresh
GITHUB_REF_NAME=main bash "$script" 1.19.0-beta.1 "$work/CITATION.cff" >/dev/null
check "beta version leaves CITATION.cff unchanged even on main" 0 \
  "$(cmp -s "$root/CITATION.cff" "$work/CITATION.cff"; echo $?)"

fresh
GITHUB_REF_NAME=develop bash "$script" 1.19.0 "$work/CITATION.cff" >/dev/null
check "stable version on develop leaves CITATION.cff unchanged" 0 \
  "$(cmp -s "$root/CITATION.cff" "$work/CITATION.cff"; echo $?)"

fresh
mv "$work/CITATION.cff" "$work/saved.cff"
status=0; GITHUB_REF_NAME=develop bash "$script" 1.19.0-beta.2 "$work/CITATION.cff" >/dev/null 2>&1 || status=$?
check "beta without CITATION.cff does not fail" 0 "$status"
mv "$work/saved.cff" "$work/CITATION.cff"

# --- failures on a stable release -------------------------------------------

fresh
grep -vE '^date-released:' "$root/CITATION.cff" >"$work/CITATION.cff"
cp "$work/CITATION.cff" "$work/before.cff"
status=0; GITHUB_REF_NAME=main bash "$script" 1.19.0 "$work/CITATION.cff" >/dev/null 2>&1 || status=$?
check "stable without date-released fails" 1 "$status"
check "stable without date-released leaves the file unchanged" 0 \
  "$(cmp -s "$work/before.cff" "$work/CITATION.cff"; echo $?)"

status=0; GITHUB_REF_NAME=main bash "$script" 1.19.0 "$work/missing.cff" >/dev/null 2>&1 || status=$?
check "stable without CITATION.cff fails" 1 "$status"

fresh
status=0; GITHUB_REF_NAME=main bash "$script" latest "$work/CITATION.cff" >/dev/null 2>&1 || status=$?
check "a version that is not semantic fails" 1 "$status"

status=0; bash "$script" >/dev/null 2>&1 || status=$?
check "missing version argument fails" 1 "$status"

# --- @semantic-release/git commits the file ---------------------------------

check "releaserc git assets include CITATION.cff" 1 \
  "$(node -e '
    const c = JSON.parse(require("fs").readFileSync(process.argv[1], "utf8"));
    const git = c.plugins.find((p) => Array.isArray(p) && p[0] === "@semantic-release/git");
    console.log(git && git[1].assets.includes("CITATION.cff") ? 1 : 0);
  ' "$root/.releaserc.json")"

if [[ "$failures" -ne 0 ]]; then
  echo "$failures CITATION.cff update check(s) failed" >&2
  exit 1
fi

echo "all CITATION.cff update checks passed"
