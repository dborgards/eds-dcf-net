#!/usr/bin/env bash
#
# Generates docs/api/ — the website's API reference — from the XML documentation comments of the
# shipping package, using DefaultDocumentation (.config/dotnet-tools.json). Run it before mkdocs;
# .github/workflows/docs.yml does exactly that.
#
#   eng/build-api-docs.sh              # build the package, then generate
#   eng/build-api-docs.sh --no-build   # reuse an existing Release build
#
# The output is not checked in (see .gitignore): it is derived from src/, and a copy in git could
# only ever be out of date. eng/DefaultDocumentation.json holds the generator settings; every path
# is passed here as an absolute path, because DefaultDocumentation resolves relative paths in that
# file against the file's own directory rather than the working directory.
#
# eng/api-docs-postprocess.py renames the generated pages and writes the overview and the
# SUMMARY.md that mkdocs-literate-nav turns into the API tab.

set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

packages=(
  EdsDcfNet
)

# The documentation is generated from the modern target; netstandard2.0 offers the same API.
tfm="net10.0"
config="$repo_root/eng/DefaultDocumentation.json"
api_dir="$repo_root/docs/api"
python="${PYTHON:-python3}"

no_build=0
for arg in "$@"; do
  case "$arg" in
    --no-build) no_build=1 ;;
    *) echo "usage: $0 [--no-build]" >&2; exit 2 ;;
  esac
done

echo "==> restoring dotnet tools"
dotnet tool restore

if [ "$no_build" -eq 0 ]; then
  for package in "${packages[@]}"; do
    echo "==> restoring $package"
    dotnet restore "src/$package/$package.csproj" --locked-mode
    echo "==> building $package (Release, $tfm)"
    dotnet build "src/$package/$package.csproj" -c Release -f "$tfm" --no-restore --nologo -v minimal
  done
fi

echo "==> writing docs/api"
rm -rf "$api_dir"
mkdir -p "$api_dir"
for package in "${packages[@]}"; do
  assembly="$repo_root/src/$package/bin/Release/$tfm/$package.dll"
  if [ ! -f "$assembly" ]; then
    echo "$assembly is missing — run without --no-build." >&2
    exit 1
  fi
  dotnet defaultdocumentation \
    --ConfigurationFilePath "$config" \
    --AssemblyFilePath "$assembly" \
    --ProjectDirectoryPath "$repo_root/src/$package" \
    --OutputDirectoryPath "$api_dir/$package" \
    --LogLevel Warning
done

"$python" eng/api-docs-postprocess.py "$api_dir" "${packages[@]}"
