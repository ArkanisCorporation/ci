# Composite actions

Shared step bundles used by reusable workflows.

Create `action.yml` in each subdirectory only when implementation starts.
Keep each action narrow; prefer more small actions over one flag-heavy action.

## Available actions

| Action | Purpose | Main side effect |
|---|---|---|
| `dotnet-coverage-report` | Generates ReportGenerator coverage output and optional PR comments. | Writes coverage report files and may update one PR comment. |
| `dotnet-generated-code-diff` | Runs generated-code commands and verifies generated paths stay unchanged. | May modify workspace files before failing on diff. |
| `dotnet-jetbrains-cleanupcode` | Runs JetBrains ReSharper CleanupCode and verifies that it produces no Git diff. | May modify workspace files before failing on diff. |
| `dotnet-pack-nuget` | Restores, optionally stamps, and packs one NuGet project. | Writes packages, package-list.txt, metadata, and an artifact manifest under `artifacts/`. |
| `dotnet-publish-nuget` | Pushes existing NuGet package files with a caller-provided API key. | Calls `dotnet nuget push` for each matched `.nupkg`. |
| `dotnet-setversion` | Installs `dotnet-setversion` and applies a bare SemVer value to .NET project files. | Modifies matched `.csproj` files. |
| `helm-release-guard` | Records a Helm release before a deployment, then verifies it or rolls it back and reports the outcome. | May run `helm rollback`, create and delete one schema rollback or schema confirm Job, scale the release's Deployments in exclusive mode, and writes the deploy report and diagnostics. |
| `release-backpropagation` | Creates, approves, and optionally auto-merges release backpropagation PRs. | May create PRs, approve them, and enable auto-merge. |
| `setup-dotnet` | Sets up .NET SDK, NuGet cache, optional local tools, and optional restore. | Writes `NUGET_PACKAGES` and restores cache/tools/dependencies. |
| `setup-nuget-auth` | Prepares, applies, or cleans up private NuGet restore credentials. | Writes masked NuGet env credentials or a temporary BuildKit secret config. |
| `setup-node` | Sets up Node.js, package-manager tooling, cache, and optional install. | Writes Corepack state, cache metadata, and optional install logs. |

## dotnet-coverage-report

Use `dotnet-coverage-report` after `dotnet test --collect:"XPlat Code Coverage"`.
The action installs `dotnet-reportgenerator-globaltool`, generates reports, appends `SummaryGithub.md` to the step summary, and optionally updates one pull request comment.

Preconditions:

- The runner has Bash and .NET 10 SDK.
- ReportGenerator is installed without .NET tool roll-forward, so the action tooling runtime must support the selected ReportGenerator tool version.
- Coverage files exist at the `reports` glob unless `fail-if-no-reports` is false.

Requirements:

| Requirement | Permission | Mode |
|---|---|---|
| GitHub CLI, `GH_TOKEN`, and `pr-number` for pull request comments. | `pull-requests: write` | `comment-on-pr` |
| Coverage files at the `reports` glob. | none | report generation |

Side effects:

- Installs ReportGenerator under `$RUNNER_TEMP/arkanis-reportgenerator`.
- Writes report files under `targetdir`.
- May create or update one pull request comment when `comment-on-pr` is true.

Example:

```yaml
steps:
  - name: Generate coverage report
    uses: ArkanisCorporation/ci/.github/actions/dotnet-coverage-report@v1
    env:
      GH_TOKEN: ${{ github.token }}
    with:
      reports: artifacts/test-results/**/coverage.cobertura.xml
      targetdir: artifacts/coverage/report
      comment-on-pr: true
      pr-number: ${{ github.event.number }}
```

## dotnet-generated-code-diff

Use `dotnet-generated-code-diff` when a repository commits generated .NET source and CI must fail if generator output is stale.
The action runs newline-delimited commands, then checks generated paths for tracked diffs and untracked files.
CitizenId uses this shape for Wolverine generated handlers.

Preconditions:

- The runner has Bash, Git, and .NET 10 SDK.
- The repository has already been checked out.
- Required restore or build steps have already run unless commands perform them.
- Generated paths are repository-relative paths.

Side effects:

- Runs commands that may modify workspace files.
- Writes command logs, changed-file lists, diff stats, and diff previews under `artifacts/generated-code`.
- Ignores `bin/` and `obj/` Git pathspecs unless GitHub Actions debug logging sets `runner.debug`.
- Writes a short generated-code summary to `$GITHUB_STEP_SUMMARY`.

Example:

```yaml
steps:
  - name: Verify generated handlers
    uses: ArkanisCorporation/ci/.github/actions/dotnet-generated-code-diff@v1
    with:
      commands: |
        dotnet run --project src/App.Web/App.Web.csproj --no-build -- codegen write
      generated-paths: |
        src/App.Web/Internal/Generated
```

## dotnet-jetbrains-cleanupcode

Use `dotnet-jetbrains-cleanupcode` when a .NET repository treats JetBrains CleanupCode as a formatting gate.
The default command mirrors CitizenId CI: `dotnet jb cleanupcode <solution> --profile="Built-in: Reformat & Apply Syntax Style" --exclude="**/*.razor;**/*.svg;**/*.md" --no-updates`.
The action fails when CleanupCode creates a Git diff.

Preconditions:

- The runner has Bash, Git, and .NET 10 SDK.
- The repository has already been checked out.
- By default, `.config/dotnet-tools.json` contains `JetBrains.ReSharper.GlobalTools`.
- Set `install-tool: true` when the caller wants this action to install JetBrains tools instead of using local tools.
  An empty `tool-version` installs the version pinned in `run-cleanupcode.cs`, which Renovate keeps current.

Side effects:

- Runs the action implementation as a .NET file script with `CliWrap`.
- Runs `dotnet tool restore` by default.
- Installs the tool without `--allow-roll-forward`, so the package's own `rollForward: LatestMajor` picks the runtime.
  The flag downgrades it to `Major`. Combined with JetBrains' four-part framework version (`10.0.0.0`), the host then started the net10.0 tool on an installed 8.0 runtime and it aborted (ARK-745).
- Runs CleanupCode, which can modify workspace files.
- Fails with the tool's exit code and skips the Git diff check when `jb cleanupcode` exits non-zero.
  A crashed run is reported as a tool failure, never as "no Git diff".
- Writes logs, changed-file lists, diff stats, and diff previews under `artifacts/jetbrains-cleanupcode`.
- Writes changed files and the applied diff preview to the log and `$GITHUB_STEP_SUMMARY`.

Example:

```yaml
steps:
  - name: Checkout
    uses: actions/checkout@v7

  - name: Verify JetBrains CleanupCode
    uses: ArkanisCorporation/ci/.github/actions/dotnet-jetbrains-cleanupcode@v1
    with:
      solution: CitizenId.slnx
      profile: "Built-in: Reformat & Apply Syntax Style"
      exclude: "**/*.razor;**/*.svg;**/*.md"
```

## dotnet-pack-nuget

Use `dotnet-pack-nuget` in caller-owned workflows that need reusable NuGet packaging without moving OIDC token ownership into a reusable workflow.
The action restores the project, optionally stamps `.csproj` versions with `dotnet-setversion`, packs `.nupkg` and `.snupkg` files, and writes an artifact manifest.
When `nuget-auth-json` is set, it configures private NuGet restore credentials before `dotnet restore` and clears them afterward.

Preconditions:

- The runner has Bash.
- The repository has already been checked out.
- The project supports `dotnet restore --locked-mode` and `dotnet pack`.
- Network access to NuGet is available for restore and optional `dotnet-setversion` install.
- With `dotnet-setversion: true`, a .NET 10.0 SDK is set up next to the caller's SDK as the tool runtime.

Side effects:

- Installs the requested .NET SDK through `actions/setup-dotnet`.
- Optionally uses `runs-on/cache` for NuGet packages; skipped when the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Optionally writes masked private NuGet credentials to `GITHUB_ENV` during restore.
- Optionally modifies matched `.csproj` files before packing.
- Writes package files under `package-directory`, defaulting to `artifacts/nuget`.

Example:

```yaml
steps:
  - name: Checkout
    uses: actions/checkout@v7

  - name: Pack NuGet package
    uses: ArkanisCorporation/ci/.github/actions/dotnet-pack-nuget@v1
    with:
      project: src/Library/Library.csproj
      version: ${{ needs.release.outputs.new-version }}
      dotnet-setversion-working-directory: src/Library
```

## setup-nuget-auth

Use `setup-nuget-auth` when a workflow needs to restore from private NuGet feeds.
Host restore uses `NuGetPackageSourceCredentials_{name}` environment variables.
Dockerfile restore uses a temporary `NuGet.Config` passed to Docker Buildx as a BuildKit secret file.
The action supports literal values, `op://` 1Password references, `github://actor`, and `github://token` inside `NUGET_AUTH_JSON`.
The surrounding workflow is responsible for running `1password/load-secrets-action@v4` between `phase: prepare` and `phase: apply` when `op-required` is true.

Preconditions:

- The runner has Bash and .NET 10 SDK.
- `nuget-auth-json` is a version 1 JSON document with one or more `sources`.
- Source names match committed `NuGet.Config` package source keys.
- `GITHUB_TOKEN_FOR_NUGET_AUTH` is set when any field uses `github://token`.
- `OP_SERVICE_ACCOUNT_TOKEN` is set in the workflow when any field starts with `op://`.

Side effects:

- Masks resolved passwords and complete NuGet credential strings.
- Writes `NuGetPackageSourceCredentials_*` values to `GITHUB_ENV` in `credential-mode: env`.
- Writes a temporary `NuGet.Config` under `RUNNER_TEMP` in `credential-mode: docker-config`.
- Writes temporary 1Password env and map files under `RUNNER_TEMP` during `phase: prepare`.
- Deletes generated files and clears generated environment variables during `phase: cleanup`.

Example:

```yaml
steps:
  - name: Prepare NuGet auth references
    id: nuget-auth-prepare
    uses: ArkanisCorporation/ci/.github/actions/setup-nuget-auth@v1
    env:
      GITHUB_TOKEN_FOR_NUGET_AUTH: ${{ github.token }}
    with:
      nuget-auth-json: ${{ secrets.NUGET_AUTH_JSON }}
      phase: prepare
      op-env-file: ${{ runner.temp }}/nuget-auth/op.env
      op-map-file: ${{ runner.temp }}/nuget-auth/op-map.json

  - name: Load NuGet auth values from 1Password
    if: steps.nuget-auth-prepare.outputs.op-required == 'true'
    uses: 1password/load-secrets-action@v4
    with:
      export-env: true
    env:
      OP_SERVICE_ACCOUNT_TOKEN: ${{ secrets.OP_SERVICE_ACCOUNT_TOKEN }}
      OP_ENV_FILE: ${{ steps.nuget-auth-prepare.outputs.op-env-file }}

  - name: Apply NuGet auth credentials
    uses: ArkanisCorporation/ci/.github/actions/setup-nuget-auth@v1
    env:
      GITHUB_TOKEN_FOR_NUGET_AUTH: ${{ github.token }}
    with:
      nuget-auth-json: ${{ secrets.NUGET_AUTH_JSON }}
      phase: apply
      credential-mode: env
      op-map-file: ${{ steps.nuget-auth-prepare.outputs.op-map-file }}
```

## dotnet-publish-nuget

Use `dotnet-publish-nuget` after a caller-owned authentication step has produced a NuGet API key.
For Trusted Publishing, run the OIDC login in the same protected caller job immediately before this action.

Preconditions:

- The runner has Bash and `dotnet`.
- Package files already exist under `package-directory`.
- `api-key` is passed from a secret or a same-job OIDC login output.

Side effects:

- Masks `api-key`.
- Runs `dotnet nuget push` for every matched package file.
- Writes only a non-secret publish count as an output.

Example:

```yaml
steps:
  - name: NuGet login
    id: nuget-login
    uses: NuGet/login@v1
    with:
      user: arkanis

  - name: Publish NuGet package
    uses: ArkanisCorporation/ci/.github/actions/dotnet-publish-nuget@v1
    with:
      api-key: ${{ steps.nuget-login.outputs.NUGET_API_KEY }}
      package-directory: artifacts/nuget
      skip-duplicate: "true"
```

## release-backpropagation

Use `release-backpropagation` from trusted release jobs that need to merge a release branch back into the default branch.
The action creates a pull request or reuses an existing one from the release branch.
When the release branch has no commits the default branch lacks, it creates nothing, skips approval and auto-merge, leaves `pr-url` and `pr-number` empty, and succeeds.
It needs `GITHUB_REPOSITORY`, which GitHub Actions sets, to ask the compare API.
It can approve the PR with `PR_AUTOMATION_PAT` and enable auto-merge with `GH_TOKEN`.

Preconditions:

- The runner has GitHub CLI and .NET 10 SDK.
- `GH_TOKEN` can create PRs and enable auto-merge.
- `PR_AUTOMATION_PAT` can approve the PR when `approve` is true.

Side effects:

- May create a pull request.
- May approve a pull request with the automation token.
- May enable auto-merge.

Example:

```yaml
steps:
  - name: Backpropagate release branch
    uses: ArkanisCorporation/ci/.github/actions/release-backpropagation@v1
    env:
      GH_TOKEN: ${{ github.token }}
      PR_AUTOMATION_PAT: ${{ secrets.PR_AUTOMATION_PAT }}
    with:
      new-version: 1.2.3
      release-ref-name: release/stable
      default-branch: main
```

## dotnet-setversion

Use `dotnet-setversion` before packaging or container publishing when runtime assemblies must reflect the semantic-release version.
Pass `version` without a leading `v`.
Use Docker or Kubernetes tags through separate workflow inputs such as `version-tag`.

Preconditions:

- The runner has Bash.
- The runner can install the requested .NET SDK through `actions/setup-dotnet`.
- Network access to NuGet is available for `dotnet tool install dotnet-setversion`.
- `working-directory` or `project` points at the caller repository checkout.

Side effects:

- Sets up a .NET 10.0 SDK next to the caller's SDK as the `dotnet-setversion` tool runtime, so stamping keeps working when the caller moves to a newer .NET major.
  Any 10.0 patch satisfies it, and setup-dotnet skips the download when that version is already installed.
- Installs `dotnet-setversion` under `$RUNNER_TEMP/arkanis-dotnet-setversion`, without `--allow-roll-forward`.
- Modifies matched `.csproj` files in the workspace.
- Writes a short stamp summary to `$GITHUB_STEP_SUMMARY`.

Example:

```yaml
steps:
  - name: Checkout
    uses: actions/checkout@v7

  - name: Stamp project version
    uses: ArkanisCorporation/ci/.github/actions/dotnet-setversion@v1
    with:
      version: 1.2.3
      working-directory: .
      recursive: true
```

## helm-release-guard

Use `helm-release-guard` around a deployment that runs `helm upgrade` without a rollback of its own.
`wf-deploy-k8s-aspire.yml` uses it around `aspire deploy`, whose Helm arguments are hardcoded.
Call it twice in one job: `phase: capture` before the deployment, `phase: finalize` after it with `always()`.
Behavior, outcomes, and the consumer contract are in [docs/deployments.md](../../docs/deployments.md#rollback).

Preconditions:

- The runner has Bash on Linux or macOS, the .NET 10 SDK, `helm`, and `kubectl`.
- The kube context reaches the cluster and may roll the release back and create Jobs in the namespace.
- The deployment step has an `id`, no `continue-on-error`, and passes its `outcome` to the finalize phase.

Side effects:

- Capture, on a runner that is a Kubernetes pod: labels that pod `arkanis.dev/deploy-in-progress=true` through its own service account, and fails before anything is deployed when its node is cordoned ([runner contract](../../docs/runner-contract.md#node-drains)).
- Capture: may run `helm rollback` to recover a release stuck in a `pending-*` state, and fails when the release cannot be read.
- Capture with `exclusive: "true"`: records and then scales every Deployment of the release to 0, waits until their pods are gone, and outputs `exclusive=true`. When that fails it restores the replica counts and fails; the finalize phase then reports `failed-exclusive-stop`. Export `ARKANIS_DEPLOY_EXCLUSIVE=true` into the deployment step only when `steps.<capture>.outputs.exclusive == 'true'`. StatefulSets are not stopped.
- Finalize after an exclusive capture: on success puts back a Deployment the chart left at 0; on failure stops the failed release, runs the schema Job, rolls back, restores the recorded replica counts, and verifies. Outputs `downtime-started-at` and `downtime-ended-at`; the summary states the window.
- Finalize: on a failed deployment may run `helm rollback`, and creates, awaits, and deletes one Job rendered from the failed release's schema rollback CronJob. The CronJob may be a Helm `pre-install,pre-upgrade` hook (recommended) or an ordinary chart resource. Every container of the Job receives `ARKANIS_DEPLOY_STARTED_AT`, the RFC 3339 UTC instant the capture phase ran; the hook must leave schema changes recorded before it alone.
- Finalize after a verified deployment, and only then: when `schema-confirm-cronjob` names an existing CronJob, lists Deployments, StatefulSets, DaemonSets, ReplicaSets, CronJobs, Jobs, and Pods in the namespace, and when no object still carries an older release's images (terminating pods and ReplicaSets draining to 0 are re-checked for at most `min(rollout-timeout, 3m)`), creates, awaits (the rest of `rollout-timeout`, at most 10 minutes), and deletes one Job rendered from it, without `ARKANIS_DEPLOY_STARTED_AT`. A trace or an impossible check sets `schema-confirm=blocked` with warnings and stays green; a failed or timed-out Job sets `failed` or `timed-out` and exits non-zero while the outcome stays `deployed`.
- Writes `release-state.json`, `deploy-report.json`, `deploy-report.md`, and `diagnostics/` under `report-directory`.
- Exits non-zero for every outcome except `deployed` and `not-attempted`, and for `deployed` with a failed or timed-out schema confirm.
- Reads no Secret, no release values, and no release manifest. Pod environment values are redacted from `describe` output.

`helm-timeout-shim.sh` ships with the action.
Copy it to a directory as `helm`, put that directory first on `PATH` for the deployment step only, and set `ARKANIS_REAL_HELM`, `ARKANIS_HELM_UPGRADE_TIMEOUT`, and `ARKANIS_HELM_SHIM_RECORD`.
It appends `--timeout` to `helm upgrade`, plus `--force-conflicts` when the release is applied server-side so the chart wins over manual cluster edits, and records the release the deployment really targets, which the finalize phase reads through `shim-record-path`.

Example:

```yaml
steps:
  - name: Record release state
    id: release-state
    uses: ArkanisCorporation/ci/.github/actions/helm-release-guard@v1
    with:
      phase: capture
      namespace: example-production
      aspire-environment: Kubernetes-Production

  - name: Deploy
    id: deploy
    run: ./deploy.sh

  - name: Verify or roll back release
    if: ${{ always() && steps.release-state.outcome != 'skipped' }}
    uses: ArkanisCorporation/ci/.github/actions/helm-release-guard@v1
    with:
      phase: finalize
      deploy-outcome: ${{ steps.deploy.outcome }}
      namespace: example-production
      aspire-environment: Kubernetes-Production
```
