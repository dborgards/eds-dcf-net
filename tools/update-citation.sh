#!/usr/bin/env bash
# Set version and date-released in CITATION.cff for a stable release.
#
#   update-citation.sh <version> [CITATION.cff]
#
# Called from tools/semantic-release-prepare.sh. Only stable releases update the
# file: a version with a prerelease suffix (1.19.0-beta.1) is skipped, and so is
# a release prepared on a branch other than main. The skip is decided before the
# file is looked at, so a beta never touches it.
#
# The version is written the way the file already spells it, with the leading
# "v" of the release tag (v1.18.0). date-released is today's date in UTC
# (YYYY-MM-DD). Only the two top-level keys change. A stable release fails if
# either key is missing or appears more than once: a citation that silently
# keeps an old version would be worse than a stopped release.
set -euo pipefail
export LC_ALL=C

version="${1:-}"
file="${2:-CITATION.cff}"
if [[ -z "$version" ]]; then
  echo "Usage: $0 <version> [CITATION.cff]" >&2
  exit 1
fi

branch_name="${GITHUB_REF_NAME:-}"
if [[ -z "$branch_name" ]]; then
  branch_name="$(git rev-parse --abbrev-ref HEAD 2>/dev/null || true)"
fi

if [[ "$version" == *-* ]]; then
  echo "update-citation: $version is a prerelease; CITATION.cff is left unchanged."
  exit 0
fi
if [[ -n "$branch_name" && "$branch_name" != "main" ]]; then
  echo "update-citation: release prepared on '$branch_name', not main; CITATION.cff is left unchanged."
  exit 0
fi

if [[ ! "$version" =~ ^v?[0-9]+\.[0-9]+\.[0-9]+(\+[0-9A-Za-z.-]+)?$ ]]; then
  echo "update-citation: '$version' is not a stable semantic version." >&2
  exit 1
fi
version="v${version#v}"

if [[ ! -f "$file" ]]; then
  echo "update-citation: $file does not exist." >&2
  exit 1
fi

for key in version date-released; do
  count="$(grep -cE "^$key[[:space:]]*:" "$file" || true)"
  if [[ "$count" -ne 1 ]]; then
    echo "update-citation: $file must have exactly one top-level '$key' field, found $count." >&2
    exit 1
  fi
done

today="$(date -u +%Y-%m-%d)"
tmp_file="$(mktemp)"
awk -v version="$version" -v today="$today" '
  /^version[[:space:]]*:/ { print "version: " version; next }
  /^date-released[[:space:]]*:/ { print "date-released: " today; next }
  { print }
' "$file" > "$tmp_file"
mv "$tmp_file" "$file"
echo "update-citation: $file now says version $version, released $today."
