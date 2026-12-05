#!/usr/bin/env bash
# Exercise the committed candidate with a disposable Git remote and local packs.
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

repo="$work/repo"
mkdir "$repo"
git -C "$root" archive HEAD | tar -xf - -C "$repo"
git init -q --bare "$work/origin.git"
cd "$repo"
git init -q -b main
git config user.name "Release rehearsal"
git config user.email "release-rehearsal@example.invalid"
git config commit.gpgsign false
git config tag.gpgsign false
git add .
git commit -qm 'chore: seed release rehearsal'
git tag v1.0.0
git commit -q --allow-empty -m 'fix: exercise release version selection'
git branch develop
git branch rehearsal-topic
git remote add origin ../origin.git
git push -q origin main develop rehearsal-topic v1.0.0

# Test the Node version required by the candidate dependency tree as well as
# its lock-file consistency. npm must fail on an unsupported runtime.
node --version
npm ci --ignore-scripts --engine-strict

bash tools/apicompat-workspace.test.sh
bash tools/release-pr-gates.test.sh
bash tools/coverage-gate.test.sh
bash tools/semantic-release-run.test.sh

rehearse() {
  git switch -q "$1"
  FORCE_COLOR=0 node --input-type=module - "$1" "$2" <<'JS'
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";
import semanticRelease from "semantic-release";

const [branch, expected] = process.argv.slice(2);
const config = JSON.parse(fs.readFileSync(".releaserc.json", "utf8"));
const plugins = config.plugins.filter(
  (plugin) => (Array.isArray(plugin) ? plugin[0] : plugin) !== "@semantic-release/github",
);
const env = { ...process.env };
for (const name of ["GH_TOKEN", "GITHUB_TOKEN", "GIT_CREDENTIALS", "NUGET_API_KEY", "GITHUB_REF_NAME"]) {
  delete env[name];
}

const result = await semanticRelease({
  repositoryUrl: pathToFileURL(path.resolve("../origin.git")).href,
  plugins,
  ci: false,
  dryRun: true,
}, { env });

if (expected === "") {
  assert.equal(result, false, `${branch} must not plan a release`);
} else {
  assert.equal(result?.nextRelease?.version, expected, `${branch} planned the wrong version`);
}
JS
}

rehearse main 1.0.1
rehearse develop 1.0.1-beta.1
rehearse rehearsal-topic ''

# Use the actual release pack commands. The checker and library must agree
# on the release version, and restore and pack must leave committed files intact.
dotnet restore --locked-mode
version=1.0.1-beta.1
bash tools/semantic-release-publish.sh "$version" --pack-only
python3 - "$version" <<'PY'
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZipFile

version = sys.argv[1]
for package in ("EdsDcfNet", "EdsDcfNet.Checker"):
    with ZipFile(Path("packages", f"{package}.{version}.nupkg")) as archive:
        metadata = ET.fromstring(archive.read(f"{package}.nuspec")).find("{*}metadata")
        if (metadata.findtext("{*}id"), metadata.findtext("{*}version")) != (package, version):
            sys.exit(f"FAIL: unexpected NuGet metadata for {package}")
PY
git diff --exit-code HEAD
echo 'ok: release routing, package versions, and unchanged tracked files'
