# Contributing

Thank you for your interest in contributing to EdsDcfNet!

---

## Branching Model

The [contribution guide](https://github.com/dborgards/eds-dcf-net/blob/main/CONTRIBUTING.md#branching-model) describes a **`develop` → `main`** integration flow. Maintainers start releases separately.

```
feat/my-feature ──┐
fix/some-bug    ──┤──► develop ──► main
refactor/xyz    ──┘
```

| Branch | Role |
|--------|------|
| `main` | Source for stable releases. It can contain changes newer than the latest NuGet package. |
| `develop` | Integration branch and source for beta releases. |
| `feat/*`, `fix/*`, `refactor/*` | Short-lived work branches, always branched from `develop`. |

---

## How to Contribute

### 1. Fork and Clone

```bash
git clone https://github.com/dborgards/eds-dcf-net.git
cd eds-dcf-net
```

### 2. Create a Branch from `develop`

Check for `origin/develop` with `git branch --remotes --list origin/develop` after cloning. The branch, PR and changed-lines coverage instructions assume that `develop` is available. If it is absent, you can still [build and test](#building-from-source) the checked-out `main` branch.

```bash
git checkout develop
git pull origin develop
git checkout -b fix/my-fix
```

### 3. Make Your Changes

- Follow the coding conventions of the existing codebase
- All public API methods should be covered by tests
- Use `CultureInfo.InvariantCulture` for all numeric/date parsing and formatting

### 4. Run Tests Locally

```bash
dotnet test --configuration Release -f net10.0
```

All tests must pass before opening a PR. The checker tests target `net10.0`. The library tests also target `net48` to exercise the `netstandard2.0` asset on Windows with .NET Framework 4.8. On Windows, omit `-f net10.0` to run both targets.

### 5. Open a Pull Request

Open a PR targeting **`develop`**. For feature, fix and chore PRs, use squash or rebase. Write the squash message as a Conventional Commit. The release PR `develop` → `main` uses a regular merge commit. Complete the repository's [public API compatibility checklist](https://github.com/dborgards/eds-dcf-net/blob/main/CONTRIBUTING.md#public-api-compatibility-checklist) when changing public surface area.

The [build workflow](https://github.com/dborgards/eds-dcf-net/blob/main/.github/workflows/build.yml) runs for PRs into `develop` or `main`, pushes to either branch and manual runs. To build a feature branch, open a draft PR or start the workflow manually. Documentation-only PRs into `develop` and documentation-only pushes to `develop` skip restore, build, tests, coverage and API compatibility checks while reporting the required statuses. For pull requests from forks, `coverage/threshold` is posted by the Coverage Status Relay workflow after the build finishes. PRs into `main` run the full checks.

---

## Commit Convention

This project uses [Conventional Commits](https://www.conventionalcommits.org/). The `semantic-release` tool derives the next version number automatically from commit types.

```
<type>(<optional scope>): <description>
```

### Commit Types

| Type | Version Bump | When to Use |
|------|-------------|-------------|
| `feat` | minor | New user-visible feature |
| `fix` | patch | Bug fix |
| `perf` | patch | Performance improvement |
| `revert` | patch | Reverts a previous commit |
| `docs` | — | Documentation only |
| `refactor` | — | Internal restructuring, no behaviour change |
| `test` | — | Adding or fixing tests |
| `build` | — | Build scripts, dependencies |
| `ci` | — | CI/CD configuration |
| `chore` | — | Everything else |

### Breaking Changes (Major Bump)

Add a `BREAKING CHANGE` footer to the commit body:

```
feat: redesign public API

BREAKING CHANGE: CanOpenFile.Eds.ReadFile now returns a Result type instead of throwing
```

### Examples

```
feat(cpj): add support for multiple network topologies
fix(parser): handle missing [DeviceInfo] section gracefully
test: add round-trip test for modular EDS files
docs: document $NODEID formula evaluation
```

---

## Release Process

Maintainers start the [Semantic Release workflow](https://github.com/dborgards/eds-dcf-net/actions/workflows/semantic-release.yml) manually with **Run workflow**. Merging a PR alone publishes nothing. `semantic-release` determines the version from the commits since the previous release.

| Branch selected for the run | Release channel |
|---------|--------|
| `develop` | Beta pre-release on NuGet (`X.Y.Z-beta.N`) |
| `main` after merging `develop` | Stable NuGet packages and a GitHub release (`X.Y.Z`) |

The `verify` job builds, runs the tests and checks coverage with read-only permissions. Once it passes, the `release` job installs the release tooling with `npm ci --ignore-scripts` on Node.js 26.15.x, restores locked dependencies and publishes through NuGet Trusted Publishing.

Both packages, `EdsDcfNet` and `EdsDcfNet.Checker`, receive the same version at pack time. The checker bundles the matching library assembly. Ordinary builds use `VersionPrefix` `0.0.0` from `Directory.Build.props`. Keep versions out of both project files so package lock files stay stable between releases.

The generated release commit updates only `CHANGELOG.md` and uses `chore(release): <version>` without generated notes or skip directives. Put user-visible changes in Conventional Commit subjects and breaking changes in a `BREAKING CHANGE:` footer. After the stable release workflow completes successfully, merge `main` back into `develop` with a regular merge commit. See the [release process](https://github.com/dborgards/eds-dcf-net/blob/main/CONTRIBUTING.md#release-process).

---

## Coding Guidelines

### Culture Independence

Always use `CultureInfo.InvariantCulture` for numeric and date operations:

```csharp
using System.Globalization;

string value = "125";

// Correct
int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result);
result.ToString(CultureInfo.InvariantCulture);

// Wrong — depends on system locale
int.TryParse(value, out var localResult);
localResult.ToString();
```

### Zero Dependencies

Do not add external NuGet package dependencies to `EdsDcfNet`. The library must remain dependency-free. Utility code should be implemented directly.

### Round-Trip Fidelity

When adding support for new EDS/DCF sections:
1. Map known fields to typed model properties
2. Keep unknown keys in the section object's `RemainingEntries`, or `SectionRemainingEntries` for known sections without their own model object
3. Keep whole unparsed sections in `AdditionalSections` and preserve their ordering/placement
4. For XDD/XDC, retain unmodeled XML and test schema-shaped output; typed profile views edit this retained content

### Test Coverage

- Every new parser feature needs a positive and a negative test case
- Use `Eds.ReadString` / `Dcf.ReadString` for in-memory test fixtures
- Aim for round-trip tests: read → modify → write → read back → assert

---

## Coverage checks

The repository requires 95% total line coverage through `tools/enforce-coverage-threshold.sh`. For added source lines, generate a fresh Cobertura report and use the shared diff gate:

```bash
git fetch origin develop
mkdir -p TestResults
results="$(mktemp -d "TestResults/changed-lines.XXXXXX")"
dotnet test tests/EdsDcfNet.Tests/EdsDcfNet.Tests.csproj \
  --configuration Release --framework net10.0 \
  --collect:"XPlat Code Coverage" --results-directory "$results"
bash tools/changed-lines-coverage.sh "$results" origin/develop
```

The changed-lines gate defaults to `src` and 95%. It includes committed, staged, and unstaged changes since the merge base and combines line hits across reports. See the [contribution guide](https://github.com/dborgards/eds-dcf-net/blob/main/CONTRIBUTING.md#changed-lines-coverage) for details.

---

## Building from Source

Build `EdsDcfNet.slnx` from the repository root with the SDK selected by [global.json](https://github.com/dborgards/eds-dcf-net/blob/main/global.json) (11.0.101 with latest patch roll-forward). Running the `net10.0` tests also requires the .NET 10 runtime.

```bash
# Check the committed dependency graph
dotnet restore --locked-mode

# Build
dotnet build --configuration Release --no-restore

# Run tests
dotnet test --configuration Release -f net10.0 --no-build

# Run examples
dotnet run --project examples/EdsDcfNet.Examples
```

[Directory.Packages.props](https://github.com/dborgards/eds-dcf-net/blob/main/Directory.Packages.props) centralizes NuGet dependency versions. The repository's `NuGet.config` selects nuget.org. For an intentional dependency change, run `dotnet restore`, review and commit the affected `packages.lock.json` files, then verify with `dotnet restore --locked-mode` as CI does.

---

## Reporting Issues

- For a [library bug](https://github.com/dborgards/eds-dcf-net/issues/new?template=bug_report.yml) or [feature request](https://github.com/dborgards/eds-dcf-net/issues/new?template=feature_request.yml), use the matching issue form.
- For an [incorrect checker finding](https://github.com/dborgards/eds-dcf-net/issues/new?template=checker_finding.yml), include the checker version, command, rule ID if available and a minimal file you can share.
- Ask usage questions in [Q&A](https://github.com/dborgards/eds-dcf-net/discussions/categories/q-a) or share a project in [Show and tell](https://github.com/dborgards/eds-dcf-net/discussions/categories/show-and-tell). See the [Code of Conduct](https://github.com/dborgards/eds-dcf-net/blob/main/CODE_OF_CONDUCT.md).
- Report security vulnerabilities privately following [SECURITY.md](https://github.com/dborgards/eds-dcf-net/blob/main/SECURITY.md).

---

## See Also

- [Architecture](architecture/overview.md)
- [API Reference](api-reference.md)
- [CONTRIBUTING.md](https://github.com/dborgards/eds-dcf-net/blob/main/CONTRIBUTING.md) in the repository
