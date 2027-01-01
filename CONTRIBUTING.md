# Contributing to EdsDcfNet

Thank you for your interest in contributing!

## Branching model

This project uses a **develop → main** integration flow.

```
feat/my-feature ──┐
fix/some-bug    ──┤──► develop ──► main
refactor/xyz    ──┘      │           │
                    beta pre-release  stable release
```

| Branch | Role |
|---|---|
| `main` | Stable, production-ready code. Every merge here triggers a stable NuGet release. |
| `develop` | Integration branch. Every merge here triggers a beta pre-release (e.g., `1.5.0-beta.1`) on NuGet. |
| `feat/*`, `fix/*`, `refactor/*`, etc. | Short-lived work branches, always branched from `develop`. |

### Merge strategy

The merge method is enforced by the repository rulesets (see
[Branch protection](#branch-protection-repository-rulesets)):

- **Feature, fix and chore PRs into `develop`** are merged with **squash** (or
  rebase); a merge commit is not allowed there. The squash commit message must
  be a valid Conventional Commit: it is the commit semantic-release analyzes for
  the beta release.
- **The release PR `develop` → `main`** is merged with a **regular merge
  commit, never squash or rebase** (the only method the `main` ruleset allows).
  Squashing would collapse the individual `feat:`/`fix:` commits into one commit
  that semantic-release does not recognize, and the stable release would be
  skipped silently.

## How to contribute

1. **Fork / clone the repository.**

2. **Create a branch from `develop`:**
   ```sh
   git checkout develop
   git pull origin develop
   git checkout -b fix/my-fix
   ```

3. **Make your changes.** Follow the commit convention below.

4. **Run tests locally:**
   ```sh
   dotnet test --configuration Release
   ```
   Tests multi-target `net10.0` and `net48`. The `net48` host exercises the
   library’s `netstandard2.0` build (distinct `#else` async/IO paths) and requires
   .NET Framework 4.8 on Windows. On macOS/Linux, run the modern host only:
   `dotnet test --configuration Release -f net10.0`.

5. **Open a PR targeting `develop`** (not `main`).

6. If your change touches public surface area on `EdsDcfNet`, complete the
   [Public API compatibility checklist](#public-api-compatibility-checklist)
   below and confirm it in the PR template.

7. Wait for CI (build + tests) to pass and for review.

### CI behaviour

- `build.yml` runs on **pull requests** into `develop` or `main`, on **pushes
  to `develop`**, and on manual `workflow_dispatch`. A push to a PR branch is
  built once, by the `pull_request` trigger; a newer push to the same PR
  cancels the run still in progress.
- A branch **without an open PR** is not built on push. Open a (draft) PR or
  start `build.yml` manually (Actions tab, "Run workflow") to get a run.
- **Documentation-only changes** (every changed file is a root `*.md`,
  under `docs/`, a `.github/*.md`, `LICENSE*`, `mkdocs.yml`, `CNAME`, a file
  under `eng/`, or `.github/workflows/docs.yml`) in a PR into `develop` or in
  a push to `develop` skip restore, build, tests, coverage and the ApiCompat
  steps. The `changes` job decides this with plain `git diff`; any other
  file, a PR into `main`, a manual run, or an unusable diff means a full run.
  The `build` job still starts and ends with success, and it posts
  `coverage/threshold` as success, so the required checks are reported and
  the PR is not blocked. There is deliberately no workflow-level
  `paths-ignore`: it would leave the required checks unreported.

### Changed-lines coverage

Use the shared Cobertura diff gate to check coverage of added source lines before
opening a PR. Fetch the base ref, generate a fresh report, and pass its results
directory to the script:

```sh
git fetch origin develop
mkdir -p TestResults
results="$(mktemp -d "TestResults/changed-lines.XXXXXX")"
dotnet test tests/EdsDcfNet.Tests/EdsDcfNet.Tests.csproj \
  --configuration Release --framework net10.0 \
  --collect:"XPlat Code Coverage" --results-directory "$results"
bash tools/changed-lines-coverage.sh "$results" origin/develop
```

The gate defaults to `src` and `COVERAGE_MIN_PERCENT=95.0`. Append paths to check
another subtree, or set the environment variable for a different local threshold.
It includes committed, staged, and unstaged changes since the merge base, merges
multiple Cobertura reports by line, and ignores deleted or non-instrumentable
lines. A changed line is covered when any report records at least one hit.

## Coding conventions

Repository-wide formatting and baseline analyzer severities are defined in
[`.editorconfig`](.editorconfig).

Analyzer/build enforcement flags (`EnableNETAnalyzers`, `TreatWarningsAsErrors`,
`AnalysisMode`) are centralized in [`Directory.Build.props`](Directory.Build.props),
while the core library project additionally pins the analyzer package version via
`Microsoft.CodeAnalysis.NetAnalyzers` in
[`src/EdsDcfNet/EdsDcfNet.csproj`](src/EdsDcfNet/EdsDcfNet.csproj).

### Analyzer policy

- .NET analyzers are enabled for `EdsDcfNet` and `EdsDcfNet.Tests`.
- `AnalysisMode` is `Recommended` for `EdsDcfNet` (core library).
- `EdsDcfNet.Tests` currently stays on SDK-default analyzer mode to avoid
  forcing a full test-naming cleanup in one step (for example CA1707).
- `TreatWarningsAsErrors=true` is enforced for these projects.
- Style and documentation analyzer categories are intentionally configured as
  suggestions in `.editorconfig` to avoid noisy CI failures.

### Analyzer rollout strategy

- New analyzer rules should start at `suggestion` (or project-default severity)
  and be promoted only after cleanup.
- Promote to `warning` only when findings are actionable and low-noise.
- Use dedicated cleanup PRs before enabling stricter severities that would
  break CI under warnings-as-errors.

## .NET SDK policy

- SDK resolution is pinned in [`global.json`](global.json).
- CI resolves the .NET SDK from that file and runs on `windows-latest` so
  `EdsDcfNet.Tests` can execute both `net10.0` and `net48` (the latter binds
  the `netstandard2.0` library asset).
- To update the SDK baseline, submit one PR that updates `global.json` and
  briefly notes the change in the PR description.

## Dependency update ownership

| Ecosystem | Version updates | Base branch |
|---|---|---|
| NuGet | **Renovate** ([`renovate.json`](renovate.json)) | `develop` |
| npm | **Renovate** | `develop` |
| GitHub Actions | **Renovate** | `develop` |

Dependabot **version** updates are disabled (no `.github/dependabot.yml`) so the
two bots cannot open conflicting lockfile PRs. GitHub Dependabot **security**
alerts may still open PRs when enabled in repository settings; prefer merging
those into `develop` like other dependency work.

## Boundary & regression test guide

Edge-case regressions in conversion/validation code have historically been
caught only *after* behavior changed:

- [#305](https://github.com/dborgards/eds-dcf-net/issues/305) /
  [PR #313](https://github.com/dborgards/eds-dcf-net/pull/313) — the
  `CanOpenWriteOptions.Validated` round-trip for XDD/XDC with an
  `ApplicationProcess` was not covered before validation tightened; integration
  tests were added reactively.
- [#311](https://github.com/dborgards/eds-dcf-net/issues/311) /
  [PR #320](https://github.com/dborgards/eds-dcf-net/pull/320) — the
  `ConvertToDcf` FileRevision increment wrapped `255 → 0`; the boundary
  regression test arrived with the fix instead of before it.

For any PR touching **parsers, writers, validators, or converters**, fill in
the matrix below in the PR description and add tests for every cell that
applies. Skipped dimensions should be marked `n/a` with a short reason.

### Matrix template

| Dimension | What to cover | This PR |
|---|---|---|
| Numeric boundaries | min, max, and wrap/clamp semantics of every touched numeric field (e.g. `FileRevision == 255`, Node-ID `1..127`) | |
| Round-trip fidelity | read → write → read for each affected format (EDS, DCF, CPJ, XDD, XDC) | |
| Validation modes | default write **and** `CanOpenWriteOptions.Validated` where validation differs | |
| Representative fixtures | minimal + realistic samples (e.g. `sample_device.*`, ApplicationProcess graphs) | |
| API contract assertions | reflection or source-compat tests where refactors can silently change public overload shapes or parameter names; see `FormatEntryPointParameterNameContractTests` / `Baselines/format-entry-point-parameter-names.txt` | |

Naming convention for boundary cases: suffix the scenario, e.g.
`ConvertToDcf_FileRevisionAtMaxValue_ClampsAt255` (`*_AtMaxValue`) and
`WriteFile_ValidatedRoundTrip_PreservesApplicationProcess`
(`*_ValidatedRoundTrip`).

### Example matrix (filled for the #311 `ConvertToDcf` fix)

| Dimension | What to cover | PR #320 |
|---|---|---|
| Numeric boundaries | `FileRevision` increment at max | `255` stays `255` (clamp, no wrap) — regression test at max value |
| Round-trip fidelity | EDS → DCF conversion output | conversion tests re-run on `sample_device.eds` |
| Validation modes | n/a | conversion path does not depend on write validation |
| Representative fixtures | minimal EDS with `FileRevision = 255` | added |
| API contract assertions | n/a | no public signature change |

## Writer and validation-rule contracts

### File-writer changes

Every change to `TextFileIo`, `PlatformFileSupport`, symbolic-link resolution, or
the public file-writing pipeline must update and satisfy the
[file-write contract matrix](docs/file-write-contract.md). In particular, do not
describe a `netstandard2.0` in-place fallback as atomic, and keep cancellation from
interrupting the copy after a target has been truncated. Platform skips are not
passing verification; use the documented repeatable steps when CI cannot establish
the fixture.

### Validation-rule checklist

Complete this checklist for every new or changed validation rule. The PR template
links here, and `ObjectListKeptEntriesValidationTests` plus
`CanOpenIniValidatorSectionTests` provide the reference patterns.

- [ ] **Supported model states:** test null, empty, missing, and partially populated
      stores/objects that the public model permits. A null store means no entries;
      it is not automatically a validation failure.
- [ ] **Iteration boundaries and cancellation:** pass the public cancellation token
      into every rule with a user-controlled loop. Check it at each user-controlled
      iteration boundary, not only once before validation. Add direct boundary
      coverage and a public `ValidateAsync` / `EnsureValidAsync` cancellation test.
- [ ] **Modes and opt-in compatibility:** cover default, strict, and each affected
      opt-in option. State explicitly whether `CanOpenWriteOptions.Validated`
      changes; do not silently enable a new opt-in rule for existing validated writes.
- [ ] **Downstream consumers:** identify and exercise every applicable writer,
      EDS↔DCF / INI↔XML conversion path, example, and the bundled checker. Newly
      accepted vocabulary or ranges must not make validated library output fail an
      in-repository consumer.
- [ ] **End-to-end contract:** for a representative newly accepted value, assert
      that model validation accepts it, the validated writer emits it, and the
      bundled checker reports no error for that value. Add focused checker and
      writer tests when their rules are separate implementations.

## Real-world fixture corpus

`tests/EdsDcfNet.Tests/Fixtures/Corpus/` holds **redistributable real-world**
EDS/DCF/XDD/XDC files grouped by source (`Corpus/<source>/`). The corpus guard
(`RealWorldCorpusTests`) reads every file in lenient mode, validates it against
a per-file allow-list, and asserts a structurally stable write → re-read
round-trip.

Contributing a corpus file:

1. **Licence** — only files with a redistribution-friendly licence are accepted
   (e.g. CANopenNode exports under Apache-2.0, python-canopen fixtures under
   MIT, or your own anonymised files contributed under this repository's MIT
   licence). Vendor EDS files under vendor terms must **not** be committed.
2. **Provenance** — place the file in `Corpus/<source>/` and add a `LICENSE`
   (or `LICENSE.txt`) plus a `NOTICE.md` naming origin and licence.
3. **Anonymisation** — remove customer-specific or confidential values before
   contributing; keep the file otherwise unmodified so it stays "real-world".
4. **Validation allow-list** — if the file legitimately deviates from CiA 306,
   add its known issues to `ValidationAllowList` in `RealWorldCorpusTests` with
   a comment explaining why the deviation is accepted.
5. **Diagnostics snapshots** — every corpus file carries a
   `<file>.diagnostics.json` snapshot of the `ParseDiagnostic` list emitted by
   the lenient read (#525 phase 2, `CorpusDiagnosticsSnapshotTests`). A new
   corpus file fails its test until the snapshot exists. Generate or refresh
   snapshots with:

   ```
   UPDATE_CORPUS_SNAPSHOTS=1 dotnet test -f net10.0 --filter CorpusDiagnosticsSnapshotTests
   ```

   Commit the snapshot diff together with the parser or corpus change that
   caused it, and review it like any other source change — the diff is the
   visible record of a lenient-behaviour change. Snapshots whose corpus file
   was removed are flagged as orphans; delete them with the file.

   Every corpus file also carries a `<file>.model.json` snapshot of the parsed
   object model (`CorpusModelSnapshotTests`): per object and sub-object index,
   object type, data type, access type, default value and PDO mapping, plus
   `uniqueIDRef` counts for XDD/XDC. Refresh it with
   `UPDATE_CORPUS_SNAPSHOTS=1 dotnet test -f net10.0 --filter CorpusModelSnapshotTests`
   and explain every diff in the PR description. Both update commands name
   one target framework so that only one test process writes the files.

### CiA 311 schema fixtures

`tests/EdsDcfNet.Tests/Fixtures/Schemas/cia-311/` holds the normative CiA 311
v1.1.0 XML schema (Annex A) as **test fixtures**; see the `NOTICE.md` there
for origin, rights holder and the two documented changes against the delivered
files. `Cia311Schema` (test infrastructure) compiles the schema set and
validates XDD/XDC documents; `Cia311SchemaValidationTests` runs it.

- For every question about XDD/XDC structure the schema is authoritative. It
  declares `elementFormDefault="unqualified"`: globally declared elements
  belong to the CiA namespace, locally declared ones to no namespace.
- `KnownGaps` in `Cia311SchemaValidationTests` lists documents that do not
  validate yet, each with the first reported problem. A change that fixes that
  problem fails the test on purpose: update the entry to the next remaining
  problem, or move the document to `ConformantDocuments` once it validates.
- Do not edit the schema files. The specification PDFs must not be committed.

## Commit convention

This project uses [Conventional Commits](https://www.conventionalcommits.org/).
semantic-release derives the next version number automatically from commit types.

```
<type>(<optional scope>): <description>
```

| Type | Version bump | When to use |
|---|---|---|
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

**Breaking changes** (major bump) — add a footer to the commit body:
```
feat: redesign public API

BREAKING CHANGE: CanOpenFile.Eds.ReadFile now returns a Result type
```

## Public API compatibility checklist

> **Automated gate:** the `apicompat` CI job (`build.yml`, PRs into `develop`
> and `main`) compares the built assemblies against the same assemblies built
> from the PR's base branch via `Microsoft.DotNet.ApiCompat`
> (`tools/apicompat-check.sh`). A PR that removes/renames public members fails
> CI unless one of its commits carries a signal that semantic-release itself
> treats as a Major bump — a `!` after the type, the `breaking`/`major` commit
> type, or a `BREAKING CHANGE:`/`BREAKING CHANGES:` footer — in
> which case the diff is posted as a PR comment so the Major bump is a
> conscious decision. The ApiCompat intent regex only treats that footer as
> an opt-in when the keyword is followed by a colon (`BREAKING CHANGE:` /
> `BREAKING CHANGES:`). A GitHub label has no effect on semantic-release's
> version calculation and is not accepted here. Known, intentional deviations
> (e.g. `[Obsolete]`
> removals allowed by the obsoleting policy at the next Major) are suppressed in
> `src/EdsDcfNet/ApiCompatSuppressions.xml` with a comment referencing the
> approving issue/PR.
>
> `apicompat`, `npm-lockfile`, and `breaking-intent` run on every pull request
> into `develop` or `main`, including a release PR from `develop` → `main`.
> The release commit (`chore(release): <version>` in `.releaserc.json`,
> committer `semantic-release-bot`) must not contain a skip directive
> (`[skip ci]`, `[ci skip]`, `[no ci]`, `[skip actions]`, `[actions skip]`,
> or a `skip-checks` trailer). The git message is that subject only. It must
> not include generated notes (`${nextRelease.notes}`): notes can copy a skip
> directive out of a release-visible commit, and GitHub honors those strings
> anywhere in the commit message. GitHub applies those directives to the HEAD
> commit of a pull request and skips the workflow before any job `if:` runs;
> that release commit is usually the HEAD. The release push does not repeat
> the build or start a second semantic-release run: `build.yml` and
> `semantic-release.yml` skip those jobs when the pushed HEAD is that commit.
> A job skipped by `if:` reports success, so required checks still clear.
> Omitting the `message` setting restores `@semantic-release/git`'s default,
> which appends `[skip ci]`.
>
> The checklist below covers what the tool **cannot** see: behavioural
> changes, exception-contract changes, and source-level (not binary) breaks.

Use this checklist for any PR that adds, removes, renames, or reshapes public
members in `EdsDcfNet` — especially `CanOpenFile`, format entry points
(`.Eds`, `.Dcf`, `.Cpj`, `.Xdd`, `.Xdc`), and models consumed by library
callers.

Recent refactors surfaced gaps that were caught only after merge or by
downstream consumers. Each item below maps to a real incident so reviewers
know why it matters.

- [ ] **Binary ABI** — Do not remove existing public methods or overloads
  without a **major** release and an explicit `BREAKING CHANGE` note in the
  commit body or PR description. Precompiled consumers may still call
  signatures marked `[Obsolete]`; removing them causes
  `MissingMethodException` at runtime. When in doubt, keep the signature and
  mark it obsolete instead of deleting it.
  *(Incident: [#302](https://github.com/dborgards/eds-dcf-net/pull/302) —
  removed legacy `Write*` overloads broke precompiled consumers; binary-compatible
  overloads were restored.)*

- [ ] **Named arguments** — Parameter names on public methods are part of the
  **source contract**. Shared generic bases must not silently rename parameters
  that appear on derived or format-specific entry points; callers using named
  arguments will fail to compile even when overload resolution still succeeds.
  CI enforces this for `CanOpenFile.{Eds,Dcf,Cpj,Xdd,Xdc}`,
  `FormatCanOpenOperations`, and `Validate`/`EnsureValid` via
  `FormatEntryPointParameterNameContractTests` against
  `tests/EdsDcfNet.Tests/Baselines/format-entry-point-parameter-names.txt`.
  Intentional renames must update that baseline in the same PR
  (`UPDATE_PUBLIC_API_BASELINE=1 dotnet test --filter FormatEntryPointParameterNameContractTests`).
  *(Incident: [#314](https://github.com/dborgards/eds-dcf-net/pull/314) /
  [#321](https://github.com/dborgards/eds-dcf-net/pull/321) — a shared generic
  base changed parameter names on format entry points; #321 restored
  named-argument compatibility. Automated gate: [#425](https://github.com/dborgards/eds-dcf-net/issues/425).)*

- [ ] **Overload shape** — When slimming or redirecting facades, preserve or
  explicitly obsolete **every sibling overload** in the same PR — both
  default-argument and options-taking variants. Do not remove one overload
  shape while leaving its sibling in place without an `[Obsolete]` migration
  path.
  *(Incident: [#302](https://github.com/dborgards/eds-dcf-net/pull/302) —
  partial removal of `Write*` overload shapes; same facade refactor series as
  [#314](https://github.com/dborgards/eds-dcf-net/pull/314).)*

- [ ] **XML documentation / warnings-as-errors** — Public API changes must not
  introduce new CS15xx (documentation) or CS16xx (analyzer) warnings. The
  library builds with `TreatWarningsAsErrors=true`. Run
  `dotnet build --configuration Release` locally and resolve any new warnings
  on touched public members before opening the PR.
  *(Enforced by existing build policy; easy to miss during large refactors.)*

- [ ] **Thread-safety contract** — The format entry points
  (`CanOpenFile.{Eds,Dcf,Cpj,Xdd,Xdc}`) guarantee safe concurrent use: the
  operation objects are singletons holding only immutable delegates, each call
  constructs its own reader/writer, and strict-mode state is `AsyncLocal`-scoped
  (see README § Thread safety). The prohibition is therefore narrow: no mutable
  instance state on `FormatCanOpenOperations<TModel>` or the singleton
  `*CanOpenOperations` subclasses, and no mutable *static* state anywhere in
  the call path (`CanOpenModelValidator` included). Per-call instance state
  inside a reader/writer is fine — the object is created fresh for every
  operation and does not outlive the call — with one exception:
  `EdsWriter`/`DcfWriter` route object serialization through a shared
  static `Instance`, so instance state on `EdsWriter`, `DcfWriter`, or
  `IniWriterBase` is shared across concurrent calls and must stay
  immutable. Ambient state that must survive
  `await` boundaries must be `AsyncLocal`-scoped, never `[ThreadStatic]`.
  Violating this is a **behavioural breaking change** for consumers that call
  the entry points concurrently. The contract is guarded by `ThreadSafetyTests`.
  *(Guarantee established for the 1.13.0 cycle — see
  [#527](https://github.com/dborgards/eds-dcf-net/issues/527).)*

> **Note:** Full-assembly `Microsoft.CodeAnalysis.PublicApiAnalyzers` remains
> optional for broader surface tracking; the format entry-point parameter-name
> baseline above is the required named-argument gate.

## Staged deprecation playbook

Deprecating public API is a **single coordinated migration**, not a series of
independent PRs. The incident chain
[#301](https://github.com/dborgards/eds-dcf-net/pull/301) →
[#310](https://github.com/dborgards/eds-dcf-net/pull/310) →
[#318](https://github.com/dborgards/eds-dcf-net/pull/318) →
[#322](https://github.com/dborgards/eds-dcf-net/pull/322) →
[#323](https://github.com/dborgards/eds-dcf-net/pull/323) /
[#324](https://github.com/dborgards/eds-dcf-net/pull/324) shows what happens
otherwise: #301 marked only the parameterless `Write*` overloads `[Obsolete]`
while their options-taking siblings stayed non-obsolete, #310 flagged the
facade as simultaneously deprecated and expanded, #318 had to extend
`[Obsolete]` to the missed stream+options overloads, #322 fixed CS0618
warnings breaking warnings-as-errors callers, and #323/#324 migrated docs and
examples only after the API direction had settled.

Before merging any PR that marks public API `[Obsolete]` (or redirects a
facade), verify all five stages are covered — in the same PR or an explicitly
linked, already-reviewed PR series:

1. **Obsolete coverage** — enumerate *every* public entry point being
   superseded: default, options-taking, stream, and async variants. Reviewers
   should reject partial deprecation across sibling overloads
   (the #301 → #318 gap).
2. **Internal call-site migration** — migrate library, tests, and examples off
   the obsolete APIs in the same PR series, or suppress with a justification
   comment and a tracking issue. Otherwise CS0618 breaks
   `TreatWarningsAsErrors` builds (the #322 incident).
   `EdsDcfNet.Tests` does **not** suppress CS0618 project-wide; only the
   dedicated facade/compat suites listed in `.editorconfig` (see issue
   [#426](https://github.com/dborgards/eds-dcf-net/issues/426)) may call
   obsolete `CanOpenFile.*` APIs. New tests must use
   `CanOpenFile.{Eds|Dcf|Cpj|Xdd|Xdc}`.
3. **Consumer impact** — obsolete warnings are **errors** for
   warnings-as-errors consumers. Prefer advisory deprecation
   (`[Obsolete(..., error: false)]`) until a major release, unless the break
   is intentional and released as such.
4. **Docs and examples** — README, `examples/`, and XML docs move to the
   canonical replacement API in the same release cycle (avoid the trailing
   #323/#324 cleanup pattern).
5. **Release communication** — encode the deprecation where semantic-release
   reads it (commit type/body, `BREAKING CHANGE:` footer when removal happens);
   see the release process notes and #331.

### Migration PR template snippet

Paste into the PR description when deprecating public API:

```markdown
## Deprecation migration checklist
- [ ] All superseded overloads enumerated (default / options / stream / async): <list>
- [ ] Internal call sites migrated (src, tests, examples) or suppressed with tracking issue: <links>
- [ ] Warnings-as-errors consumer impact assessed (advisory vs error): <decision>
- [ ] README / examples / XML docs updated to replacement API
- [ ] Release-notes path verified (commit type / BREAKING CHANGE footer)
```

## Release process

Releases are driven by semantic-release and started by hand: **Actions → Semantic
Release → Run workflow**, on the branch to release. A merge alone publishes nothing.

- **Beta pre-release**: run the workflow on `develop` → semantic-release publishes `X.Y.Z-beta.N` to NuGet.
- **Stable release**: merge `develop` into `main` (open a PR from `develop` → `main`), then run the workflow on `main` → semantic-release publishes `X.Y.Z` to NuGet and creates a GitHub release.

Maintainers decide when to release and when to promote `develop` → `main`.

The workflow has two jobs. `verify` builds, tests and runs the coverage gate with
read-only permissions and no publishing secret. `release` needs `verify`, runs in the
`release` environment (deployment branches `main` and `develop` only, holding
`RELEASE_TOKEN`), and is the only job with `contents: write` and `id-token: write`
for NuGet Trusted Publishing. It installs the release tooling with
`npm ci --ignore-scripts` on Node.js 26.15 (the release tooling needs Node >=26.13)
and restores in locked mode before semantic-release packs.
Both jobs refuse to run on any other branch.

### Rehearsing a semantic-release major upgrade

Commit the candidate dependency and lock-file changes on the upgrade branch.
Use the Node version configured in the candidate release workflow, then run
`bash tools/semantic-release-major-upgrade.sh` from that commit.

The script copies the committed tree into a temporary repository with a local
Git remote. It checks the locked npm install and the expected release plan on
`main`, `develop`, and an ineligible branch. It also runs the production pack
commands in pack-only mode and checks both NuGet package versions and the
tracked files after a locked restore. The fixture uses no publishing credentials.

Hold the package's major updates in Renovate while validating the upgrade and
lift the hold once the rehearsal passes. If the rehearsal fails, keep the
current toolchain and update the candidate. The first manual release after
merging still exercises GitHub and NuGet integration. If it fails before
publishing, revert the upgrade and rerun with the previous toolchain. If it
leaves a tag or a package, inspect the GitHub and NuGet release state before
retrying. The manual workflow has an incomplete-release repair path
in `tools/semantic-release-run.sh`.

### Two packages, one version

Every release publishes two NuGet packages with the same version:

| Package | Project | Content |
|---|---|---|
| `EdsDcfNet` | `src/EdsDcfNet` | The library |
| `EdsDcfNet.Checker` | `src/EdsDcfNet.Checker` | The `edsdcf-check` .NET tool, bundling the `EdsDcfNet.dll` of the same build |

- Neither project file carries a version. `Directory.Build.props` sets `VersionPrefix`
  `0.0.0`, and `tools/semantic-release-publish.sh` passes the release version to both packs
  (`-p:Version`, with `--no-restore`). The release commit carries `CHANGELOG.md` only.
- `tools/semantic-release-publish.sh` packs both before it pushes anything, then pushes
  `EdsDcfNet` first and the tool second. A missing package fails the release. Both
  packages end up in `packages/` and are attached to the GitHub release.
- Do not add a `<Version>` to either project. NuGet records the version of a referenced
  project in `packages.lock.json`, so a committed version goes stale in the lock files with
  every release. `ToolPackageTests` fails when a project file sets one, or when the tool and
  library assemblies carry different versions.
- The tool has no SBOM of its own. Its only non-framework dependency is the bundled
  `EdsDcfNet` assembly, which the release SBOM (`bom.cdx.json`, `sbom.spdx.json`) already describes.
- The release repair in `tools/semantic-release-run.sh` still decides completeness by the
  `EdsDcfNet` package. Tags from before the tool existed have no tool project and publish
  the library only.

After the stable release workflow run on `main` has **completed successfully**, merge `main`
back into `develop` with a regular merge commit, not squash or rebase. This back-merge
brings the generated `CHANGELOG.md` forward and makes the stable tag
reachable from `develop`. Waiting for completion is required: an earlier back-merge can
make the develop verification inspect a stable release that is still being published.
Do not open a new feature PR from the back-merge branch; merge it directly as release
maintenance once its required checks pass.

The release commit message is exactly `chore(release): <version>`
(`.releaserc.json`). Generated notes go to `CHANGELOG.md` and the GitHub
release; they must not appear in the git commit message. Do not interpolate
`${nextRelease.notes}` there, and do not add `[skip ci]` or any other skip
directive. A notes body can copy a directive from a release-visible commit,
and GitHub honors those strings anywhere in the message. The public API
checklist above explains why: that commit is usually the HEAD of the next
`develop` → `main` pull request, and a directive would skip `apicompat`,
`npm-lockfile`, and `breaking-intent` on it.

### Communicating changes through semantic-release

Release notes and `CHANGELOG.md` are **generated** — commits are the only
channel that reaches consumers. Whether a note appears in GitHub release notes
and `CHANGELOG.md` is decided entirely by [`.releaserc.json`](.releaserc.json)
(commit analyzer + release-notes generator, both on the `conventionalcommits`
preset) and
[`tools/semantic-release-analyze-commits.sh`](tools/semantic-release-analyze-commits.sh).
NuGet packages are published on release, but generated notes are **not** wired
into package metadata (`PackageReleaseNotes` is unset during `dotnet pack`).

- **Do not hand-edit `CHANGELOG.md`.** `@semantic-release/changelog` prepends
  generated notes directly after the fixed `changelogTitle`; a manually added
  `[Unreleased]` section ends up *below* the next generated version entry and
  never reaches the generated GitHub release notes or `CHANGELOG.md`.
  *(Incident: on [PR #313](https://github.com/dborgards/eds-dcf-net/pull/313)
  a manual `[Unreleased]` breaking-change note was added to `CHANGELOG.md`;
  review caught that it would silently miss the release notes. Encode such
  notes in the commit instead.)*
- **Breaking / behavior changes** must be encoded where semantic-release reads
  them: a commit footer starting with **exactly `BREAKING CHANGE:`**. This
  triggers a **major** bump and the footer text lands in the "💥 Breaking
  Changes" section of the generated notes. The `breaking`/`major` commit types
  work too. Avoid the `BREAKING CHANGES:` alias: the commit analyzer accepts
  it for the version bump (`parserOpts.noteKeywords`), but the release-notes
  generator has no matching configuration, so the note text would be
  **silently dropped** from the generated notes. A bare `BREAKING:` footer is
  **not** recognized at all: that alternative was removed from
  `parserOpts.noteKeywords` after it matched an unrelated line of prose in a
  commit body (one that merely *talked about* these keywords) and triggered
  an unintended Major release.
- **Non-breaking behavior changes** (e.g. stricter validation behind an opt-in
  flag) must be summarized in the commit **subject** of a `feat`/`fix`/`perf`
  commit — the conventionalcommits notes writer emits the subject line only;
  plain commit-body text does not reach generated notes (only recognized
  footers like `BREAKING CHANGE:` do). Use the body for reviewer context, not
  for consumer-facing notes. PR descriptions likewise do not reach release
  notes.
- **Invisible types**: `docs`, `refactor`, `test`, `build`, `ci`, `chore`, and
  `style` never trigger a release, and several of them are hidden from the
  generated notes (see the `effect` values in `.releaserc.json`). Do not rely on
  them to communicate anything to consumers.

Quick check before merging: *"Will this note reach consumers?"* — it will only
if it is the **subject** of a commit whose type is release-visible, or the text
of a `BREAKING CHANGE:` footer.

## Branch protection (repository rulesets)

Both branches are protected by repository rulesets (verify with
`gh api repos/dborgards/eds-dcf-net/rules/branches/develop`, likewise `main`):

| Branch | Require PR | Require status checks | Restrict direct push |
|---|---|---|---|
| `main` | Yes | `build`; `codecov/patch` (Codecov app) | Yes |
| `develop` | Yes | `build`; `coverage/threshold` (GitHub Actions) | Yes |

Both rulesets require one approving review, dismiss approvals when new commits
are pushed, and require the most recent push to be approved by someone other
than its author. Repository admins can bypass through a pull request merge.

Allowed merge methods per ruleset:

| Branch | Allowed merge methods |
|---|---|
| `main` | merge commit only |
| `develop` | squash, rebase |

Both rulesets also block deletion and non-fast-forward pushes, require
the branch to be up to date before merging (strict status checks), require all
review threads to be resolved, and gate on
CodeQL results and code quality. Changes reach both branches only through PRs.

`coverage/threshold` is the commit status from the line-coverage gate in
`build.yml` (relayed onto release commits by `relay-release-status`). Pull
requests from forks cannot post the status themselves, so those runs upload
the result and `coverage-status-relay.yml` posts it after `Build and Test`
completes. It is the 95% line total from `tools/enforce-coverage-threshold.sh`, not
Codecov's
patch check. On `develop`, the ruleset must require `coverage/threshold` from
GitHub Actions. On `main`, `codecov/patch` is Codecov's own check; leave that
requirement in place.
