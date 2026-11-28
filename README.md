# Arkanis CI

Shared GitHub Actions platform for Arkanis repositories.
Reusable workflows are the public API.
Composite actions are optional step bundles for same-repository workflows or explicitly checked-out platform code.

## Quick Navigation

| Area | Use when |
|---|---|
| [Platform docs](docs/README.md) | You need workflow contracts, runner rules, artifacts, caching, or security notes. |
| [Migration guides](docs/migrations/README.md) | You are moving an existing repository onto the shared workflow platform. |
| [Mock project fixtures](tests/fixtures/mock-projects/README.md) | You need runnable TypeScript or .NET test data for local workflow smoke tests. |
| [.NET library example](examples/dotnet-library/README.md) | You need a package-style .NET consumer workflow. |
| [.NET container example](examples/dotnet-webapi-container/README.md) | You need a .NET web API container publish workflow. |
| [Node pnpm example](examples/node-pnpm/README.md) | You need a Node.js pnpm verification workflow. |
| [Mixed monorepo example](examples/mixed-monorepo/README.md) | You need coordinated .NET and Node verification. |
| [Kubernetes deploy example](examples/k8s-helm-deploy/README.md) | You need a Kubernetes or Helm-oriented deployment shape. |
| [Python Poetry example](examples/python-poetry/README.md) | You need the current Python example scope and limitations. |

## Public Workflows

| Workflow | Purpose |
|---|---|
| `wf-dotnet-format.yml` | Verify optional `dotnet format` and mandatory JetBrains CleanupCode without running tests. |
| `wf-dotnet-test.yml` | Build, test, collect coverage, metadata, and diagnostics for .NET repositories. |
| `wf-setup-dotnet-generated-code.yml` | Verify generated .NET source stays committed after codegen commands. |
| `wf-node-lint.yml` | Run one Node lint script or command. |
| `wf-node-test.yml` | Run one Node test script or command. |
| `wf-node-build.yml` | Run one Node build script or command. |
| `wf-lint-github-actions.yml` | Lint caller GitHub Actions workflows with actionlint. |
| `wf-verify-release-semantic.yml` | Verify semantic-release in dry-run mode, including tag push authorization. |
| `wf-release-semantic.yml` | Publish semantic-release metadata without `@semantic-release/exec` verification or publishing scripts. |
| `wf-release-backpropagation.yml` | Create and optionally auto-merge release branch backpropagation PRs. |
| `wf-verify-publish-nuget.yml` | Pack NuGet packages without publishing or requesting NuGet credentials. |
| `wf-publish-nuget.yml` | Pack and publish NuGet packages through Trusted Publishing or API-key fallback. |
| `wf-verify-publish-container-dotnet.yml` | Stamp .NET versions and build OCI images without pushing. |
| `wf-publish-container-dotnet.yml` | Stamp .NET versions and publish OCI images through Docker Buildx. |
| `wf-verify-publish-container-generic.yml` | Build any Dockerfile without pushing; the release version reaches the build as a build arg. |
| `wf-publish-container-generic.yml` | Publish an OCI image from any Dockerfile through Docker Buildx, no language-specific stamping. |
| `wf-rust-check.yml` | Verify Rust formatting, clippy with `-D warnings`, cargo-deny, and optionally sqlx offline metadata. |
| `wf-rust-test.yml` | Run Rust tests with cargo-nextest, with Docker available for testcontainers. |
| `wf-verify-deploy-k8s-aspire.yml` | Verify Aspire Kubernetes deployment inputs without applying cluster changes. |
| `wf-deploy-k8s-aspire.yml` | Deploy an Aspire AppHost to Kubernetes; a failed deployment is rolled back and still fails the job. |
| `wf-platform-selftest.yml` | Validate this platform repository. |
| `wf-publish-docs-openviking.yml` | Mirror caller docs into OpenViking from the default branch (runs on `arkanis-runners`). |

## Runner Model

Every public workflow accepts `runs-on`.
Use it for a single runner label such as `ubuntu-latest`.

Every public workflow accepts `runs-on-json`.
Use it when a caller needs a full JSON label array such as `["self-hosted","linux","x64","arc","dotnet"]`.
When `runs-on-json` is set, it overrides `runs-on`.

Every public workflow accepts `runs-on-self-hosted`.
Set it to `true` when the effective runner selection targets self-hosted runners.
The workflows use it to gate preflight and runner-specific behavior.

## Consumer Example

```yaml
name: build

on:
  pull_request:
  push:
    branches: [main]

permissions: {}

jobs:
  dotnet-format:
    name: .NET format
    uses: ArkanisCorporation/ci/.github/workflows/wf-dotnet-format.yml@v1
    permissions:
      contents: read
      packages: read
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      enable-cache: true
      global-json-file: global.json
      solution: CitizenId.slnx

  dotnet-test:
    name: .NET test
    uses: ArkanisCorporation/ci/.github/workflows/wf-dotnet-test.yml@v1
    permissions:
      contents: read
      packages: read
      pull-requests: write
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      enable-cache: true
      global-json-file: global.json
      solution: CitizenId.slnx
      # "vstest" is the default.
      # Use "mtp" only when global.json selects Microsoft.Testing.Platform and test projects reference its coverage extension.
      test-platform: vstest
      # Optional VSTest runsettings path; empty by default.
      test-settings: ""
      # Optional aggregate process/cgroup observations; no native trace or environment dump.
      test-diagnostics: false
      coverage-pr-comment: true
      upload-test-results: false
      upload-coverage: false
```

The test step supplies the SDK's private VSTest artifacts base through `runner.temp`, including in Linux containers without `/run/user/<uid>`.
Optional `test-diagnostics` collects available Linux process/cgroup memory observations under `artifacts/test-diagnostics`; test processes receive that absolute path in `TEST_DIAGNOSTICS_DIRECTORY` for their own observations.
Detailed native VSTest traces require a separate manual diagnostic command and content review because they can serialize arguments and runsettings.
Configuration-only runsettings should disable the collector with `enabled="false"`; the workflow's coverage option then enables it explicitly, while `--settings` alone does not start collection.
Use the existing `upload-test-results: true` input to retain TRX and raw coverage alongside diagnostics; see the [.NET test workflow contract](docs/workflow-catalog.md#net-test-workflow) and [artifact controls](docs/artifacts.md).

## Private NuGet Restore

.NET workflows can authenticate to the caller owner's GitHub Packages feed with `github-packages-auth: true`.
The shared workflow reads the exact `https://nuget.pkg.github.com/<caller-owner>/index.json` source from the caller's `NuGet.Config` and binds `github.actor` and the job-scoped `github.token` to its existing source name.
No stored token or `NUGET_AUTH_JSON` secret is needed for this path.
Grant `packages: read` in every caller job in the reusable workflow chain, and grant the caller repository Actions access to the package.
GitHub Packages authentication is unavailable for fork pull requests.
Set `nuget-source-config-path` if the caller config is outside the repository root.

```yaml
jobs:
  dotnet-test:
    uses: ArkanisCorporation/ci/.github/workflows/wf-dotnet-test.yml@v1
    permissions:
      contents: read
      packages: read
      pull-requests: write
    with:
      solution: ArkanisOverlay.sln
      github-packages-auth: true
```

Container workflows also require `nuget-build-secret: true` and a Dockerfile restore step that mounts the `nuget_config` BuildKit secret.

For other private feeds, workflows still accept the optional `NUGET_AUTH_JSON` and `OP_SERVICE_ACCOUNT_TOKEN` secrets.
The caller repository should commit non-secret package sources in `NuGet.Config`.
The `name` values in `NUGET_AUTH_JSON` must match the package source keys in `NuGet.Config`.
NuGet source names with punctuation, spaces, or Unicode are supported.
For these names, host restore uses a temporary copy of the caller's `NuGet.Config` under `RUNNER_TEMP` with credentials added to it.
The temporary config is removed after restore.
Callers using `github://token` must grant `packages: read` on each reusable workflow call that restores packages.
Multiple credentials are provided by adding more entries to the `sources` array.

Literal single-feed shape:

```json
{
  "version": 1,
  "sources": [
    {
      "name": "internal",
      "source": "https://nuget.example.com/v3/index.json",
      "username": "ci",
      "password": "PRIVATE_TOKEN_STORED_IN_THE_SECRET",
      "validAuthenticationTypes": "Basic",
      "protocolVersion": "3"
    }
  ]
}
```

Explicit GitHub Packages and 1Password shape for callers not using `github-packages-auth`:

```json
{
  "version": 1,
  "sources": [
    {
      "name": "github",
      "source": "https://nuget.pkg.github.com/ArkanisCorporation/index.json",
      "username": "github://actor",
      "password": "github://token",
      "validAuthenticationTypes": "Basic",
      "protocolVersion": "3"
    },
    {
      "name": "internal",
      "source": "https://nuget.example.com/v3/index.json",
      "username": "op://ci-nuget/internal-feed/username",
      "password": "op://ci-nuget/internal-feed/token",
      "validAuthenticationTypes": "Basic",
      "protocolVersion": "3"
    }
  ]
}
```

Reusable workflow call shape:

```yaml
jobs:
  dotnet-test:
    uses: ArkanisCorporation/ci/.github/workflows/wf-dotnet-test.yml@v1
    permissions:
      contents: read
      packages: read
      pull-requests: write
    with:
      solution: CitizenId.slnx
      dotnet-version: 10.0.x
    secrets:
      NUGET_AUTH_JSON: ${{ secrets.ARKANIS_NUGET_AUTH_JSON }}
      OP_SERVICE_ACCOUNT_TOKEN: ${{ secrets.OP_SERVICE_ACCOUNT_TOKEN }}
```

Container workflows require `nuget-build-secret: true` when Dockerfile restore needs private feeds.
The Dockerfile must mount the generated BuildKit secret instead of copying a credentialed config into the image.

```dockerfile
# syntax=docker/dockerfile:1
RUN --mount=type=secret,id=nuget_config,target=/root/.nuget/NuGet/NuGet.Config \
    dotnet restore src/App/App.csproj --locked-mode
```

## Private Git Submodules

`wf-dotnet-format.yml` and `wf-dotnet-test.yml` default `checkout-submodules` to `"false"` for backward compatibility.
Set it to `"true"` for top-level submodules or `"recursive"` only when nested submodules are required.
For private submodules, pass `SUBMODULES_TOKEN` as a least-privilege GitHub App installation token or fine-grained token with `Contents: read` access to every required repository.
The workflows otherwise use `github.token`, which is only suitable when it can read all selected submodules.
Fork pull requests cannot receive `SUBMODULES_TOKEN` and fail before checkout when submodules are requested.

```yaml
jobs:
  dotnet-test:
    uses: ArkanisCorporation/ci/.github/workflows/wf-dotnet-test.yml@v1
    with:
      solution: Product.slnx
      checkout-submodules: "true"
    secrets:
      SUBMODULES_TOKEN: ${{ secrets.SUBMODULES_TOKEN }}
```

Node projects use the same runner model.

```yaml
name: build

on:
  pull_request:
  push:
    branches: [main]

permissions: {}

jobs:
  node-lint:
    name: Node lint
    uses: ArkanisCorporation/ci/.github/workflows/wf-node-lint.yml@v1
    permissions:
      contents: read
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      node-version: 24.x
      package-manager: pnpm
      package-manager-version: "10"
      working-directory: .
      enable-cache: true

  node-test:
    name: Node test
    uses: ArkanisCorporation/ci/.github/workflows/wf-node-test.yml@v1
    permissions:
      contents: read
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      node-version: 24.x
      package-manager: pnpm
      package-manager-version: "10"
      working-directory: .
      enable-cache: true

  node-build:
    name: Node build
    uses: ArkanisCorporation/ci/.github/workflows/wf-node-build.yml@v1
    permissions:
      contents: read
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      node-version: 24.x
      package-manager: pnpm
      package-manager-version: "10"
      working-directory: .
      enable-cache: true
```

## Release Shape

Release verification and release publication use separate workflows.
`wf-verify-release-semantic.yml` exercises semantic-release without environments, but it requires `contents: write` because semantic-release verifies tag push access even in dry-run mode.
`wf-release-semantic.yml` publishes release metadata from an environment-gated job.
Package publishing, image publishing, and deployment consume release outputs in separate jobs.
Use `wf-verify-publish-*` and `wf-verify-deploy-*` workflows for dry-run style validation without environments.
Container publishing passes the bare semantic-release version as `version` and the tagged release ref as `version-tag`.
For .NET images, use `wf-publish-container-dotnet.yml` so assemblies are stamped before Docker Buildx runs.
For any other Dockerfile (Rust, Go, static sites), use `wf-publish-container-generic.yml`; it passes the version as the `VERSION` build arg (renamable with `version-build-arg`) and the Dockerfile stamps it, for example into a compile-time env for Rust.
Versions are stamped at build time, never committed back to the default branch.
Use `extra-tags` for additional mutable tags such as `latest`.
Jobs that call reusable workflows can use `strategy.matrix` for independent publish targets.
Use that shape for multiple container images, NuGet packages, verification targets, or deploy targets that share the same release outputs.
Pass matrix values through `with`, and keep each matrix entry explicit enough to name the project, image, Dockerfile, or environment it owns.
Do not aggregate matrix reusable-workflow outputs directly; use the emitted artifacts or manifests when a downstream job needs all results.

```yaml
jobs:
  publish_images:
    name: Image - ${{ matrix.target }}
    if: ${{ needs.release.outputs.new-version != '' }}
    needs: release
    strategy:
      fail-fast: false
      matrix:
        include:
          - target: web
            image: ghcr.io/arkaniscorporation/example-web
            dockerfile: src/Web/Dockerfile
            version-working-directory: src/Web
          - target: worker
            image: ghcr.io/arkaniscorporation/example-worker
            dockerfile: src/Worker/Dockerfile
            version-working-directory: src/Worker
    uses: ArkanisCorporation/ci/.github/workflows/wf-publish-container-dotnet.yml@v1
    permissions:
      contents: read
      packages: write
      id-token: write
      attestations: write
    with:
      runs-on: ${{ vars.RUNNER_DEFAULT || 'ubuntu-latest' }}
      runs-on-self-hosted: false
      image: ${{ matrix.image }}
      context: .
      dockerfile: ${{ matrix.dockerfile }}
      version: ${{ needs.release.outputs.new-version }}
      version-tag: ${{ needs.release.outputs.new-tag }}
      version-channel: ${{ needs.release.outputs.new-channel }}
      version-working-directory: ${{ matrix.version-working-directory }}
      environment-name: publish-ghcr
    secrets:
      REGISTRY_TOKEN: ${{ secrets.GITHUB_TOKEN }}
```

## Repository Pipeline

This repository dogfoods its platform workflows.
[release.yml](.github/workflows/release.yml) runs the same fixture dogfood series on pull requests, main pushes, and manual dispatches.
The repository pipeline jobs use `vars.RUNNER_DEFAULT` for runner selection and fall back to `daedalus`.
Pull requests call `wf-verify-release-semantic.yml` after the fixture jobs pass.
Main pushes and manual dispatches call `wf-release-semantic.yml` after the fixture jobs pass.
For main pushes, each fixture lane replaces only its obsolete pending job; running validations and release publication are never cancelled by a newer push.
[release.config.cjs](release.config.cjs) publishes GitHub release metadata and updates mutable major version tags such as `v1`.
It intentionally excludes `@semantic-release/exec` and `@semantic-release/npm`.
The repository release workflow installs `semantic-release-major-tag@0.3.2` so dry-runs load the same semantic-release configuration as production.

## Local Validation

```bash
dotnet run --file scripts/generate-docs.cs -- --check
dotnet run --file scripts/validate-workflows.cs
docker run --rm -v "$PWD:/repo" -w /repo rhysd/actionlint:1.7.12 -color
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/act-local.ps1 workflow_dispatch -W .github/workflows/wf-platform-selftest.yml -j validate
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/act-local.ps1 workflow_dispatch -W tests/fixtures/workflow-contract/typescript-pnpm-local.yml -j node-test
```

The validation script requires version tags for external actions.
It also checks that generated workflow input tables in `docs/workflow-catalog.md` are current.
The platform selftest pins actionlint 1.7.12 through `raven-actions/actionlint@v2` before running the validator.
The repository `.actrc` pins the local runner image, architecture, artifact server path, and pull behavior.
The `scripts/act-local.ps1` launcher preserves an existing `DOCKER_HOST`, and on Windows defaults to Docker Desktop's Linux engine pipe.
The platform selftest `act` command runs the platform self-test locally.
The TypeScript fixture `act` command runs one bounded mock-project smoke test.
