#!/usr/bin/env bash
# Pin the checkout/build order that keeps the PR head's MSBuild configuration
# out of ApiCompat's base build.
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)

python3 - "$root" <<'PY'
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

root = Path(sys.argv[1])
workflow = (root / ".github/workflows/build.yml").read_text()
job = workflow.rsplit("\n  apicompat:\n", 1)[-1].split("\n  relay-release-status:", 1)[0]
steps = job.split("\n    - name: ")

expected = [
    ("Checkout PR base branch", "path: base-branch",
     "ref: ${{ github.event.pull_request.base.sha }}"),
    ("Move PR base checkout out of the workspace",
     'run: mv base-branch "${{ runner.temp }}/base-branch"'),
    ("Setup .NET (PR base branch)",
     "global-json-file: ${{ runner.temp }}/base-branch/global.json"),
    ("Build library (PR base branch)",
     "working-directory: ${{ runner.temp }}/base-branch"),
]
previous = -1
for name, *settings in expected:
    matches = [(index, step.splitlines()) for index, step in enumerate(steps)
               if step.split("\n", 1)[0] == name]
    if len(matches) != 1:
        sys.exit(f"FAIL: ApiCompat must have exactly one '{name}' step")
    index, lines = matches[0]
    if index <= previous or not set(settings).issubset(line.strip() for line in lines):
        sys.exit(f"FAIL: ApiCompat step '{name}' is out of order or missing {settings}")
    previous = index

# Test-level Directory.Build.props shadows the root unless it imports it.
props = ET.parse(root / "tests/Directory.Build.props").getroot()
expected_import = "$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))"
first = props[0] if len(props) else None
if first is None or first.tag != "Import" or first.attrib != {"Project": expected_import}:
    sys.exit("FAIL: tests/Directory.Build.props must import the root before overriding properties")

print("ok: ApiCompat workspace isolation and root props inheritance")
PY
