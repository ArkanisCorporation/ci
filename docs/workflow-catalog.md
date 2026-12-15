# Workflow Catalog

Audience: consumers and platform maintainers.

## Public Workflows

| Workflow | Purpose | Trust zone |
|---|---|---|
| `wf-dotnet-format.yml` | Verify optional `dotnet format` and mandatory JetBrains CleanupCode without running tests. | untrusted or trusted-build |
| `wf-dotnet-test.yml` | Build, test, collect coverage, metadata, and diagnostics for .NET repositories. | untrusted or trusted-build |
| `wf-setup-dotnet-generated-code.yml` | Verify committed .NET generated source. | untrusted or trusted-build |
| `wf-node-lint.yml` | Run one Node lint script or command. | untrusted or trusted-build |
| `wf-node-test.yml` | Run one Node test script or command. | untrusted or trusted-build |
| `wf-node-build.yml` | Run one Node build script or command. | untrusted or trusted-build |
| `wf-lint-github-actions.yml` | Lint caller GitHub Actions workflows. | untrusted or trusted-build |
| `wf-verify-release-semantic.yml` | Verify semantic-release metadata without publishing. | trusted-build |
| `wf-release-semantic.yml` | Publish semantic-release metadata without `@semantic-release/exec`. | publish |
| `wf-release-backpropagation.yml` | Create release branch backpropagation PRs. | publish |
| `wf-verify-publish-nuget.yml` | Pack one NuGet project without publishing. | untrusted or trusted-build |
| `wf-publish-nuget.yml` | Pack and publish one NuGet project. | publish |
| `wf-verify-publish-container-dotnet.yml` | Stamp and build one .NET OCI image without pushing. | untrusted or trusted-build |
| `wf-publish-container-dotnet.yml` | Stamp and publish one .NET OCI image. | publish |
| `wf-verify-publish-container-generic.yml` | Build one OCI image from any Dockerfile without pushing. | untrusted or trusted-build |
| `wf-publish-container-generic.yml` | Publish one OCI image from any Dockerfile, no language stamping. | publish |
| `wf-rust-check.yml` | Verify rustfmt, clippy `-D warnings`, cargo-deny, and optionally sqlx offline metadata. | untrusted or trusted-build |
| `wf-rust-test.yml` | Run Rust tests with cargo-nextest. | untrusted or trusted-build |
| `wf-verify-deploy-k8s-aspire.yml` | Verify Aspire Kubernetes deployment inputs without applying changes. | untrusted or trusted-build |
| `wf-deploy-k8s-aspire.yml` | Deploy an Aspire AppHost to Kubernetes, and roll the release back when the deployment fails. | deploy |
| `wf-platform-selftest.yml` | Validate platform workflow contracts. | trusted-build |
| `wf-publish-docs-openviking.yml` | Mirror caller docs into OpenViking from the default branch. | publish |

## Public Workflow Permissions

| Workflow | Minimum caller permissions | Main outputs |
|---|---|---|
| `wf-dotnet-format.yml` | `contents: read`<br>`packages: read` for GitHub Packages restore | format diagnostics, CleanupCode diff diagnostics, metadata, manifest |
| `wf-dotnet-test.yml` | `contents: read`<br>`packages: read` for GitHub Packages restore<br>`pull-requests: write` only for coverage comments | test results, coverage files, binlog, metadata, manifest |
| `wf-setup-dotnet-generated-code.yml` | `contents: read`<br>`packages: read` for GitHub Packages restore | command logs, changed-file list, diff stat, diff preview, manifest |
| `wf-node-lint.yml` | `contents: read` | install and lint logs, metadata, manifest |
| `wf-node-test.yml` | `contents: read` | install and test logs, metadata, manifest |
| `wf-node-build.yml` | `contents: read` | install and build logs, metadata, manifest |
| `wf-lint-github-actions.yml` | `contents: read` | step summary |
| `wf-verify-release-semantic.yml` | `contents: write` | release diagnostics and predicted release outputs |
| `wf-release-semantic.yml` | `contents: write`<br>`issues: write`<br>`pull-requests: write` | release diagnostics and release outputs |
| `wf-release-backpropagation.yml` | `contents: write`<br>`pull-requests: write` | pull request summary |
| `wf-verify-publish-nuget.yml` | `contents: read`<br>`packages: read` for GitHub Packages restore | `.nupkg`, `.snupkg`, manifest |
| `wf-publish-nuget.yml` | `contents: read` for pack and API-key publish<br>`packages: read` for GitHub Packages restore<br>`id-token: write` only for Trusted Publishing job | `.nupkg`, `.snupkg`, manifest |
| `wf-verify-publish-container-dotnet.yml` | `contents: read`<br>`packages: read` for GitHub Packages restore | Buildx metadata, manifest |
| `wf-publish-container-dotnet.yml` | `contents: read`<br>`packages: write` when pushing to GHCR<br>`id-token: write` for provenance<br>`attestations: write` for attestations | digest, Buildx metadata, manifest |
| `wf-verify-publish-container-generic.yml` | `contents: read` | Buildx metadata, manifest |
| `wf-publish-container-generic.yml` | `contents: read`<br>`packages: write` when pushing to GHCR | digest, Buildx metadata, manifest |
| `wf-rust-check.yml` | `contents: read` | rustfmt, clippy, cargo-deny, and sqlx logs, metadata, manifest |
| `wf-rust-test.yml` | `contents: read` | nextest log, JUnit report when configured, metadata, manifest |
| `wf-verify-deploy-k8s-aspire.yml` | `contents: read`<br>`packages: read` for GitHub Packages restore | verification manifest |
| `wf-deploy-k8s-aspire.yml` | `contents: read`<br>`packages: write` for GHCR login during deployment | `outcome`, release revisions, `failed-resources`, deploy output, deploy report and failure diagnostics, manifest |
| `wf-platform-selftest.yml` | `contents: read` | step summary |
| `wf-publish-docs-openviking.yml` | `contents: read` | `published`, `file-count`, `target-uri`, file list, OpenViking responses, metadata, manifest |

## Repository Workflows

| Workflow | Purpose | Permissions |
|---|---|---|
| `release.yml` | Run platform selftests and fixture dogfood jobs for pull requests, main pushes, and manual dispatches before verification or publication. | PR verification uses `contents: write` for semantic-release dry-run tag push checks.<br>Release publication uses `contents: write`, `issues: write`, and `pull-requests: write`. |
| `openviking-docs.yml` | Mirror this repository's docs into OpenViking through the released `@v1` workflow, like any adopted consumer. | `contents: read` |

`release.yml` passes `vars.RUNNER_DEFAULT || 'daedalus'` and `runs-on-self-hosted: true` to every repository-local reusable workflow call.
Its `docs-openviking` job calls `wf-publish-docs-openviking.yml` with `dry-run: true`, so pull requests prove doc collection without OpenViking access.

## Common Inputs

| Input | Meaning |
|---|---|
| `runs-on` | Single runner label used when `runs-on-json` is empty. |
| `runs-on-json` | JSON array passed to `runs-on`, overriding `runs-on` when set. |
| `runs-on-self-hosted` | True when the effective runner selection targets self-hosted runners. |
| `enable-cache` | Enables dependency cache where the workflow uses `runs-on/cache`. |
| `timeout-minutes` | Job timeout. |
| `artifact-retention-days` | Diagnostic or output artifact retention. |

Use `runs-on` for a single GitHub-hosted label such as `ubuntu-latest`.
Use `runs-on-json` for self-hosted or multi-label runner selection.
Use `runs-on-self-hosted` to let workflows gate hosted-only and self-hosted-only assumptions.
Set `enable-cache` to false for cold-restore validation, cache incident isolation, or runners without cache service access.

## Platform Action Source

Reusable workflows that need this platform repository's composite actions check out the called workflow source under `.ci/arkanis-ci`.
Those checkouts read `workflow_repository` and `workflow_sha` from the `job` context through `fromJSON(toJSON(job))` so GitHub receives the called workflow metadata.
`fromJSON(toJSON(job))` is only there because our pinned actionlint:1.7.12 does not know the newer documented job.workflow_ref / job.workflow_sha fields.
Do not use `github.workflow_ref` or `github.workflow_sha` for that source resolution because the `github` context is scoped to the caller repository in reusable workflows.
Keep `.ci/arkanis-ci` in place for the rest of the job so local composite actions remain available when GitHub Actions runs post-job cleanup.

## Schema-Backed Workflow Inputs

The following tables are generated from `schemas/workflow-inputs/*.schema.json`.
Run `dotnet run --file scripts/generate-docs.cs` after schema changes.

<!-- generated:workflow-inputs:start -->
### wf-deploy-k8s-aspire.yml

Schema: `schemas/workflow-inputs/wf-deploy-k8s-aspire.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `environment-name` | string | yes | none | n/a |
| `aspire-environment` | string | yes | none | n/a |
| `kubernetes-namespace` | string | yes | none | n/a |
| `apphost-project` | string | yes | none | n/a |
| `output-path` | string | no | `"artifacts/k8s"` | n/a |
| `image-tag` | string | no | `""` | n/a |
| `dotnet-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `enable-cache` | boolean | no | `true` | n/a |
| `kubectl-version` | string | no | `"v1.36.2"` | n/a |
| `helm-version` | string | no | `"v4.2.2"` | n/a |
| `helm-release-name` | string | no | `""` | Helm release the AppHost deploys. Empty uses the lowercased aspire-environment, which is Aspire's default. |
| `rollout-timeout` | string | no | `"15m"` | Helm duration (15m, 900s, 1h30m) for the deploy wait, the rollback wait, and the schema rollback Job. |
| `rollback-on-failure` | boolean | no | `true` | Rolls the release back to its last deployed revision when the deployment fails. The job fails either way. |
| `exclusive` | boolean | no | `false` | Stops every workload of the release before deploying, causing downtime. For releases whose schema change the previous version cannot tolerate; the deploy step then receives ARKANIS_DEPLOY_EXCLUSIVE=true. |
| `schema-rollback-cronjob` | string | no | `"schema-rollback"` | Suspended CronJob in the chart, as a Helm pre-install,pre-upgrade hook or an ordinary resource, whose Job undoes the failed release's schema changes after a rollback. Skipped when absent; empty disables it. |
| `schema-confirm-cronjob` | string | no | `"schema-confirm"` | Suspended CronJob in the chart whose Job records that this release's rollout was verified, run only after a verified deployment once no object in the namespace carries an older release's images. Skipped when absent; empty disables it. |
| `timeout-minutes` | integer | no | `60` | Deployment job timeout. Keep it above twice rollout-timeout plus build time so a rollback is never cancelled.<br>Minimum: 1 |
| `artifact-retention-days` | integer | no | `30` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the deploy report artifact, including failure diagnostics, when true. The upload is best-effort and never fails the job. |
| `source-ref` | string | no | `""` | Optional caller checkout ref. Empty preserves the triggering commit; callers authorize selected deployment source. |

Outputs: schema does not define workflow outputs.

### wf-dotnet-format.yml

Schema: `schemas/workflow-inputs/wf-dotnet-format.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `dotnet-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `checkout-submodules` | string | no | `"false"` | Allowed: "false", "true", "recursive" |
| `solution` | string | yes | none | n/a |
| `working-directory` | string | no | `"."` | n/a |
| `restore-locked-mode` | boolean | no | `true` | n/a |
| `run-dotnet-format` | boolean | no | `true` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `profile` | string | no | `"Built-in: Reformat & Apply Syntax Style"` | n/a |
| `include` | string | no | `""` | n/a |
| `exclude` | string | no | `"**/*.razor;**/*.svg;**/*.md"` | n/a |
| `no-updates` | boolean | no | `true` | n/a |
| `restore-tools` | boolean | no | `true` | n/a |
| `install-tool` | boolean | no | `false` | n/a |
| `tool-version` | string | no | `""` | n/a |
| `fail-on-diff` | boolean | no | `true` | n/a |
| `remediation-message` | string | no | `"Run \`dotnet husky run --name dotnet-cleanupcode\` locally and commit the resulting changes."` | n/a |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the diagnostics artifact when true. The upload is best-effort and never fails the job. |
| `timeout-minutes` | integer | no | `20` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-dotnet-test.yml

Schema: `schemas/workflow-inputs/wf-dotnet-test.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `dotnet-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `checkout-submodules` | string | no | `"false"` | Allowed: "false", "true", "recursive" |
| `solution` | string | yes | none | n/a |
| `configuration` | string | no | `"Release"` | n/a |
| `restore-locked-mode` | boolean | no | `true` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `test-platform` | string | no | `"vstest"` | Test platform. MTP callers must configure Microsoft.Testing.Platform in global.json.<br>Allowed: "vstest", "mtp" |
| `test-filter` | string | no | `""` | VSTest-only dotnet test filter expression. MTP rejects this input because test-framework filter syntax is not portable. |
| `test-settings` | string | no | `""` | Optional VSTest runsettings file path, relative to the caller workspace or absolute. MTP rejects this input. |
| `test-diagnostics` | boolean | no | `false` | Collect available Linux process/cgroup memory samples and expose TEST_DIAGNOSTICS_DIRECTORY for consumer observations. Detailed native traces are not collected. |
| `coverage` | boolean | no | `true` | Collect Cobertura coverage. MTP callers must reference Microsoft.Testing.Extensions.CodeCoverage. |
| `coverage-report` | boolean | no | `true` | n/a |
| `coverage-pr-comment` | boolean | no | `true` | n/a |
| `upload-test-results` | boolean | no | `false` | n/a |
| `upload-coverage` | boolean | no | `false` | n/a |
| `coverage-reporttypes` | string | no | `"HtmlInline;Cobertura;MarkdownSummaryGithub;TextSummary"` | n/a |
| `coverage-assemblyfilters` | string | no | `"+*;-*.UnitTests;-*.IntegrationTests"` | n/a |
| `coverage-report-custom-settings` | string | no | `""` | n/a |
| `coverage-report-tool-version` | string | no | `"5.5.10"` | n/a |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the diagnostics artifact when true. The upload is best-effort and never fails the job. |
| `timeout-minutes` | integer | no | `30` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-lint-github-actions.yml

Schema: `schemas/workflow-inputs/wf-lint-github-actions.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `enable-cache` | boolean | no | `true` | Enable the actionlint binary cache used by raven-actions/actionlint. |
| `timeout-minutes` | integer | no | `10` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-node-build.yml

Schema: `schemas/workflow-inputs/wf-node-build.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `node-version` | string | no | `"24.x"` | n/a |
| `package-manager` | string | no | `"pnpm"` | Allowed: "npm", "pnpm", "yarn" |
| `package-manager-version` | string | no | `""` | n/a |
| `working-directory` | string | no | `"."` | n/a |
| `cache-dependency-path` | string | no | `""` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `run-install` | boolean | no | `true` | n/a |
| `install-command` | string | no | `""` | n/a |
| `allow-lifecycle-scripts` | boolean | no | `false` | n/a |
| `build-script` | string | no | `"build"` | n/a |
| `build-command` | string | no | `""` | n/a |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | n/a |
| `timeout-minutes` | integer | no | `20` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-node-lint.yml

Schema: `schemas/workflow-inputs/wf-node-lint.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `node-version` | string | no | `"24.x"` | n/a |
| `package-manager` | string | no | `"pnpm"` | Allowed: "npm", "pnpm", "yarn" |
| `package-manager-version` | string | no | `""` | n/a |
| `working-directory` | string | no | `"."` | n/a |
| `cache-dependency-path` | string | no | `""` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `run-install` | boolean | no | `true` | n/a |
| `install-command` | string | no | `""` | n/a |
| `allow-lifecycle-scripts` | boolean | no | `false` | n/a |
| `lint-script` | string | no | `"lint"` | n/a |
| `lint-command` | string | no | `""` | n/a |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | n/a |
| `timeout-minutes` | integer | no | `20` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-node-test.yml

Schema: `schemas/workflow-inputs/wf-node-test.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `node-version` | string | no | `"24.x"` | n/a |
| `package-manager` | string | no | `"pnpm"` | Allowed: "npm", "pnpm", "yarn" |
| `package-manager-version` | string | no | `""` | n/a |
| `working-directory` | string | no | `"."` | n/a |
| `cache-dependency-path` | string | no | `""` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `run-install` | boolean | no | `true` | n/a |
| `install-command` | string | no | `""` | n/a |
| `allow-lifecycle-scripts` | boolean | no | `false` | n/a |
| `test-script` | string | no | `"test"` | n/a |
| `test-command` | string | no | `""` | n/a |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | n/a |
| `timeout-minutes` | integer | no | `20` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-platform-selftest.yml

Schema: `schemas/workflow-inputs/wf-platform-selftest.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |

Outputs: schema does not define workflow outputs.

### wf-publish-container-dotnet.yml

Schema: `schemas/workflow-inputs/wf-publish-container-dotnet.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `environment-name` | string | no | `"container"` | n/a |
| `image` | string | yes | none | n/a |
| `context` | string | no | `"."` | n/a |
| `dockerfile` | string | no | `"Dockerfile"` | n/a |
| `platforms` | string | no | `"linux/amd64"` | n/a |
| `version` | string | yes | none | Bare semantic version without leading v. |
| `version-tag` | string | no | `""` | n/a |
| `version-channel` | string | no | `""` | n/a |
| `channel-latest` | boolean | no | `true` | n/a |
| `extra-tags` | string | no | `""` | n/a |
| `registry` | string | no | `"ghcr.io"` | n/a |
| `registry-username` | string | no | `""` | n/a |
| `buildkit-endpoint` | string | no | `""` | Optional remote BuildKit endpoint for self-hosted runners. When empty on a self-hosted runner, the runner's BUILDKIT_HOST environment variable is used if set; otherwise a local builder is created. |
| `build-args` | string | no | `""` | n/a |
| `nuget-build-secret` | boolean | no | `false` | Mount a generated NuGet.Config as a BuildKit secret for Dockerfile restore. |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `sdk-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `version-working-directory` | string | no | `"."` | n/a |
| `version-recursive` | boolean | no | `true` | n/a |
| `version-project` | string | no | `""` | n/a |
| `version-tool-version` | string | no | `"4.0.0"` | n/a |
| `enable-cache` | boolean | no | `true` | Use a generated GitHub Actions BuildKit cache when cache-from and cache-to are empty. |
| `cache-from` | string | no | `""` | Docker Buildx cache-from value. Overrides the generated GitHub Actions cache when set. |
| `cache-to` | string | no | `""` | Docker Buildx cache-to value. Overrides the generated GitHub Actions cache when set. |
| `sbom` | string | no | `"true"` | n/a |
| `provenance` | string | no | `"mode=max"` | n/a |
| `labels` | string | no | `""` | n/a |
| `timeout-minutes` | integer | no | `45` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `30` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the image metadata artifact when true. The upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.

### wf-publish-container-generic.yml

Schema: `schemas/workflow-inputs/wf-publish-container-generic.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `environment-name` | string | no | `"container"` | GitHub environment guarding image publication. |
| `image` | string | yes | none | Fully-qualified image name without tag. |
| `context` | string | no | `"."` | Docker build context. |
| `dockerfile` | string | no | `"Dockerfile"` | Dockerfile path. |
| `target` | string | no | `""` | Optional Dockerfile target stage. |
| `platforms` | string | no | `"linux/amd64"` | Comma-delimited target platforms. |
| `version` | string | yes | none | Required bare version without leading v, passed to the Dockerfile through the version-build-arg Docker build argument. |
| `version-build-arg` | string | no | `"VERSION"` | Docker build argument name that receives version. Empty disables it. A same-named entry in build-args wins. |
| `version-tag` | string | no | `""` | Optional release version tag to apply to the image, usually prefixed with v. |
| `version-channel` | string | no | `""` | Optional channel tag to apply. |
| `channel-latest` | boolean | no | `true` | Adds a mutable <version-channel>-latest tag when version-channel is set. |
| `extra-tags` | string | no | `""` | Optional newline-delimited extra image tags. Bare tags expand as image:tag; full image references pass through. |
| `registry` | string | no | `"ghcr.io"` | Registry host used for docker/login-action. |
| `registry-username` | string | no | `""` | Registry username; defaults to github.actor when empty. |
| `buildkit-endpoint` | string | no | `""` | Optional remote BuildKit endpoint for self-hosted runners. When empty on a self-hosted runner, the runner's BUILDKIT_HOST environment variable is used if set; otherwise a local builder is created. |
| `build-args` | string | no | `""` | Optional newline-delimited Docker build arguments. Do not pass secrets here because Docker build args can persist in image metadata or logs. |
| `enable-cache` | boolean | no | `true` | Enables the generated GitHub Actions BuildKit cache when cache-from and cache-to are empty. |
| `cache-from` | string | no | `""` | Optional Docker Buildx cache-from value. Overrides the generated GitHub Actions cache when set. |
| `cache-to` | string | no | `""` | Optional Docker Buildx cache-to value. Overrides the generated GitHub Actions cache when set. |
| `sbom` | string | no | `"true"` | Docker Buildx sbom input. |
| `provenance` | string | no | `"mode=max"` | Docker Buildx provenance input. |
| `labels` | string | no | `""` | Optional newline-delimited OCI labels. |
| `timeout-minutes` | integer | no | `45` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `30` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the image metadata artifact when true. The upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.

### wf-publish-docs-openviking.yml

Schema: `schemas/workflow-inputs/wf-publish-docs-openviking.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"arkanis-runners"` | Single runner label used when runs-on-json is empty. Only arkanis-runners can reach OpenViking. |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `true` | n/a |
| `include-paths` | string | no | `"README.md\nAGENTS.md\nCLAUDE.md\ndocs/**/*.md\n.claude/rules/**/*.md\n.claude/context/**/*.md\nopenspec/specs/**/*.md\n"` | Newline-separated globs (GitHub paths filter semantics) selecting tracked docs. Must equal repo-standards OPENVIKING_DOC_GLOBS by default. |
| `target-root` | string | no | `"viking://resources/arkanis/projects"` | OpenViking URI under which the mirror is stored as <target-root>/<lowercased repository name>. |
| `processing-mode` | string | no | `"semantic_and_vectors"` | Allowed: "vectors_only", "semantic_and_vectors" |
| `max-archive-bytes` | integer | no | `20971520` | Fail before uploading when the docs archive is larger than this.<br>Minimum: 1 |
| `import-timeout-seconds` | integer | no | `120` | Seconds to wait for OpenViking to accept the import.<br>Minimum: 1 |
| `dry-run` | boolean | no | `false` | Collect and archive docs without contacting OpenViking. Allowed on any ref and event. |
| `artifact-retention-days` | integer | no | `14` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | n/a |
| `timeout-minutes` | integer | no | `15` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-publish-nuget.yml

Schema: `schemas/workflow-inputs/wf-publish-nuget.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `environment-name` | string | no | `"nuget"` | n/a |
| `project` | string | yes | none | n/a |
| `version` | string | yes | none | n/a |
| `dotnet-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `configuration` | string | no | `"Release"` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `source` | string | no | `"https://api.nuget.org/v3/index.json"` | n/a |
| `trusted-publishing` | boolean | no | `true` | n/a |
| `nuget-user` | string | no | `""` | NuGet profile or organization name used by NuGet/login. Falls back to the caller NUGET_USER secret, then configuration variable, when empty. |
| `skip-duplicate` | boolean | no | `true` | n/a |
| `include-symbols` | boolean | no | `true` | n/a |
| `include-source` | boolean | no | `true` | n/a |
| `dotnet-setversion` | boolean | no | `true` | n/a |
| `dotnet-setversion-working-directory` | string | no | `"."` | n/a |
| `dotnet-setversion-recursive` | boolean | no | `true` | n/a |
| `dotnet-setversion-project` | string | no | `""` | n/a |
| `dotnet-setversion-tool-version` | string | no | `"4.0.0"` | n/a |
| `timeout-minutes` | integer | no | `30` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `30` | Minimum: 1<br>Maximum: 90 |

Outputs: schema does not define workflow outputs.

### wf-release-backpropagation.yml

Schema: `schemas/workflow-inputs/wf-release-backpropagation.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `environment-name` | string | no | `"release-backpropagation"` | GitHub environment that provides PR_AUTOMATION_PAT for optional PR approval. |
| `new-version` | string | yes | none | n/a |
| `release-ref-name` | string | yes | none | n/a |
| `default-branch` | string | yes | none | n/a |
| `labels` | string | no | `"ci\nautomated\n"` | n/a |
| `auto-merge` | boolean | no | `true` | n/a |
| `merge-method` | string | no | `"merge"` | Allowed: "merge", "squash", "rebase" |
| `approve` | boolean | no | `true` | n/a |
| `timeout-minutes` | integer | no | `10` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-release-semantic.yml

Schema: `schemas/workflow-inputs/wf-release-semantic.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `environment-name` | string | no | `"release"` | n/a |
| `node-version` | string | no | `"24.x"` | n/a |
| `semantic-release-version` | string | no | `"25.0.5"` | n/a |
| `extra-plugins` | string | no | `"@semantic-release/changelog@6.0.3"` | n/a |
| `allow-exec-plugin` | boolean | no | `false` | n/a |
| `timeout-minutes` | integer | no | `30` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `14` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the diagnostics artifact when true. The upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.

### wf-rust-check.yml

Schema: `schemas/workflow-inputs/wf-rust-check.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `working-directory` | string | no | `"."` | Directory containing the Cargo workspace root and rust-toolchain.toml. |
| `rustfmt` | boolean | no | `true` | Runs cargo fmt --all --check when true. |
| `clippy` | boolean | no | `true` | Runs cargo clippy with -D warnings when true. |
| `clippy-arguments` | string | no | `"--workspace --all-targets --all-features --locked"` | Whitespace-separated cargo clippy arguments placed before the enforced "-- -D warnings". |
| `cargo-deny` | boolean | no | `true` | Runs cargo deny check with the caller's deny.toml when true. |
| `cargo-deny-checks` | string | no | `""` | Optional whitespace-separated cargo-deny check names (advisories, bans, licenses, sources). Empty runs every check. |
| `cargo-deny-version` | string | no | `"0.20.2"` | cargo-deny version installed from a prebuilt binary. |
| `sqlx-offline` | boolean | no | `false` | Exports SQLX_OFFLINE=true to clippy so sqlx query macros use committed .sqlx metadata. |
| `sqlx-prepare-check` | boolean | no | `false` | Runs cargo sqlx prepare --check against a throwaway Postgres container in a separate job when true. Needs Docker on the runner. |
| `sqlx-prepare-arguments` | string | no | `"--workspace"` | Whitespace-separated arguments for cargo sqlx prepare, before the enforced --check. |
| `sqlx-migrations-source` | string | no | `""` | Optional migrations directory, relative to working-directory, applied with sqlx migrate run before the prepare check. |
| `sqlx-cli-version` | string | no | `"0.9.0"` | sqlx-cli version installed from a prebuilt binary through cargo-binstall. |
| `cargo-binstall-version` | string | no | `"1.26.1"` | cargo-binstall version used to install sqlx-cli. |
| `sqlx-postgres-image` | string | no | `"postgres:17-alpine"` | Postgres image started with docker run for the sqlx prepare check. |
| `sqlx-container-image` | string | no | `"rust:1-trixie"` | Deprecated and ignored. The sqlx job no longer runs in a job container; a non-default value only logs a deprecation warning. Removed in the next major. |
| `enable-cache` | boolean | no | `true` | Restores and saves the Cargo registry and target cache with Swatinem/rust-cache when true. Set false for cold-build validation or runners without cache service access. |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads diagnostics artifacts when true. Set false for local act smoke tests that cannot emulate upload-artifact. |
| `timeout-minutes` | integer | no | `30` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-rust-test.yml

Schema: `schemas/workflow-inputs/wf-rust-test.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `working-directory` | string | no | `"."` | Directory containing the Cargo workspace root and rust-toolchain.toml. |
| `nextest-profile` | string | no | `"ci"` | cargo-nextest profile passed to --profile. The profile must exist in .config/nextest.toml unless it is default. |
| `nextest-arguments` | string | no | `"--workspace --all-features --locked"` | Whitespace-separated cargo nextest run arguments added after --profile. |
| `nextest-version` | string | no | `"0.9.150"` | cargo-nextest version installed from a prebuilt binary. |
| `sqlx-offline` | boolean | no | `false` | Exports SQLX_OFFLINE=true so sqlx query macros compile against committed .sqlx metadata. |
| `require-docker` | boolean | no | `false` | Fails before compiling when no Docker daemon is reachable. Set true for testcontainers integration tests. |
| `enable-cache` | boolean | no | `true` | Restores and saves the Cargo registry and target cache with Swatinem/rust-cache when true. Set false for cold-build validation or runners without cache service access. |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads diagnostics artifact when true. Set false for local act smoke tests that cannot emulate upload-artifact. |
| `timeout-minutes` | integer | no | `30` | Minimum: 1 |

Outputs: schema does not define workflow outputs.

### wf-setup-dotnet-generated-code.yml

Schema: `schemas/workflow-inputs/wf-setup-dotnet-generated-code.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `dotnet-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `solution` | string | yes | none | n/a |
| `configuration` | string | no | `"Release"` | n/a |
| `restore-locked-mode` | boolean | no | `true` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `build-before-commands` | boolean | no | `true` | n/a |
| `commands` | string | yes | none | n/a |
| `generated-paths` | string | yes | none | n/a |
| `run-commands-in-parallel` | boolean | no | `true` | n/a |
| `fail-on-diff` | boolean | no | `true` | n/a |
| `remediation-message` | string | no | `"Regenerate generated source locally and commit the resulting changes."` | n/a |
| `timeout-minutes` | integer | no | `20` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the diagnostics artifact when true. The upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.

### wf-verify-deploy-k8s-aspire.yml

Schema: `schemas/workflow-inputs/wf-verify-deploy-k8s-aspire.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `aspire-environment` | string | yes | none | n/a |
| `kubernetes-namespace` | string | yes | none | n/a |
| `apphost-project` | string | yes | none | n/a |
| `output-path` | string | no | `"artifacts/k8s"` | n/a |
| `image-tag` | string | no | `""` | n/a |
| `dotnet-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `enable-cache` | boolean | no | `true` | n/a |
| `kubectl-version` | string | no | `"v1.36.2"` | n/a |
| `helm-version` | string | no | `"v4.2.2"` | n/a |
| `timeout-minutes` | integer | no | `45` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the dry-run deploy report artifact when true. The upload is best-effort and never fails the job. |
| `source-ref` | string | no | `""` | Optional caller checkout ref. Empty preserves the triggering commit; callers authorize selected deployment source. |

Outputs: schema does not define workflow outputs.

### wf-verify-publish-container-dotnet.yml

Schema: `schemas/workflow-inputs/wf-verify-publish-container-dotnet.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `image` | string | yes | none | n/a |
| `context` | string | no | `"."` | n/a |
| `dockerfile` | string | no | `"Dockerfile"` | n/a |
| `platforms` | string | no | `"linux/amd64"` | n/a |
| `version` | string | yes | none | Bare semantic version without leading v. |
| `version-tag` | string | no | `""` | n/a |
| `version-channel` | string | no | `""` | n/a |
| `channel-latest` | boolean | no | `true` | n/a |
| `extra-tags` | string | no | `""` | n/a |
| `buildkit-endpoint` | string | no | `""` | Optional remote BuildKit endpoint for self-hosted runners. When empty on a self-hosted runner, the runner's BUILDKIT_HOST environment variable is used if set; otherwise a local builder is created. |
| `build-args` | string | no | `""` | n/a |
| `nuget-build-secret` | boolean | no | `false` | Mount a generated NuGet.Config as a BuildKit secret for Dockerfile restore. |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `sdk-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `version-working-directory` | string | no | `"."` | n/a |
| `version-recursive` | boolean | no | `true` | n/a |
| `version-project` | string | no | `""` | n/a |
| `version-tool-version` | string | no | `"4.0.0"` | n/a |
| `enable-cache` | boolean | no | `true` | Use a generated GitHub Actions BuildKit cache when cache-from and cache-to are empty. |
| `cache-from` | string | no | `""` | Docker Buildx cache-from value. Overrides the generated GitHub Actions cache when set. |
| `cache-to` | string | no | `""` | Docker Buildx cache-to value. Overrides the generated GitHub Actions cache when set. |
| `labels` | string | no | `""` | n/a |
| `timeout-minutes` | integer | no | `45` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the image metadata artifact when true. The upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.

### wf-verify-publish-container-generic.yml

Schema: `schemas/workflow-inputs/wf-verify-publish-container-generic.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `image` | string | yes | none | Fully-qualified image name without tag. |
| `context` | string | no | `"."` | Docker build context. |
| `dockerfile` | string | no | `"Dockerfile"` | Dockerfile path. |
| `target` | string | no | `""` | Optional Dockerfile target stage. |
| `platforms` | string | no | `"linux/amd64"` | Comma-delimited target platforms. |
| `version` | string | yes | none | Required bare version without leading v, passed to the Dockerfile through the version-build-arg Docker build argument. |
| `version-build-arg` | string | no | `"VERSION"` | Docker build argument name that receives version. Empty disables it. A same-named entry in build-args wins. |
| `version-tag` | string | no | `""` | Optional release version tag to apply to the image, usually prefixed with v. |
| `version-channel` | string | no | `""` | Optional channel tag to apply. |
| `channel-latest` | boolean | no | `true` | Adds a mutable <version-channel>-latest tag when version-channel is set. |
| `extra-tags` | string | no | `""` | Optional newline-delimited extra image tags. Bare tags expand as image:tag; full image references pass through. |
| `buildkit-endpoint` | string | no | `""` | Optional remote BuildKit endpoint for self-hosted runners. When empty on a self-hosted runner, the runner's BUILDKIT_HOST environment variable is used if set; otherwise a local builder is created. |
| `build-args` | string | no | `""` | Optional newline-delimited Docker build arguments. Do not pass secrets here because Docker build args can persist in image metadata or logs. |
| `enable-cache` | boolean | no | `true` | Enables the generated GitHub Actions BuildKit cache when cache-from and cache-to are empty. |
| `cache-from` | string | no | `""` | Optional Docker Buildx cache-from value. Overrides the generated GitHub Actions cache when set. |
| `cache-to` | string | no | `""` | Optional Docker Buildx cache-to value. Overrides the generated GitHub Actions cache when set. |
| `labels` | string | no | `""` | Optional newline-delimited OCI labels. |
| `timeout-minutes` | integer | no | `45` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the image metadata artifact when true. The upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.

### wf-verify-publish-nuget.yml

Schema: `schemas/workflow-inputs/wf-verify-publish-nuget.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `project` | string | yes | none | n/a |
| `version` | string | yes | none | n/a |
| `dotnet-version` | string | no | `"10.0.x"` | n/a |
| `global-json-file` | string | no | `""` | n/a |
| `github-packages-auth` | boolean | no | `false` | Use the job-scoped GitHub token for exact caller-owner GitHub Packages sources in NuGet.Config. |
| `nuget-source-config-path` | string | no | `""` | Optional caller NuGet.Config path when it is not in the repository root. |
| `configuration` | string | no | `"Release"` | n/a |
| `enable-cache` | boolean | no | `true` | n/a |
| `include-symbols` | boolean | no | `true` | n/a |
| `include-source` | boolean | no | `true` | n/a |
| `dotnet-setversion` | boolean | no | `true` | n/a |
| `dotnet-setversion-working-directory` | string | no | `"."` | n/a |
| `dotnet-setversion-recursive` | boolean | no | `true` | n/a |
| `dotnet-setversion-project` | string | no | `""` | n/a |
| `dotnet-setversion-tool-version` | string | no | `"4.0.0"` | n/a |
| `timeout-minutes` | integer | no | `30` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the verification package artifact when true. Nothing downloads it, so the upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.

### wf-verify-release-semantic.yml

Schema: `schemas/workflow-inputs/wf-verify-release-semantic.schema.json`.

| Input | Type | Required | Default | Details |
|---|---|---|---|---|
| `runs-on` | string | no | `"ubuntu-latest"` | n/a |
| `runs-on-json` | string | no | `""` | n/a |
| `runs-on-self-hosted` | boolean | no | `false` | n/a |
| `node-version` | string | no | `"24.x"` | n/a |
| `semantic-release-version` | string | no | `"25.0.5"` | n/a |
| `extra-plugins` | string | no | `"@semantic-release/changelog@6.0.3"` | n/a |
| `allow-exec-plugin` | boolean | no | `false` | n/a |
| `timeout-minutes` | integer | no | `30` | Minimum: 1 |
| `artifact-retention-days` | integer | no | `7` | Minimum: 1<br>Maximum: 90 |
| `upload-diagnostics` | boolean | no | `true` | Uploads the diagnostics artifact when true. The upload is best-effort and never fails the job. |

Outputs: schema does not define workflow outputs.
<!-- generated:workflow-inputs:end -->

## Diagram Style

Workflow diagrams use the same Mermaid node classes throughout this catalog.
Repository nodes are blue cylinders.
Workflow, action, and tool nodes are green subroutines.
Decision and gate nodes are orange diamonds.
Artifacts are purple slanted nodes.
Workflow outputs are yellow circles.
External services and caches are gray dashed nodes.

## Private NuGet Restore Credentials

.NET workflows that restore packages accept `github-packages-auth: true` to use the job-scoped `GITHUB_TOKEN` without a stored token or `NUGET_AUTH_JSON` secret.
The action discovers existing source names only for the exact `https://nuget.pkg.github.com/<caller-owner>/index.json` endpoint in the caller's `NuGet.Config`.
It rejects lookalike hosts, other owners, duplicate effective source keys, missing matching sources, and fork pull requests.
The token is bound through a temporary host config or Docker BuildKit secret config and removed after restore.
Every caller and shared job in the workflow chain needs `packages: read`, and the package must grant the caller repository Actions access.
Use `nuget-source-config-path` when the config is outside the repository root.
Docker workflows also require `nuget-build-secret: true` and a `nuget_config` secret mount in the Dockerfile.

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

For other private feeds, .NET workflows accept optional `NUGET_AUTH_JSON` and `OP_SERVICE_ACCOUNT_TOKEN` secrets.
`NUGET_AUTH_JSON` is a versioned JSON document with one or more `sources`.
Each `name` must match a package source key in the caller repository's committed `NuGet.Config`.
The two auth methods can be combined when they describe distinct source names.
For explicit JSON credentials alone, host restore uses NuGet's `NuGetPackageSourceCredentials_{name}` environment variable convention for environment-safe names and values.
Other valid source names, including `github.com-ArkanisCorporation`, spaces, commas, and Unicode, use a temporary credentialed copy of the caller's `NuGet.Config` under `RUNNER_TEMP`.
The copy retains package source mapping and is deleted after restore.
Callers can set `nuget-source-config-path` on the setup and pack actions or `source-config-path` on the auth action when the config is outside the action's current directory tree.
Dockerfile restore uses a generated `NuGet.Config` mounted through Docker Buildx `secret-files`.
The generated Docker config is temporary secret material under `RUNNER_TEMP`.
It must not be cached, uploaded, copied into images, written to summaries, or passed through Docker build args.

Supported credential value forms:

| Value form | Meaning |
|---|---|
| literal string | Stored directly inside the caller's `NUGET_AUTH_JSON` secret. |
| `op://vault/item/field` | Resolved by `1password/load-secrets-action@v4` with `OP_SERVICE_ACCOUNT_TOKEN`. |
| `github://actor` | Resolves to the current workflow `github.actor`. |
| `github://token` | Resolves to the current workflow `github.token`. |

Example `NUGET_AUTH_JSON`:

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

Example reusable workflow call using explicit JSON credentials:

```yaml
jobs:
  dotnet-test:
    uses: ArkanisCorporation/ci/.github/workflows/wf-dotnet-test.yml@v1
    permissions:
      contents: read
      packages: read
      pull-requests: write
    with:
      solution: src/Product.slnx
    secrets:
      NUGET_AUTH_JSON: ${{ secrets.ARKANIS_NUGET_AUTH_JSON }}
      OP_SERVICE_ACCOUNT_TOKEN: ${{ secrets.OP_SERVICE_ACCOUNT_TOKEN }}
```

Container workflows require `nuget-build-secret: true` when package restore happens inside the Dockerfile.

| Symptom | Likely cause | Confirm | Fix and prevention |
|---|---|---|---|
| `github-packages-auth` reports no matching source | Caller config has no exact caller-owner GitHub Packages URL or the config path is elsewhere. | Inspect committed `NuGet.Config` source values and `nuget-source-config-path`. | Commit the exact source URL or set the config path; keep source names aligned with package source mapping. |
| GitHub Packages restore returns 401 or 403 | Token lacks package read permission or the package has not granted Actions access to the caller repository. | Check every reusable workflow caller permission layer and package Actions access settings. | Grant `packages: read` throughout the call chain and add the caller repository to package Actions access. |
| Fork pull request reports GitHub Packages auth unavailable | A private package token would be exposed to untrusted PR code. | Inspect the event's head repository and fork flag. | Run credentialed validation from a trusted branch; keep fork validation free of private feed credentials. |

```dockerfile
# syntax=docker/dockerfile:1
RUN --mount=type=secret,id=nuget_config,target=/root/.nuget/NuGet/NuGet.Config \
    dotnet restore src/Product/Product.csproj --locked-mode
```

## Private Git Submodule Checkout

`wf-dotnet-format.yml` and `wf-dotnet-test.yml` expose the same opt-in caller-checkout contract.
`checkout-submodules` is a string enum with `"false"` as the backward-compatible default, `"true"` for top-level submodules, and `"recursive"` for nested submodules.
The optional `SUBMODULES_TOKEN` is used only as the caller checkout token and otherwise falls back to `github.token`.
A caller selecting submodules must provide a least-privilege GitHub App installation token or fine-grained token with `Contents: read` access to every private repository in the selected submodule graph.
The workflows fail before .NET setup when the selected submodule checkout cannot authenticate.
Fork pull requests selecting submodules fail before checkout because Actions secrets are withheld for forks.
No workflow uses `pull_request_target` or `secrets: inherit` for this contract.

```yaml
jobs:
  format:
    uses: ArkanisCorporation/ci/.github/workflows/wf-dotnet-format.yml@v1
    permissions:
      contents: read
      packages: read
    with:
      solution: Product.slnx
      checkout-submodules: "true"
    secrets:
      SUBMODULES_TOKEN: ${{ secrets.SUBMODULES_TOKEN }}
```

Follow-up options, intentionally not part of this interface:

- A path-scoped mode when cloning all top-level submodules is unnecessarily slow or broadens repository access.
- A `checkout-fetch-depth` input when a consumer needs tags or full history.
- An SSH-key variant only if the organization standardizes deploy-key ownership and rotation.
- Immutable release-SHA workflow references instead of a mutable major tag.
- A shared preflight action to centralize mode and access diagnostics.

## .NET Format Workflow

`wf-dotnet-format.yml` validates the requested submodule mode and checks out the caller repository, optionally including submodules.
It installs .NET 10 action tooling for CleanupCode file scripts, checks out this CI platform repository for shared actions, sets up .NET, restores dependencies, optionally runs `dotnet format --verify-no-changes`, always runs JetBrains CleanupCode, writes metadata, writes a manifest, writes a summary, and uploads diagnostics.
It does not build, test, collect coverage, publish, or deploy.
The default CleanupCode profile is `Built-in: Reformat & Apply Syntax Style`.
The default exclude filter is `**/*.razor;**/*.svg;**/*.md`.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkoutInput[[Validate caller checkout inputs]]
  checkoutInput --> fork{Fork PR with submodules?}
  fork -->|yes| checkoutFailure[/Checkout remediation/]
  fork -->|no| checkout[[Checkout caller and optional submodules]]
  checkout --> tooling[[Setup .NET action tooling]]
  tooling --> platform[("CI platform checkout")]
  platform --> setup[[setup-dotnet action]]
  setup --> cache[("NuGet cache")]
  cache --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| restore[[Restore dependencies]]
  sh --> restore
  restore --> format{dotnet format?}
  format -->|yes| dotnetFormat[[dotnet format --verify-no-changes]]
  format -->|no| cleanup[[dotnet-jetbrains-cleanupcode action]]
  dotnetFormat --> cleanup
  cleanup --> diff{Git diff?}
  diff -->|yes, fail-on-diff| fail[/Diff diagnostics/]
  diff -->|no or warning| metadata[/run-metadata.json/]
  fail --> metadata
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest, run-metadata"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkoutInput,checkout,tooling,setup,validate,sh,restore,dotnetFormat,cleanup action
  class fork,preflight,format,diff decision
  class checkoutFailure,fail,metadata,manifest,summary,diagnostics artifact
  class outputs output
  class cache external
```

Preconditions:

- `solution` points to a solution or project in the caller repository.
- Lock files exist when `restore-locked-mode` is true.
- The selected runner can install or run the requested .NET SDK.
- The selected runner can install .NET 10 SDK for the CleanupCode action file script.
- Local tool restore requires `JetBrains.ReSharper.GlobalTools` in `.config/dotnet-tools.json`.
- `install-tool` requires network access to NuGet and should set `tool-version` for repeatability.
- Private submodules require `SUBMODULES_TOKEN` with `Contents: read` access when `github.token` cannot read their repositories.

Side effects:

- Writes under `artifacts/`.
- Writes CleanupCode diagnostics under `artifacts/jetbrains-cleanupcode`.
- Excludes `artifacts/**/bin/**` and `artifacts/**/obj/**` from diagnostics uploads unless `runner.debug` is enabled.
- Reads and writes NuGet dependency cache when `enable-cache` is true, unless the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Optionally configures private NuGet restore credentials from `NUGET_AUTH_JSON`.
- Uploads diagnostics with `if: always()`.
- Runs `dotnet tool restore` when local tools exist.
- Runs CleanupCode, which may modify workspace files before the Git diff gate.
- Writes changed files and the applied CleanupCode diff preview to the log and summary.
- Reports a `dotnet format` failure even when CleanupCode also fails.
- Fails when CleanupCode creates a Git diff and `fail-on-diff` is true.

## .NET Test Workflow

`wf-dotnet-test.yml` validates the requested submodule mode and checks out the caller repository, optionally including submodules.
It installs .NET 10 action tooling for coverage report file scripts, checks out this CI platform repository for shared actions, sets up the project SDK, restores dependencies, builds with a binlog, runs tests, optionally collects coverage, writes metadata, writes a manifest, writes a summary, and uploads diagnostics.
When `coverage-report` is true, it generates ReportGenerator HTML, Cobertura, Markdown, and text output from collected coverage.
When `coverage-pr-comment` is true on pull requests, it updates one coverage comment with the Markdown summary.
`test-platform` defaults to `vstest` for caller compatibility.
Callers can opt into `mtp` when their `global.json` selects `Microsoft.Testing.Platform` and their test projects reference `Microsoft.Testing.Extensions.CodeCoverage` when coverage is enabled.
The workflow uses MTP-native coverage options and discovers `*.cobertura.xml` files under the test result directory.
`test-filter` is intentionally rejected for MTP because its syntax depends on the selected test framework.
`test-settings` is an optional VSTest runsettings path, resolved relative to the caller workspace unless absolute, checked for existence, and passed as one absolute quoted argument.
MTP rejects this VSTest-specific input before executing tests.
For configuration-only runsettings, set the coverage `DataCollector` to `enabled="false"` so the workflow's explicit `--collect` enables it only when `coverage` is true.
An enabled collector in runsettings activates from `--settings` alone; `coverage: false` omits the CLI collection option and does not override caller-authored settings.
The test step always sets `VSTEST_ARTIFACTS_BASE_DIRECTORY` to `runner.temp` so the SDK can create its private per-run session directory in containers without `/run/user/<uid>`.
The SDK owns `VSTEST_ARTIFACTS_DIRECTORY`; callers do not set it.
It does not run formatting, publish, or deploy.

`test-diagnostics` defaults to false and leaves the test invocation unchanged when disabled.
When enabled, the platform wraps the existing command to sample its process subtree and available Linux cgroup v2 memory usage, peak, limit, and events every five seconds through test and collector completion.
It records visible cgroup ancestors because a parent limit can constrain a runner; unavailable interfaces are explicit gaps and do not fail tests.
On runners without Linux `/proc` or Bash 4, it records the limitation and executes the command directly; consumer-managed observations can still use the diagnostic directory.
The wrapper preserves the command's exit status, does not change concurrency, and records no process arguments or environment dumps.
Initial and final event counters distinguish pre-existing observations; cgroup peaks can predate the command, and exit 137 alone does not establish an out-of-memory kill.

Diagnostic files live under `artifacts/test-diagnostics`: `process-memory.tsv` records UTC time, phase, PID, parent PID, RSS, high-water RSS in KiB, and process name; `cgroup-memory.log` records timestamped visible scope/counter values; `process-status.log` records availability and command status.
Both VSTest and MTP receive resource sampling without native trace arguments.
The workflow exports the directory's absolute path as `TEST_DIAGNOSTICS_DIRECTORY` so consumer tests can add observations with unique filenames.
Sampling is incremental; termination of the whole runner can prevent the final snapshot.

The diagnostics switch does not collect detailed native VSTest traces.
Native traces serialize arguments and runsettings and can contain sensitive configuration; collect them only through a separate manual diagnostic command and review the contents before attaching them to a shared artifact.
The controlled mock fixture exercises aggregate diagnostics and runsettings without real credentials.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkoutInput[[Validate caller checkout inputs]]
  checkoutInput --> fork{Fork PR with submodules?}
  fork -->|yes| checkoutFailure[/Checkout remediation/]
  fork -->|no| checkout[[Checkout caller and optional submodules]]
  checkout --> tooling[[Setup .NET action tooling]]
  tooling --> platform[("CI platform checkout")]
  platform --> setup[[setup-dotnet action]]
  setup --> cache[("NuGet cache")]
  cache --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| restore[[Restore dependencies]]
  sh --> restore
  restore --> build[[Build with binlog]]
  build --> test[[Test and collect coverage]]
  test -. optional diagnostics .-> observations[/Aggregate resource samples/]
  observations --> diagnostics
  test --> coverage{coverage report?}
  coverage -->|yes| report[[dotnet-coverage-report action]]
  coverage -->|no| metadata[/run-metadata.json/]
  report --> metadata
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest, run-metadata"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkoutInput,checkout,tooling,setup,validate,sh,restore,build,test,report action
  class fork,preflight,coverage decision
  class checkoutFailure,metadata,manifest,summary,diagnostics,observations artifact
  class outputs output
  class cache external
```

Preconditions:

- `solution` points to a solution or project in the caller repository.
- Lock files exist when `restore-locked-mode` is true.
- The selected runner can install or run the requested .NET SDK.
- Coverage report generation requires .NET 10 action tooling and NuGet access for `dotnet-reportgenerator-globaltool`.
- Private submodules require `SUBMODULES_TOKEN` with `Contents: read` access when `github.token` cannot read their repositories.

Requirements:

| Requirement | Permission | Mode |
|---|---|---|
| GitHub CLI and `GH_TOKEN` for updating the pull request comment. | `pull-requests: write` | `coverage-pr-comment` |
| Coverage files matching the workflow coverage glob. | none | `coverage-report` |

Side effects:

- Writes under `artifacts/`.
- Excludes `artifacts/**/bin/**` and `artifacts/**/obj/**` from diagnostics uploads unless `runner.debug` is enabled.
- Excludes `artifacts/test-results/**` and `artifacts/coverage/**` unless `runner.debug` is enabled or the matching `upload-test-results` / `upload-coverage` input is true.
- Includes opted-in `artifacts/test-diagnostics/**` under the existing best-effort `upload-diagnostics` policy; `upload-test-results` continues to control TRX and raw Cobertura retention.
- Reads and writes NuGet dependency cache when `enable-cache` is true, unless the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Optionally configures private NuGet restore credentials from `NUGET_AUTH_JSON`.
- Uploads diagnostics with `if: always()`.
- Runs `dotnet tool restore` when local tools exist.
- Checks out this CI platform repository under `.ci/arkanis-ci`.
- May create or update one pull request comment when `coverage-pr-comment` is true.

## .NET Generated Code Workflow

`wf-setup-dotnet-generated-code.yml` checks out the caller repository.
It sets up .NET 10 action tooling, sets up the requested project SDK, restores local tools, restores dependencies, optionally builds the solution, runs generated-code commands, checks generated paths for tracked and untracked changes, writes diagnostics, writes a manifest, writes a summary, and uploads diagnostics.
It is based on CitizenId Wolverine generated handler verification.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> tooling[[Setup .NET action tooling]]
  tooling --> sdk{global.json?}
  sdk -->|yes| global[[Setup .NET from global.json]]
  sdk -->|no| version[[Setup .NET from dotnet-version]]
  global --> cache[("NuGet cache")]
  version --> cache
  cache --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| restoreTools[[Restore local .NET tools]]
  sh --> restoreTools
  restoreTools --> restore[[Restore dependencies]]
  restore --> build{build first?}
  build -->|yes| compile[[Build solution]]
  build -->|no| platform[("CI platform checkout")]
  compile --> platform
  platform --> verify[[dotnet-generated-code-diff action]]
  verify --> parallel{parallel commands?}
  parallel -->|yes| commands[[Run codegen commands in parallel]]
  parallel -->|no| serial[[Run codegen commands serially]]
  commands --> diff{Generated diff?}
  serial --> diff
  diff -->|yes, fail-on-diff| fail[/Diff diagnostics/]
  diff -->|no or warning| manifest[/artifact-manifest.json/]
  fail --> manifest
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,tooling,global,version,validate,sh,restoreTools,restore,compile,verify,commands,serial action
  class sdk,preflight,build,parallel,diff decision
  class fail,manifest,summary,diagnostics artifact
  class outputs output
  class cache external
```

Preconditions:

- `solution` points to a solution or project in the caller repository.
- `commands` contains one or more Bash commands that regenerate source.
- `generated-paths` contains repository-relative generated source paths.
- Lock files exist when `restore-locked-mode` is true.
- Parallel commands must be safe to run together when `run-commands-in-parallel` is true.

Side effects:

- Runs commands that may modify workspace files.
- Writes under `artifacts/generated-code`.
- Ignores `bin/` and `obj/` Git pathspecs and excludes uploaded `artifacts/**/bin/**` and `artifacts/**/obj/**` unless `runner.debug` is enabled.
- Reads and writes NuGet dependency cache when `enable-cache` is true, unless the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Fails when generated paths change and `fail-on-diff` is true.

Example:

```yaml
jobs:
  wolverine:
    name: CitizenId.slnx @ ${{ github.head_ref || github.ref_name }}
    uses: ArkanisCorporation/ci/.github/workflows/wf-setup-dotnet-generated-code.yml@v1
    permissions:
      contents: read
      packages: read
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      dotnet-version: 10.0.x
      solution: CitizenId.slnx
      commands: |
        dotnet run --project src/CitizenId.Host.Discord/CitizenId.Host.Discord.csproj --no-build --no-launch-profile -- codegen write
        dotnet run --project src/CitizenId.Host.Web/CitizenId.Host.Web.csproj --no-build --no-launch-profile -- codegen write
      generated-paths: |
        src/CitizenId.Host.Discord/Internal/Generated/WolverineHandlers
        src/CitizenId.Host.Web/Internal/Generated/WolverineHandlers
      run-commands-in-parallel: true
```

## Node Lint Workflow

`wf-node-lint.yml` checks out the caller repository.
It checks out this CI platform repository for the shared `setup-node` action.
It installs dependencies, runs one lint command, writes metadata, writes a manifest, writes a summary, and uploads diagnostics.
It fails when `lint-command` is empty and the selected `lint-script` is missing.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> platform[("CI platform checkout")]
  platform --> setup[[setup-node action]]
  setup --> store[("Package-manager cache")]
  store --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| lint[[Run lint]]
  sh --> lint
  lint --> metadata[/run-metadata.json/]
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest, run-metadata"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,setup,validate,sh,lint action
  class preflight decision
  class metadata,manifest,summary,diagnostics artifact
  class outputs output
  class store external
```

## Node Test Workflow

`wf-node-test.yml` checks out the caller repository.
It checks out this CI platform repository for the shared `setup-node` action.
It installs dependencies, runs one test command, writes metadata, writes a manifest, writes a summary, and uploads diagnostics.
It fails when `test-command` is empty and the selected `test-script` is missing.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> platform[("CI platform checkout")]
  platform --> setup[[setup-node action]]
  setup --> store[("Package-manager cache")]
  store --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| test[[Run tests]]
  sh --> test
  test --> metadata[/run-metadata.json/]
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest, run-metadata"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,setup,validate,sh,test action
  class preflight decision
  class metadata,manifest,summary,diagnostics artifact
  class outputs output
  class store external
```

## Node Build Workflow

`wf-node-build.yml` checks out the caller repository.
It checks out this CI platform repository for the shared `setup-node` action.
It installs dependencies, runs one build command, writes metadata, writes a manifest, writes a summary, and uploads diagnostics.
It fails when `build-command` is empty and the selected `build-script` is missing.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> platform[("CI platform checkout")]
  platform --> setup[[setup-node action]]
  setup --> store[("Package-manager cache")]
  store --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| build[[Run build]]
  sh --> build
  build --> metadata[/run-metadata.json/]
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest, run-metadata"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,setup,validate,sh,build action
  class preflight decision
  class metadata,manifest,summary,diagnostics artifact
  class outputs output
  class store external
```

## GitHub Actions Lint Workflow

`wf-lint-github-actions.yml` checks out the caller repository, sets up Python with pyflakes, sets up Node.js with npm, records toolchain versions, and runs actionlint.
Use it to replace repository-local workflow lint jobs during migration.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> python[[Set up Python and pyflakes]]
  python --> node[[Set up Node.js and npm]]
  node --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| lint[[raven-actions/actionlint]]
  sh --> lint
  lint --> summary>Step summary]
  summary --> outputs(("no workflow outputs"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,python,node,validate,sh,lint action
  class preflight decision
  class summary artifact
  class outputs output
```

Preconditions:

- Caller workflows live under `.github/workflows`.
- The selected runner can run `actions/setup-python@v7` and install pyflakes with pip.
- The selected runner can run `actions/setup-node@v6` or has Node.js 24 in the Actions tool cache.
- The selected runner can run `raven-actions/actionlint@v2`.

Side effects:

- Reads workflow YAML files.
- Reads and writes the actionlint binary cache when `enable-cache` is true.
- Records Python, pyflakes, Node.js, and npm versions in diagnostics and the step summary.
- Writes a short step summary.

Example:

```yaml
jobs:
  lint_workflows:
    name: workflows @ ${{ github.head_ref || github.ref_name }}
    uses: ArkanisCorporation/ci/.github/workflows/wf-lint-github-actions.yml@v1
    permissions:
      contents: read
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
```

## Semantic Release Verification Workflow

`wf-verify-release-semantic.yml` runs semantic-release with Node 24 in dry-run mode.
It rejects `@semantic-release/exec` unless `allow-exec-plugin` is explicitly true.
It uses `contents: write` because semantic-release verifies Git tag push authorization even in dry-run mode.
It does not bind a GitHub environment.
Callers that use production-only semantic-release plugins should pass the same pinned plugins through `extra-plugins` so dry-runs validate the production release configuration.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> node[[Setup Node.js]]
  node --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| execGate{exec plugin detected?}
  sh --> execGate
  execGate -->|yes and not allowed| reject[/Fail closed/]
  execGate -->|no or allowed| release[[semantic-release dry run]]
  release --> predicted{release predicted?}
  predicted -->|yes| outputs(("new-version, new-tag, channel"))
  predicted -->|no| noRelease(("release-published=false"))
  outputs --> diagnostics[/Release diagnostics/]
  noRelease --> diagnostics
  reject --> diagnostics
  diagnostics --> upload[/Diagnostics artifact/]
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,node,validate,sh,reject,release action
  class preflight,execGate,predicted decision
  class diagnostics,upload artifact
  class outputs,noRelease output
```

Preconditions:

- The caller grants `contents: write` so semantic-release can run its dry-run Git push authorization check.
- The caller repository contains valid semantic-release configuration.
- The selected runner can run Node.js and npm.

Side effects:

- Writes release diagnostics.
- Uploads diagnostic artifacts.
- Does not publish tags, releases, comments, packages, images, or deployments.

## Semantic Release Workflow

`wf-release-semantic.yml` runs semantic-release with Node 24 by default.
It rejects `@semantic-release/exec` unless `allow-exec-plugin` is explicitly true.
It binds the release job to `environment-name`.
It serializes release side effects per `environment-name` with `cancel-in-progress: false`.
Callers can pass pinned semantic-release plugins through `extra-plugins`, for example `semantic-release-major-tag@0.3.2` when repository config updates mutable major version tags such as `v1`.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> node[[Setup Node.js]]
  node --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| execGate{exec plugin detected?}
  sh --> execGate
  execGate -->|yes and not allowed| reject[/Fail closed/]
  execGate -->|no or allowed| release[[semantic-release action]]
  release --> published{release published?}
  published -->|yes| outputs(("new-version, new-tag, channel"))
  published -->|no| noRelease(("release-published=false"))
  outputs --> diagnostics[/Release diagnostics/]
  noRelease --> diagnostics
  reject --> diagnostics
  diagnostics --> upload[/Diagnostics artifact/]
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,node,validate,sh,reject,release action
  class preflight,execGate,published decision
  class diagnostics,upload artifact
  class outputs,noRelease output
```

Preconditions:

- The caller grants release permissions.
- The caller passes or accepts the protected release environment name.
- The caller repository contains valid semantic-release configuration.
- Release branches are protected by caller policy.

Side effects:

- May create tags, mutable major tags, releases, changelog commits, comments, or release notes depending on repository semantic-release config.
- Uploads release diagnostics.

## Release Backpropagation Workflow

`wf-release-backpropagation.yml` creates a pull request from a release branch back to the default branch.
It can approve the PR using `PR_AUTOMATION_PAT` and enable auto-merge with GitHub CLI.
It binds the backpropagation job to `environment-name` so the environment can provide `PR_AUTOMATION_PAT`.
It serializes backpropagation per `default-branch` and `release-ref-name` with `cancel-in-progress: false`.
Use it only from trusted release workflows after semantic-release publishes a version.

It first asks the GitHub compare API whether `release-ref-name` has commits that `default-branch` lacks.
When it has none, the job succeeds as a no-op: it creates no pull request, skips approval and auto-merge, and leaves `pr-url` and `pr-number` empty.
That is the normal outcome when a release is promoted by fast-forwarding the release branch and semantic-release commits nothing back, such as a configuration with only the commit-analyzer, release-notes-generator, and github plugins.
Callers that read `pr-url` must treat an empty value as nothing to merge.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> tooling[[Setup .NET action tooling]]
  tooling --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| env[["Environment-gated backpropagation job"]]
  sh --> env
  env --> platform[("CI platform checkout")]
  platform --> backprop[[release-backpropagation action]]
  backprop --> ahead{release branch ahead of default branch?}
  ahead -->|no| noop>No-op step summary, empty outputs]
  ahead -->|yes| approve{approve?}
  approve -->|yes| pat[("PR_AUTOMATION_PAT")]
  approve -->|no| pr[[Create or update PR]]
  pat --> pr
  pr --> automerge{auto-merge?}
  automerge -->|yes| merge[[Enable auto-merge]]
  automerge -->|no| summary>Step summary]
  merge --> summary
  summary --> outputs(("pr-url, pr-number"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,tooling,validate,sh,env,resolve,backprop,pr,merge action
  class preflight,ahead,approve,automerge decision
  class summary,noop artifact
  class outputs output
  class pat external
```

Preconditions:

- `new-version` is the semantic version that was published.
- `release-ref-name` is the release branch to merge back.
- `default-branch` is the target branch.
- `approve` requires `PR_AUTOMATION_PAT` from `environment-name` or the caller secret mapping, unless the run is a no-op.
- The selected runner has GitHub CLI and .NET 10 SDK.

Side effects:

- Reads the compare API for `default-branch...release-ref-name`.
- May create a pull request.
- May approve the pull request with the automation token.
- May enable auto-merge.
- Does none of the three when the release branch has nothing to merge back.

Example:

```yaml
jobs:
  release_backpropagation:
    name: ${{ needs.release.outputs.new-version }} @ ${{ github.event.repository.default_branch }}
    uses: ArkanisCorporation/ci/.github/workflows/wf-release-backpropagation.yml@v1
    permissions:
      contents: write
      pull-requests: write
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      environment-name: release-backpropagation
      new-version: ${{ needs.release.outputs.new-version }}
      release-ref-name: ${{ github.ref_name }}
      default-branch: ${{ github.event.repository.default_branch }}
      auto-merge: true
    secrets:
      PR_AUTOMATION_PAT: ${{ secrets.PR_AUTOMATION_PAT }}
```

## NuGet Publish Verification Workflow

`wf-verify-publish-nuget.yml` restores and packs one project without publishing it.
It uses read-only repository permissions and never requests NuGet secrets or OIDC.
It runs `dotnet-setversion` before packing by default so package assemblies and package metadata use the same release version.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> dotnet[[Setup .NET]]
  dotnet --> cache{enable cache?}
  cache -->|yes| nugetCache[("NuGet cache")]
  cache -->|no| validate[[Validate runner contract]]
  nugetCache --> validate
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| inputs[[Validate package inputs]]
  sh --> inputs
  inputs --> restore[[Restore package project]]
  restore --> stamp{dotnet-setversion?}
  stamp -->|yes| platform[("CI platform checkout")]
  platform --> setversion[[dotnet-setversion action]]
  stamp -->|no| pack[[Pack package]]
  setversion --> pack
  pack --> verify[[Verify package output]]
  verify --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> packages[/Package artifacts/]
  manifest --> outputs(("artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,dotnet,validate,sh,inputs,restore,setversion,pack,verify action
  class cache,preflight,stamp decision
  class manifest,summary,packages artifact
  class outputs output
  class nugetCache external
```

Preconditions:

- The project is packable.
- `version` is the semantic version to pack.
- `version` must be bare SemVer without a leading `v` when `dotnet-setversion` is true.

Side effects:

- Creates packages under `artifacts/nuget`.
- Reads and writes NuGet dependency cache when `enable-cache` is true, unless the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Checks out this CI platform repository under `.ci/arkanis-ci` for the `dotnet-pack-nuget` action.
- The pack action modifies matched `.csproj` files before packing when `dotnet-setversion` is true.
- Does not publish packages.

## NuGet Publish Workflow

`wf-publish-nuget.yml` restores and packs one project.
It delegates packaging to `dotnet-pack-nuget` and package pushes to `dotnet-publish-nuget`.
It publishes packages from environment-gated jobs with NuGet Trusted Publishing or API-key fallback.
Use the composite action caller pattern below when NuGet Trusted Publishing must match the consumer repository workflow file.
Trusted Publishing resolves the NuGet profile or organization from `nuget-user`, then caller secret `NUGET_USER`, then caller configuration variable `NUGET_USER`.
Prefer `nuget-user` or a repository, organization, or environment configuration variable because NuGet profile and organization names are normally not secret.
Use the secret fallback only when a caller deliberately treats the NuGet owner as sensitive.
Caller workflow `env` values are not passed into reusable workflows.
It can use `NUGET_API_KEY` when `trusted-publishing` is false.
It runs `dotnet-setversion` before packing by default so package assemblies and package metadata use the same release version.
It exposes `include-symbols` and `include-source` as independent package options.
When `include-symbols` is true, workflows pass `--include-symbols` and `-p:SymbolPackageFormat=snupkg` to `dotnet pack`.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> platformPack[("CI platform checkout")]
  platformPack --> packAction[[dotnet-pack-nuget]]
  packAction --> dotnet[[Setup .NET]]
  dotnet --> cache{enable cache?}
  cache -->|yes| nugetCache[("NuGet cache")]
  cache -->|no| pack[[Restore, stamp, and pack]]
  nugetCache --> pack
  pack --> verify[[Verify package output]]
  verify --> packageArtifact[/Package artifact/]
  packageArtifact --> auth{trusted publishing?}
  auth -->|yes| envOidc[["Environment-gated OIDC publish job"]]
  auth -->|no| envApi[["Environment-gated API-key publish job"]]
  envOidc --> nugetUser[[Resolve nuget-user, NUGET_USER secret, or NUGET_USER variable]]
  nugetUser --> oidc[[NuGet/login OIDC]]
  oidc --> platformPublish[("CI platform checkout")]
  platformPublish --> publishAction[[dotnet-publish-nuget]]
  envApi --> apiKey[("NUGET_API_KEY")]
  apiKey --> platformPublish
  publishAction --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> outputs(("artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platformPack,platformPublish repo
  class checkout,packAction,dotnet,pack,verify,envOidc,envApi,nugetUser,oidc,publishAction action
  class cache,auth decision
  class packageArtifact,manifest,summary artifact
  class outputs output
  class nugetCache,apiKey external
```

Preconditions:

- The project is packable.
- `version` is the semantic version to pack.
- `version` must be bare SemVer without a leading `v` when `dotnet-setversion` is true.
- Trusted Publishing requires a nuget.org policy that matches the workflow requesting the OIDC token.
- Trusted Publishing requires a NuGet profile or organization name from `nuget-user`, caller secret `NUGET_USER`, or caller variable `NUGET_USER`.
- API-key fallback requires the `NUGET_API_KEY` secret.
- Production publication binds the publish job to `environment-name`.

Side effects:

- Creates packages under `artifacts/nuget`.
- Reads and writes NuGet dependency cache when `enable-cache` is true, unless the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Checks out this CI platform repository under `.ci/arkanis-ci` for the pack and publish composite actions.
- The pack action modifies matched `.csproj` files before packing when `dotnet-setversion` is true.
- Publishes packages from the selected environment-gated publish job.

## NuGet Trusted Publishing Caller Pattern

Use a caller-owned protected publish job when nuget.org policy ownership must match the consumer repository workflow file.
Call `dotnet-pack-nuget` first, then run `NuGet/login`, then pass the login output directly to `dotnet-publish-nuget`.
Keep those steps in the same protected job so the temporary API key never crosses a job or workflow boundary.
Do not pass the temporary API key through job outputs, workflow outputs, artifacts, caches, or summaries.

Example:

```yaml
jobs:
  publish_nuget:
    name: NuGet
    if: ${{ needs.release.outputs.new-version != '' }}
    needs: release
    runs-on: ubuntu-latest
    environment: nuget
    permissions:
      contents: read
      id-token: write
    steps:
      - name: Checkout
        uses: actions/checkout@v7

      - name: Pack package
        uses: ArkanisCorporation/ci/.github/actions/dotnet-pack-nuget@v1
        with:
          project: src/Library/Library.csproj
          version: ${{ needs.release.outputs.new-version }}
          dotnet-setversion-working-directory: src/Library

      - name: NuGet login
        id: nuget-login
        uses: NuGet/login@v1
        with:
          user: arkanis

      - name: Push packages
        uses: ArkanisCorporation/ci/.github/actions/dotnet-publish-nuget@v1
        with:
          api-key: ${{ steps.nuget-login.outputs.NUGET_API_KEY }}
          package-directory: artifacts/nuget
```

## Matrix Caller Patterns

GitHub Actions supports `strategy.matrix` on jobs that call reusable workflows.
Use this when one release should fan out to independent packages, images, verification targets, or deployment targets.
Put target-specific values in `matrix.include` when each target needs a different project file, Dockerfile, image name, working directory, or environment.
Pass those values through `with` to the called workflow.
Set `fail-fast: false` for publish fan-out so one failed target does not cancel unrelated publish jobs.
Do not aggregate matrix reusable-workflow outputs directly.
Use the package, metadata, manifest, or deployment artifacts when a downstream job needs all matrix results.

Container image matrix example:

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
          - target: bot
            image: ghcr.io/arkaniscorporation/example-bot
            dockerfile: src/Bot/Dockerfile
            version-working-directory: src/Bot
          - target: gateway
            image: ghcr.io/arkaniscorporation/example-gateway
            dockerfile: src/Gateway/Dockerfile
            version-working-directory: src/Gateway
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

NuGet package matrix example:

```yaml
jobs:
  publish_packages:
    name: NuGet - ${{ matrix.package }}
    if: ${{ needs.release.outputs.new-version != '' }}
    needs: release
    runs-on: ${{ vars.RUNNER_DEFAULT || 'ubuntu-latest' }}
    environment: publish-nuget
    strategy:
      fail-fast: false
      matrix:
        include:
          - package: core
            project: src/Core/Core.csproj
            version-working-directory: src/Core
          - package: contracts
            project: src/Contracts/Contracts.csproj
            version-working-directory: src/Contracts
          - package: client
            project: src/Client/Client.csproj
            version-working-directory: src/Client
    permissions:
      contents: read
      id-token: write
    steps:
      - name: Checkout
        uses: actions/checkout@v7

      - name: Pack package
        uses: ArkanisCorporation/ci/.github/actions/dotnet-pack-nuget@v1
        with:
          project: ${{ matrix.project }}
          version: ${{ needs.release.outputs.new-version }}
          dotnet-setversion-working-directory: ${{ matrix.version-working-directory }}

      - name: NuGet login
        id: nuget-login
        uses: NuGet/login@v1
        with:
          user: ${{ vars.NUGET_USER }}

      - name: Publish package
        uses: ArkanisCorporation/ci/.github/actions/dotnet-publish-nuget@v1
        with:
          api-key: ${{ steps.nuget-login.outputs.NUGET_API_KEY }}
          package-directory: artifacts/nuget
```

Set `NUGET_USER` as a caller repository, organization, or `publish-nuget` environment configuration variable to share one NuGet owner across matrix children.
Use separate jobs or matrix entries when packages need different nuget.org policy owners or environments.

The same pattern applies to `wf-verify-publish-container-dotnet.yml`, `wf-verify-publish-nuget.yml`, verification workflows, and deployment workflows when each matrix child can run independently.
For deployment matrices, keep `environment-name`, namespaces, concurrency policy, and rollback ownership explicit per target.

## .NET Container Publish Verification Workflow

`wf-verify-publish-container-dotnet.yml` stamps .NET project versions, then builds with Docker Buildx without pushing.
It uses read-only repository permissions.
It disables SBOM and provenance emission so verification does not need OIDC or attestation permissions.
By default it uses a generated `type=gha` BuildKit cache when `enable-cache` is true and both `cache-from` and `cache-to` are empty.
Set `enable-cache` to false for cold image-build validation or runners without GitHub cache service access.
Set `cache-from` and `cache-to` when the caller needs registry cache, remote BuildKit portability, or a dedicated cache scope.
It serializes registry writes per `environment-name`, `registry`, and `image` with `cancel-in-progress: false`.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> validate[[Validate runner contract]]
  validate --> inputs[[Validate publish inputs]]
  inputs --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| builder{remote BuildKit?}
  sh --> builder
  builder -->|yes| remote[[Set up remote Buildx]]
  builder -->|no| local[[Set up Docker Buildx]]
  remote --> platform[("CI platform checkout")]
  local --> platform
  platform --> setversion[[dotnet-setversion action]]
  setversion --> tags[[Resolve image tags]]
  tags --> args[[Resolve Docker build args]]
  args --> cache[[Resolve BuildKit cache]]
  cache --> build[[docker/build-push-action build only]]
  build --> metadata[/Buildx metadata/]
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> upload[/Container metadata artifact/]
  manifest --> outputs(("metadata, artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,validate,inputs,sh,remote,local,setversion,tags,args,cache,build action
  class preflight,builder decision
  class metadata,manifest,summary,upload artifact
  class outputs output
```

Preconditions:

- The runner can run Docker Buildx or reach the configured remote BuildKit endpoint.
- `version` is a required bare SemVer value without a leading `v`.
- `version-working-directory` contains .NET project files unless `version-recursive` is false and `version-project` is set.

Side effects:

- Builds container layers without pushing them.
- Reads and writes BuildKit cache when `enable-cache` is true.
- Checks out this CI platform repository under `.ci/arkanis-ci`.
- Optionally passes a generated NuGet config to Docker Buildx through `secret-files` when `nuget-build-secret` is true.
- Modifies matched `.csproj` files before Docker Buildx runs.
- Passes Docker build args to BuildKit; never put secrets in `build-args`.

## .NET Container Publish Workflow

`wf-publish-container-dotnet.yml` stamps .NET project versions, then uses Docker Buildx.
It supports GitHub-hosted Docker, self-hosted Docker, and remote BuildKit endpoints.
It always runs the `dotnet-setversion` composite action before Docker Buildx.
It appends a non-secret `VERSION=<version>` Docker build argument unless `build-args` already defines `VERSION`.
`version` is always the bare semantic version, such as `1.2.3`.
`version-tag` is only for image tags and may use the release tag form, such as `v1.2.3`.
`version-channel` adds both the raw channel tag and, by default, a `<channel>-latest` tag.
Use `extra-tags` for additional mutable tags such as `latest`.
By default it uses a generated `type=gha` BuildKit cache when `enable-cache` is true and both `cache-from` and `cache-to` are empty.
Set `enable-cache` to false for cold image-build validation or runners without GitHub cache service access.
Set `cache-from` and `cache-to` when the caller needs registry cache, remote BuildKit portability, or a dedicated cache scope.

Requirements:

| Requirement | Permission | Mode |
|---|---|---|
| Caller repository checkout and platform action checkout. | `contents: read` | always |
| Registry write token for pushed images. | `packages: write` for GHCR, or registry-specific write scope | always |
| Provenance metadata and attestations. | `id-token: write`<br>`attestations: write` | `provenance` or `sbom` |

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> validate[[Validate runner contract]]
  validate --> inputs[[Validate publish inputs]]
  inputs --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| builder{remote BuildKit?}
  sh --> builder
  builder -->|yes| remote[[Set up remote Buildx]]
  builder -->|no| local[[Set up Docker Buildx]]
  remote --> platform[("CI platform checkout")]
  local --> platform
  platform --> setversion[[dotnet-setversion action]]
  setversion --> tags
  tags --> args[[Resolve Docker build args]]
  args --> cache[[Resolve BuildKit cache]]
  cache --> envGate[["Environment-gated publish job"]]
  envGate --> registry[("Container registry")]
  registry --> build[[docker/build-push-action push]]
  build --> metadata[/Buildx metadata/]
  build --> digest(("digest"))
  metadata --> manifest[/artifact-manifest.json/]
  digest --> manifest
  manifest --> summary>Step summary]
  summary --> upload[/Container metadata artifact/]
  manifest --> outputs(("digest, metadata, artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller,platform repo
  class checkout,validate,inputs,sh,remote,local,setversion,tags,args,cache,envGate,build action
  class preflight,builder decision
  class metadata,manifest,summary,upload artifact
  class digest,outputs output
  class registry external
```

Preconditions:

- The runner can run Docker Buildx or reach the configured remote BuildKit endpoint.
- Registry credentials are available.
- Production publication binds the publish job to `environment-name`.
- `version` is a required bare SemVer value without a leading `v`.
- `version-working-directory` contains .NET project files unless `version-recursive` is false and `version-project` is set.
- Version stamping requires Bash, network access to restore actions/tool packages, and called-workflow `job` metadata support from reusable workflows.
- `extra-tags` accepts newline-delimited bare tag names or full image references.

Side effects:

- Builds container layers before pushing them.
- Reads and writes BuildKit cache when `enable-cache` is true.
- Pushes registry tags.
- May create mutable channel tags, channel-latest tags, and extra tags when configured.
- Checks out this CI platform repository under `.ci/arkanis-ci`.
- Optionally passes a generated NuGet config to Docker Buildx through `secret-files` when `nuget-build-secret` is true.
- Modifies matched `.csproj` files before Docker Buildx runs.
- Passes Docker build args to BuildKit; never put secrets in `build-args`.
- Emits a digest output for downstream deploys.

Example:

```yaml
jobs:
  publish_web:
    name: ${{ needs.release.outputs.new-tag || needs.release.outputs.new-version }} @ ghcr.io
    uses: ArkanisCorporation/ci/.github/workflows/wf-publish-container-dotnet.yml@v1
    permissions:
      contents: read
      packages: write
      id-token: write
      attestations: write
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
      image: ghcr.io/arkaniscorporation/example-web
      context: .
      dockerfile: src/Web/Dockerfile
      version: ${{ needs.release.outputs.new-version }}
      version-tag: ${{ needs.release.outputs.new-tag }}
      version-channel: ${{ needs.release.outputs.new-channel }}
      extra-tags: |
        latest
      environment-name: container
    secrets:
      REGISTRY_TOKEN: ${{ secrets.GITHUB_TOKEN }}
```

## Generic Container Publish Verification Workflow

`wf-verify-publish-container-generic.yml` builds any caller Dockerfile with Docker Buildx without pushing.
Audience: consumers.
It is the .NET verification workflow without .NET stamping or NuGet credentials: it modifies no caller files and installs no SDK.
The release version reaches the build only as the `version-build-arg` Docker build argument (default `VERSION`); an empty `version-build-arg` disables it and a same-named entry in `build-args` wins.
`target` selects a Dockerfile stage.
It uses read-only repository permissions and disables SBOM and provenance emission.
Cache and BuildKit selection behave exactly like the .NET workflows.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> validate[[Validate runner contract]]
  validate --> inputs[[Validate version and version-build-arg]]
  inputs --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| builder{remote BuildKit?}
  sh --> builder
  builder -->|yes| remote[[Set up remote Buildx]]
  builder -->|no| local[[Set up Docker Buildx]]
  remote --> tags[[Resolve image tags]]
  local --> tags
  tags --> args[[Resolve build args incl. VERSION]]
  args --> cache[[Resolve BuildKit cache]]
  cache --> build[[docker/build-push-action build only]]
  build --> metadata[/Buildx metadata/]
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> upload[/Container metadata artifact/]
  manifest --> outputs(("metadata, artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,validate,inputs,sh,remote,local,tags,args,cache,build action
  class preflight,builder decision
  class metadata,manifest,summary,upload artifact
  class outputs output
```

Preconditions:

- The runner can run Docker Buildx or reach the configured remote BuildKit endpoint.
- `version` is a required bare version without a leading `v`.
- The Dockerfile declares `ARG <version-build-arg>` where it needs the version.

Side effects:

- Builds container layers without pushing them.
- Reads and writes BuildKit cache when `enable-cache` is true (import only on a remote BuildKit).
- Passes Docker build args to BuildKit; never put secrets in `build-args`.

## Generic Container Publish Workflow

`wf-publish-container-generic.yml` publishes an OCI image from any caller Dockerfile through Docker Buildx.
Audience: consumers and release managers.
Use it for Rust, Go, or any non-.NET image; use the .NET container publish workflow when `.csproj` versions must be stamped.
Tags: `sha-<12-char sha>` always, plus `version-tag`, `version-channel`, `<channel>-latest` (with `channel-latest`), and `extra-tags` when set.
The release version reaches the build only as the `version-build-arg` Docker build argument (default `VERSION`). Rust consumers expose it to rustc in the Dockerfile, for example:

```dockerfile
ARG VERSION=0.0.0-dev
ENV APP_VERSION=${VERSION}
RUN cargo build --release --locked
```

and read it with `option_env!("APP_VERSION")`. Nothing is committed back to the repository.
Buildx provenance (`provenance`, default `mode=max`) and SBOM (`sbom`, default `true`) attestations are attached to the pushed image index.
The publish job binds `environment-name` and serializes per environment, registry, and image with `cancel-in-progress: false`.

Requirements:

| Requirement | Permission | Mode |
|---|---|---|
| Caller repository checkout. | `contents: read` | always |
| Registry write token for pushed images. | `packages: write` for GHCR, or registry-specific write scope | always |

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> validate[[Validate runner contract]]
  validate --> inputs[[Validate version and version-build-arg]]
  inputs --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| builder{remote BuildKit?}
  sh --> builder
  builder -->|yes| remote[[Set up remote Buildx]]
  builder -->|no| local[[Set up Docker Buildx]]
  remote --> tags[[Resolve image tags]]
  local --> tags
  tags --> args[[Resolve build args incl. VERSION]]
  args --> cache[[Resolve BuildKit cache]]
  cache --> envGate[["Environment-gated publish job"]]
  envGate --> registry[("Container registry")]
  registry --> build[[docker/build-push-action push with provenance and SBOM]]
  build --> metadata[/Buildx metadata/]
  build --> digest(("digest"))
  metadata --> manifest[/artifact-manifest.json/]
  digest --> manifest
  manifest --> summary>Step summary]
  summary --> upload[/Container metadata artifact/]
  manifest --> outputs(("digest, metadata, artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,validate,inputs,sh,remote,local,tags,args,cache,envGate,build action
  class preflight,builder decision
  class metadata,manifest,summary,upload artifact
  class digest,outputs output
  class registry external
```

Preconditions:

- The runner can run Docker Buildx or reach the configured remote BuildKit endpoint.
- Registry credentials are available (`REGISTRY_TOKEN`, default `github.token`).
- `version` is a required bare version without a leading `v`.

Side effects:

- Pushes registry tags, including mutable channel, channel-latest, and extra tags when configured.
- Reads and writes BuildKit cache when `enable-cache` is true.
- Emits a digest output for downstream deploys.

Failure modes:

| Symptom | Likely cause | Fix |
|---|---|---|
| `version must be a bare semantic version without leading v` | Tag-form release output passed to `version`. | Pass `new-version` to `version` and `new-tag` to `version-tag`. |
| Binary reports `0.0.0-dev` | Dockerfile lacks `ARG VERSION` in the build stage, or declares it before `FROM`. | Re-declare the `ARG` inside the stage that compiles. |
| `denied: permission_denied` on push | Caller job did not grant `packages: write`, or the package is not linked to the repository. | Grant `packages: write`; link the GHCR package to the repository. |

Example:

```yaml
jobs:
  publish_image:
    name: ${{ needs.release.outputs.new-tag }} @ ghcr.io
    if: ${{ needs.release.outputs.new-version != '' }}
    needs: release
    uses: ArkanisCorporation/ci/.github/workflows/wf-publish-container-generic.yml@v1
    permissions:
      contents: read
      packages: write
    with:
      runs-on: ${{ vars.RUNNER_DEFAULT || 'daedalus' }}
      runs-on-self-hosted: true
      image: ghcr.io/arkaniscorporation/example-rust-service
      dockerfile: Dockerfile
      version: ${{ needs.release.outputs.new-version }}
      version-tag: ${{ needs.release.outputs.new-tag }}
      extra-tags: |
        latest
      environment-name: container
```

## Rust Check Workflow

`wf-rust-check.yml` verifies a Cargo workspace without running tests.
Audience: consumers.
It installs the toolchain from the caller's `rust-toolchain.toml` (or `rust-toolchain`) in `working-directory` and fails when neither exists.
It runs `cargo fmt --all --check`, then `cargo clippy <clippy-arguments> -- -D warnings`, then `cargo deny check`; each step can be switched off, and all enabled steps run so one failure does not hide another.
`-D warnings` is always appended; `clippy-arguments` (default `--workspace --all-targets --all-features --locked`) only selects what clippy checks.
cargo-deny installs from a prebuilt binary (`taiki-e/install-action`, `fallback: none`).
`sqlx-offline: true` exports `SQLX_OFFLINE=true` to clippy so sqlx query macros use committed `.sqlx/` metadata.
`sqlx-prepare-check: true` adds a second job that runs on the runner, starts a throwaway Postgres (`sqlx-postgres-image`) with `docker run` under a run-scoped name and a Docker-chosen host port, waits for it over TCP (60 seconds at most), applies `sqlx-migrations-source` when set, runs `cargo sqlx prepare --check <sqlx-prepare-arguments>`, and removes the container in an `always()` step. When the runner is itself a container (`/.dockerenv`), Postgres is reached through the default bridge gateway, otherwise on `127.0.0.1`, so this works on hosted runners and on Docker-out-of-Docker runners such as `daedalus`. No job or service containers are used: they fail on container runners. sqlx-cli installs through `cargo binstall` with the compile strategy disabled. `sqlx-container-image` is deprecated and ignored; passing a non-default value only logs a warning.
Diagnostics uploads are best-effort ([artifacts.md](artifacts.md#best-effort-and-required-uploads)).
Caching uses `Swatinem/rust-cache` when `enable-cache` is true; see [caching.md](caching.md#rust).

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> validate[[Validate runner contract and toolchain file]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| toolchain[[setup-rust-toolchain from rust-toolchain.toml]]
  sh --> toolchain
  toolchain --> cache[("rust-cache")]
  cache --> tools[[install-action cargo-deny]]
  tools --> fmt[[cargo fmt --check]]
  fmt --> clippy[[cargo clippy -D warnings]]
  clippy --> deny[[cargo deny check]]
  deny --> metadata[/run-metadata.json/]
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest, run-metadata"))
  validate --> sqlxGate{sqlx-prepare-check?}
  sqlxGate -->|yes| pg[("docker run Postgres, bridge gateway in containers")]
  pg --> sqlx[[sqlx job: migrate, prepare --check, remove container]]
  sqlx --> diagnostics
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,validate,sh,toolchain,tools,fmt,clippy,deny,sqlx action
  class preflight,sqlxGate decision
  class metadata,manifest,summary,diagnostics artifact
  class outputs output
  class cache,pg external
```

Preconditions:

- `working-directory` contains `Cargo.toml` and `rust-toolchain.toml` (or `rust-toolchain`); the toolchain file should list `rustfmt` and `clippy` components (the workflow adds them either way).
- `deny.toml` exists when `cargo-deny` is true.
- With `sqlx-prepare-check`, the runner has the `docker` CLI and a reachable Docker daemon, and `.sqlx/` is committed.

Side effects:

- Restores and saves the Rust build cache when `enable-cache` is true.
- Installs rustup on runners that lack it.
- Starts a throwaway Postgres container only when `sqlx-prepare-check` is true.

Failure modes:

| Symptom | Likely cause | Fix |
|---|---|---|
| `rust-toolchain.toml (or rust-toolchain) is required` | No toolchain file in `working-directory`. | Commit a pinned `rust-toolchain.toml`. |
| install-action fails with an unsupported version | `cargo-deny-version` has no prebuilt binary for the runner. | Pick a released version; never fall back to source builds. |
| clippy fails on `--locked` | `Cargo.lock` out of date. | Run `cargo update -w` locally and commit the lockfile. |
| sqlx job: `prepare --check` reports changed queries | `.sqlx/` not regenerated after a query change. | Run `cargo sqlx prepare --workspace` and commit `.sqlx/`. |
| sqlx job: `cargo binstall` fails | No prebuilt sqlx-cli for that version. | Bump `sqlx-cli-version` to a version quickinstall publishes, or disable the check. |
| sqlx job: `sqlx-cli ... is already installed` then `no such command: sqlx` | Caller pinned a release from before ARK-701: rust-cache deleted the binary on a persistent runner but cargo's install record stayed. | Move to the current `@v1`, which installs with `--force`. |
| sqlx job: `needs a reachable Docker daemon` | Runner has no Docker. | Run on a runner with Docker, or disable the check. |
| sqlx job: `Postgres did not accept TCP connections within 60 seconds` | Image pull or start too slow, or the port is not reachable. | Check the printed container logs; on container runners confirm the bridge gateway is reachable. |
| sqlx job: `OCI runtime exec failed: ... /__e/node24/bin/node` | Caller pinned a release from before ARK-693 that used a job container. | Move to the current `@v1`. |

## Rust Test Workflow

`wf-rust-test.yml` runs `cargo nextest run --profile <nextest-profile> <nextest-arguments>`.
Audience: consumers.
The default profile is `ci`; define it in `.config/nextest.toml` (for example `fail-fast = false`, `retries = 1`, and `[profile.ci.junit]` to emit a JUnit report).
The default arguments are `--workspace --all-features --locked`.
cargo-nextest installs from a prebuilt binary (`taiki-e/install-action`, `fallback: none`).
`require-docker: true` runs `docker info` before compiling so testcontainers suites fail in seconds when no daemon is reachable.
`sqlx-offline: true` exports `SQLX_OFFLINE=true`.
When the profile writes JUnit, the report is copied to `artifacts/test-results/`.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> validate[[Validate runner contract and toolchain file]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| dockerGate{require-docker?}
  sh --> dockerGate
  dockerGate -->|yes| docker[[docker info]]
  dockerGate -->|no| toolchain[[setup-rust-toolchain from rust-toolchain.toml]]
  docker --> toolchain
  toolchain --> cache[("rust-cache")]
  cache --> tools[[install-action cargo-nextest]]
  tools --> test[[cargo nextest run]]
  test --> junit[/JUnit report/]
  junit --> metadata[/run-metadata.json/]
  metadata --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> diagnostics[/Diagnostics artifact/]
  manifest --> outputs(("artifact-manifest, run-metadata"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,validate,sh,docker,toolchain,tools,test action
  class preflight,dockerGate decision
  class junit,metadata,manifest,summary,diagnostics artifact
  class outputs output
  class cache external
```

Preconditions:

- `working-directory` contains `Cargo.toml` and `rust-toolchain.toml` (or `rust-toolchain`).
- The nextest profile exists in `.config/nextest.toml` unless it is `default`.
- Integration tests that start containers need a Docker daemon; set `require-docker: true`.

Side effects:

- Restores and saves the Rust build cache when `enable-cache` is true.
- Test code may start containers on the runner's Docker daemon.

Failure modes:

| Symptom | Likely cause | Fix |
|---|---|---|
| `require-docker is true but no Docker daemon is reachable` | Runner has no Docker or socket access. | Use a runner with the `docker` capability, or a hosted Ubuntu runner. |
| `profile "ci" not found` | `.config/nextest.toml` lacks `[profile.ci]`. | Add the profile or pass `nextest-profile: default`. |
| sqlx macro errors about `DATABASE_URL` | `sqlx-offline` false and no database. | Set `sqlx-offline: true` and commit `.sqlx/`. |

## Rust Caller Pattern

A MentionBot-shaped repository (Cargo workspace, committed `.sqlx/`, testcontainers) verifies pull requests with both Rust workflows:

```yaml
jobs:
  rust-check:
    name: rust check @ ${{ github.head_ref || github.ref_name }}
    uses: ArkanisCorporation/ci/.github/workflows/wf-rust-check.yml@v1
    permissions:
      contents: read
    with:
      runs-on: ${{ vars.RUNNER_DEFAULT || 'daedalus' }}
      runs-on-self-hosted: true
      sqlx-offline: true
      sqlx-prepare-check: true
      sqlx-migrations-source: crates/mentionbot-db/migrations

  rust-test:
    name: rust test @ ${{ github.head_ref || github.ref_name }}
    uses: ArkanisCorporation/ci/.github/workflows/wf-rust-test.yml@v1
    permissions:
      contents: read
    with:
      runs-on: ${{ vars.RUNNER_DEFAULT || 'daedalus' }}
      runs-on-self-hosted: true
      sqlx-offline: true
      require-docker: true
```

## Aspire Kubernetes Deploy Verification Workflow

`wf-verify-deploy-k8s-aspire.yml` validates Aspire deployment inputs and tool availability without applying cluster changes.
The optional `source-ref` selects the caller repository checkout independently of the workflow invocation commit.
Omission preserves existing checkout behavior; callers authorize the selected ref before passing deployment credentials.
Use a previously validated full commit SHA for production so configuration and migrations match the selected images.
It does not bind a GitHub environment or read `KUBE_CONFIG`.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller at selected source-ref or triggering commit]]
  checkout --> dotnet[[Setup .NET]]
  dotnet --> cache{enable cache?}
  cache -->|yes| nugetCache[("NuGet cache")]
  cache -->|no| tools[[Restore local .NET tools]]
  nugetCache --> tools
  tools --> kubectl[[Setup kubectl]]
  kubectl --> helm[[Setup Helm]]
  helm --> validate[[Validate runner contract]]
  validate --> preflight{self-hosted?}
  preflight -->|yes| sh[[Self-hosted preflight]]
  preflight -->|no| inputs[[Validate deployment inputs]]
  sh --> inputs
  inputs --> manifest[/artifact-manifest.json/]
  manifest --> summary>Step summary]
  summary --> upload[/Verification artifact/]
  manifest --> outputs(("artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,dotnet,tools,kubectl,helm,validate,sh,inputs action
  class cache,preflight decision
  class manifest,summary,upload artifact
  class outputs output
  class nugetCache external
```

Preconditions:

- The AppHost project exists.
- The target namespace is a valid Kubernetes namespace.
- The selected runner can install .NET, kubectl, and Helm.

Side effects:

- Reads and writes NuGet dependency cache when `enable-cache` is true, unless the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Writes a verification manifest.
- Does not configure kube credentials, create namespaces, deploy, or use GitHub environments.

## Aspire Kubernetes Deploy Workflow

`wf-deploy-k8s-aspire.yml` deploys with `dotnet tool run aspire -- deploy`.
The optional `source-ref` selects the caller repository checkout independently of the workflow invocation commit.
Omission preserves existing checkout behavior; callers authorize the selected ref before passing deployment credentials.
Use a previously validated full commit SHA for production so configuration and migrations match the selected images.
It accepts an optional `KUBE_CONFIG` secret.
If `KUBE_CONFIG` is omitted, the runner must already have a valid kube context.
It logs into GHCR before checkout and tool setup so Aspire deployment can push or pull registry content with the job token.
It serializes deployments per `environment-name` and `kubernetes-namespace` with `cancel-in-progress: false`.

A failed deployment does not leave the environment broken ([ADR-0010](adr/0010-deploy-rollback-guard.md), [deployments.md](deployments.md#rollback)).
`aspire deploy` runs `helm upgrade --install --wait` with a closed argument list, so the `helm-release-guard` action works around it:

- Before the deploy it records the release's revisions and rolls back a release a cancelled run left in a `pending-*` state.
- During the deploy a `helm` shim, on `PATH` for that step only, appends `--timeout <rollout-timeout>` to `helm upgrade`. Helm's default is 5 minutes. For a server-side release it also appends `--force-conflicts`, so a field changed by hand on the cluster is overwritten by the chart instead of failing the deployment.
- After a successful deploy it verifies every Deployment rollout. A Deployment that is not rolled out counts as a failed deployment.
- After a verified deploy, and only then, it runs the chart's suspended `schema-confirm` CronJob as a Job, once no object in the namespace still carries an older release's images ([schema confirm hook](deployments.md#schema-confirm-hook)). Old pods still terminating after the rollout are waited out for at most three minutes. The consumer's migrator may then apply its deferred contract migrations. A trace of an older release, or a check that cannot run, blocks it with a warning and the job stays green; a failed or timed-out Job fails the job but leaves the outcome `deployed` and rolls nothing back. A chart without the CronJob sees only `schema-confirm: not-found`.
- After a failed deploy it collects diagnostics, rolls the release back to the last deployed revision, runs the failed release's `schema-rollback` Job, and verifies again. The CronJob behind that Job may be a Helm `pre-install,pre-upgrade` hook (recommended) or an ordinary chart resource. The Job's containers receive `ARKANIS_DEPLOY_STARTED_AT`, and the hook must leave schema changes recorded before that instant alone ([contract](deployments.md#arkanis_deploy_started_at)).

The job fails whenever the deployment failed, including when the rollback restored the environment.
All of this is the default: callers that pass none of `helm-release-name`, `rollout-timeout`, `rollback-on-failure`, `schema-rollback-cronjob`, and `schema-confirm-cronjob` get it.

`exclusive: true` (default `false`) is for the release whose schema change the previous version cannot tolerate, and causes downtime ([Rolling versus exclusive](deployments.md#rolling-versus-exclusive)):

- Before the deploy the guard scales every Deployment of the release to 0 and waits until their pods are gone. If that fails it restores the replica counts and nothing is deployed (`failed-exclusive-stop`).
- The deploy step then receives `ARKANIS_DEPLOY_EXCLUSIVE=true`; it is never set otherwise. The consumer's migrator must refuse breaking migrations unless it is `true`.
- On failure it stops the failed release, runs the schema Job, rolls back, restores the recorded replica counts, and verifies. The summary states the downtime window.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> login[[Login to GHCR]]
  login --> checkout[[Checkout caller at selected source-ref or triggering commit]]
  checkout --> tools[[Setup .NET, NuGet auth and cache, local tools, kubectl, Helm]]
  tools --> validate[[Validate runner contract, self-hosted preflight]]
  validate --> kube{KUBE_CONFIG secret?}
  kube -->|yes| tempKube[("RUNNER_TEMP kubeconfig")]
  kube -->|no| context[[Use runner kube context]]
  tempKube --> inputs[[Validate deployment inputs]]
  context --> inputs
  inputs --> namespace[[Ensure namespace]]
  namespace --> record[[Record release state, recover a pending release]]
  record --> exclusive{exclusive?}
  exclusive -->|"yes: scale Deployments to 0, wait"| aspire
  exclusive -->|no| aspire[[aspire deploy with helm timeout shim]]
  aspire --> result{deploy succeeded?}
  result -->|yes| verify{Deployments rolled out?}
  verify -->|yes| confirm{Trace of an older release?}
  confirm -->|"no: schema-confirm Job"| manifest[/artifact-manifest.json/]
  confirm -->|"yes: blocked, warning"| manifest
  verify -->|no| diag
  result -->|no| diag[[Collect diagnostics]]
  diag --> rollback[[helm rollback, schema rollback Job, verify]]
  rollback --> failJob>Job fails]
  failJob --> manifest
  manifest --> summary>Step summary]
  summary --> deployArtifact[/Deploy output, deploy report, diagnostics/]
  manifest --> outputs(("outcome, revisions, schema hooks, failed-resources, artifact-manifest"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class login,checkout,tools,validate,context,inputs,namespace,record,aspire,diag,rollback action
  class kube,result,verify,exclusive,confirm decision
  class manifest,summary,deployArtifact,failJob artifact
  class outputs output
  class tempKube external
```

Outputs:

| Output | Value |
|---|---|
| `outcome` | `deployed`, `rolled-back`, `rollback-failed`, `failed-no-previous-release`, `failed-release-unchanged`, `failed-rollback-disabled`, `failed-exclusive-stop`, `cancelled`, or `not-attempted`. Meanings in [deployments.md](deployments.md#rollback). |
| `helm-release` | Helm release that was deployed. |
| `previous-revision` | Release revision before the deployment. Empty on a first install. |
| `new-revision` | Revision this deployment created. Empty when Helm created none. |
| `current-revision` | Revision that is live when the job ends. Differs from `new-revision` after a rollback. |
| `schema-rollback` | `not-run`, `not-configured`, `not-found`, `skipped`, `succeeded`, `failed`, or `timed-out`. |
| `schema-confirm` | `not-run`, `not-configured`, `not-found`, `blocked`, `succeeded`, `failed`, or `timed-out`. Meanings in [deployments.md](deployments.md#schema-confirm-hook). |
| `failed-resources` | Comma-separated `deployment/<name>` and `pod/<name>` that were not ready when the deployment failed. |
| `artifact-manifest` | Path to the generated artifact manifest. |

Read them from a job that runs with `if: always()`: the deploy job is failed for every outcome except `deployed`, and for `deployed` with `schema-confirm` `failed` or `timed-out`.

Artifacts: the deploy artifact holds the Aspire output under `output-path/environment-name` and `artifacts/deploy-report/`: `deploy-report.json`, `deploy-report.md`, `release-state.json`, after a failed deployment, `diagnostics/before-rollback`, `diagnostics/after-rollback`, and `diagnostics/schema-rollback`, and after a confirm Job ran, `diagnostics/schema-confirm`.

Runner requirements: Linux or macOS with Bash (the helm shim is a Bash script), the .NET 10 SDK, and network access to the Kubernetes API.

Preconditions:

- The runner can reach the Kubernetes API.
- The caller grants `contents: read` and `packages: write` to the reusable workflow job.
- GitHub Actions has write access to the GHCR package namespace used by the Aspire deployment.
- The AppHost project exists.
- The target namespace is a valid Kubernetes namespace.
- Production deployment binds the deploy job to `environment-name`.
- The Helm release is named after the lowercased `aspire-environment`, or `helm-release-name` names it.
- The chart follows the [consumer contract](deployments.md#consumer-contract): `maxUnavailable: 0`, a startup or readiness probe, migrations compatible with the previous release, and optionally the suspended `schema-rollback` CronJob, preferably as a Helm hook, and the suspended `schema-confirm` CronJob as an ordinary resource.
- The kube identity can read workloads, pods, pod logs, events, and CronJobs, and can create and delete Jobs, in the target namespace. With `exclusive: true` it can also scale Deployments. The schema confirm's trace check lists Deployments, StatefulSets, DaemonSets, ReplicaSets, CronJobs, Jobs, and Pods ([Auth](deployments.md#auth)); without that it is blocked, never confirmed.
- `timeout-minutes` exceeds twice `rollout-timeout` plus build time. The workflow warns when it does not.

Side effects:

- Logs in to `ghcr.io` with the job `GITHUB_TOKEN` and logs out during action cleanup.
- Creates the namespace when missing.
- Reads and writes NuGet dependency cache when `enable-cache` is true, unless the runner advertises a persistent NuGet folder (`ARKANIS_PERSISTENT_NUGET_PACKAGES=true`).
- Rolls back a release found in a `pending-*` state before deploying.
- Applies deployment changes.
- On a failed deployment: rolls the Helm release back, creates and deletes one `schema-rollback` Job, and fails the job.
- After a verified deployment with no trace of an older release: creates, awaits, and deletes one `schema-confirm` Job. A failed one stays in the cluster and fails the job.
- With `exclusive: true`: scales every Deployment of the release to 0 before deploying (downtime) and restores the recorded replica counts afterwards when Helm did not.
- Writes deploy output under `output-path/environment-name` and the deploy report under `artifacts/deploy-report`.

Failure modes: see [deployments.md](deployments.md#failure-modes).

## OpenViking Docs Publish Workflow

`wf-publish-docs-openviking.yml` mirrors a caller's docs into OpenViking, so agents in other repositories can find them by search ([ADR-0008](adr/0008-openviking-docs-publish.md)).
Git stays the source of truth.
Each run imports the tracked files matching `include-paths` as one archive to `<target-root>/<lowercased repository name>`, replacing the previous mirror.
Consumer repositories normally adopt it through the adoption PR that `ArkanisCorporation/repo-standards` opens with its [caller template](https://github.com/ArkanisCorporation/repo-standards/blob/main/templates/openviking-docs.yml).
Repositories opt out with the `openviking-docs-optout` topic.

Flow:

```mermaid
flowchart TD
  caller[("Caller repository")] --> checkout[[Checkout caller]]
  checkout --> validate[[Validate runner contract]]
  validate --> dry{dry-run?}
  dry -->|no| gate{default branch, not a PR event?}
  gate -->|no| refuse>Fail: publishing gate]
  gate -->|yes| creds[[Check and mask runner credentials]]
  creds --> collect[[git ls-files include-paths, git archive]]
  dry -->|yes| collect
  collect --> empty{any docs?}
  empty -->|no| skip>Skip: mirror unchanged]
  empty -->|yes| size{under max-archive-bytes?}
  size -->|no| toobig>Fail: largest files listed]
  size -->|yes, dry-run| summary>Step summary and diagnostics]
  size -->|yes| ov[(OpenViking temp_upload and import)]
  ov --> summary
  summary --> outputs(("published, file-count, target-uri"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class caller repo
  class checkout,validate,creds,collect action
  class dry,gate,empty,size decision
  class refuse,skip,toobig,summary artifact
  class outputs output
  class ov external
```

Preconditions:

- Publishing runs on `arkanis-runners` (the default), the only pool whose pods reach OpenViking in-cluster and receive `OPENVIKING_URL` and `OPENVIKING_API_KEY` from the runner (ARK-651, ARK-652).
  There is no secret input; on any other runner the job fails closed unless `dry-run` is true.
- The runner provides `git`, `curl`, and `jq`. The self-hosted preflight fails closed when one is missing.
- Publishing requires a push or dispatch on the caller's default branch. Pull request events and other refs fail unless `dry-run` is true.

Side effects:

- One `POST /api/v1/resources/temp_upload` and one `POST /api/v1/resources` with `to`, `processing_mode`, tags `repo=<name>` and `commit=<sha>`, and `wait`.
- No writes to the caller repository. Dry runs make no OpenViking request.
- Runs for one repository and target are serialized and never cancelled mid-import.
- The key is masked before use and passed to `curl` through a config on stdin, never on a command line.

The default `include-paths` must equal `OPENVIKING_DOC_GLOBS` in `ArkanisCorporation/repo-standards` and the `paths:` filter of its caller template; the validator pins this side.

Example:

```yaml
on:
  push:
    branches: [main]
    paths:
      - README.md
      - AGENTS.md
      - CLAUDE.md
      - docs/**/*.md
      - .claude/rules/**/*.md
      - .claude/context/**/*.md
      - openspec/specs/**/*.md
      - .github/workflows/openviking-docs.yml
  workflow_dispatch: {}

jobs:
  publish:
    uses: ArkanisCorporation/ci/.github/workflows/wf-publish-docs-openviking.yml@v1
    permissions:
      contents: read
    with:
      runs-on: arkanis-runners
      runs-on-self-hosted: true
```

## Platform Selftest Workflow

`wf-platform-selftest.yml` validates this CI platform repository.
It runs actionlint 1.7.12, runs the static workflow contract validator, checks generated workflow input docs, runs the NuGet auth and Helm release guard behavior tests, and writes a step summary.
It is callable as a reusable workflow and directly runnable with `workflow_dispatch` for local `act` smoke tests.

Flow:

```mermaid
flowchart TD
  platform[("CI platform repository")] --> checkout[[Checkout platform]]
  checkout --> python[[Set up Python and pyflakes]]
  python --> node[[Set up Node.js and npm]]
  node --> actionlint[[actionlint 1.7.12]]
  actionlint --> dotnet[[Setup .NET 10]]
  dotnet --> validator[[scripts/validate-workflows.cs]]
  validator --> docs[[Generated docs check]]
  docs --> summary>Step summary]
  summary --> outputs(("no workflow outputs"))
  classDef repo fill:#e0f2fe,stroke:#0369a1,color:#0f172a
  classDef action fill:#dcfce7,stroke:#15803d,color:#0f172a
  classDef decision fill:#fff7ed,stroke:#c2410c,color:#0f172a
  classDef artifact fill:#ede9fe,stroke:#6d28d9,color:#0f172a
  classDef output fill:#fef9c3,stroke:#a16207,color:#0f172a
  classDef external fill:#f8fafc,stroke:#475569,stroke-dasharray: 4 3,color:#0f172a
  class platform repo
  class checkout,python,node,actionlint,dotnet,validator,docs action
  class summary artifact
  class outputs output
```

Preconditions:

- The repository contains `.github/workflows`, `.github/actions`, `schemas/workflow-inputs`, policy files, fixtures, and docs.
- The selected runner can install or run .NET 10.
- The selected runner can run `actions/setup-python@v7` and install pyflakes with pip.
- The selected runner can run `actions/setup-node@v7` or has the pinned Node.js major in the Actions tool cache.
- The selected runner can run `raven-actions/actionlint@v2` with actionlint `1.7.12`.
- Local validator runs still use a system `actionlint` when available.

Toolchain version contract:

- `python-version` (`"X.Y"`) and `node-version` (`"N.x"`) are quoted literals in the `with:` blocks of this workflow and the GitHub Actions lint workflow. Renovate bumps them in place.
- The validator reads both values from the workflows rather than hardcoding them. It requires the expected shape and the same value in both files.
- Setup step names carry no version (`Set up Python`, `Set up Node.js + npm`), because Renovate does not rewrite step names. Installed versions appear in the step summary.

Side effects:

- Reads workflow, action, schema, fixture, policy, and doc files.
- Records Python, pyflakes, Node.js, and npm versions in the step summary.
- Writes a step summary.
- Does not publish, deploy, or request secrets.

Example:

```yaml
jobs:
  selftest:
    name: platform @ ${{ github.head_ref || github.ref_name }}
    uses: ArkanisCorporation/ci/.github/workflows/wf-platform-selftest.yml@v1
    permissions:
      contents: read
    with:
      runs-on: ubuntu-latest
      runs-on-self-hosted: false
```
