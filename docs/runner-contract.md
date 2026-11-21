# Runner Contract

Audience: platform maintainers and infrastructure owners.

## Inputs

Every public workflow accepts `runs-on`.
This input selects one runner label and defaults to `ubuntu-latest`.

Every public workflow accepts `runs-on-json`.
This input is passed through `fromJSON()` into `runs-on` when set.
It overrides `runs-on`.

Every public workflow accepts `runs-on-self-hosted`.
This input is true when the effective runner selection targets self-hosted runners.

GitHub-hosted example:

```yaml
with:
  runs-on: ubuntu-latest
  runs-on-self-hosted: false
```

Self-hosted example:

```yaml
with:
  runs-on-json: '["self-hosted","linux","x64","arc","dotnet"]'
  runs-on-self-hosted: true
```

## Hosted Runners

Hosted runners may use image labels such as `ubuntu-latest`, `windows-latest`, or versioned images.
Consumers override hosted images through `runs-on`.
Consumers use `runs-on-json` when a runner requires multiple labels.
Hosted-only behavior must be gated with `if: ${{ !inputs.runs-on-self-hosted }}`.

## Self-Hosted Runners

Self-hosted runners must be cattle, not pets.
Workflow runs must not rely on persistent workspace state.
Workflow runs must not assume Docker, kube context, sudo, or preinstalled SDKs unless the runner label contract says so.

Self-hosted-only behavior must be gated with `if: inputs.runs-on-self-hosted`.
Self-hosted preflight should record disk, workspace, OS, arch, and required tool paths.

## Labels

| Label | Meaning |
|---|---|
| `self-hosted` | Non-GitHub-hosted runner. |
| `linux`, `windows`, `macos` | Operating system family. |
| `x64`, `arm64` | CPU architecture. |
| `arc` | Kubernetes Actions Runner Controller runner. |
| `dotnet` | .NET SDK setup supported. |
| `node` | Node setup supported. |
| `docker` | Docker and Buildx available. |
| `buildkit-remote` | Remote BuildKit endpoint reachable. |
| `k8s` | Kubernetes API reachable and kubectl/helm usable. |

## Runner-Advertised Capabilities

Some capabilities belong to a runner rather than to a caller, so the runner advertises them through
its own environment instead of a workflow input. Workflows treat them as optimisations only: an
absent variable means the portable default, never a failure.

| Variable | Set by | Effect |
|---|---|---|
| `BUILDKIT_HOST` | daedalus workers (`ArkanisCorporation/ci-runners`, ARK-529) | A shared bounded BuildKit is reachable; the container workflows use it when `buildkit-endpoint` is empty. See *Remote BuildKit* below. |
| `ARKANIS_PERSISTENT_NUGET_PACKAGES=true` | daedalus workers (`ArkanisCorporation/ci-runners`, ARK-528) | NuGet's default global-packages folder (`~/.nuget/packages`) lives on disk that persists across jobs, so `setup-dotnet`, `dotnet-pack-nuget`, `wf-setup-dotnet-generated-code.yml` and the Aspire deploy workflows skip the NuGet `runs-on/cache` step. Ignored when `NUGET_PACKAGES` points elsewhere. |
| `DOTNET_INSTALL_DIR`, `DOTNET_CHECK_LATEST=false` | daedalus workers (`ArkanisCorporation/ci-runners`, ARK-745) | `actions/setup-dotnet` installs SDKs into a per-worker folder on host disk that survives container recreates, and reuses any installed SDK matching the requested channel (`10.0.x`) without a network call or the LTS runtime pre-pass. A new SDK is downloaded only when nothing installed matches, for example a caller's first `global.json` on a new major or feature band. Workflows need no change; an explicit `check-latest: true` input still forces an online check. |

Rules for reading one:

- **Only when `runs-on-self-hosted` is true.** A hosted runner never advertises these, and the input is how this platform gates self-hosted behaviour.
- **In a shell step,** because the runner's machine environment is not part of the `env` expression context. Later steps gate on that step's output.
- **Record the decision** in the job's `artifacts/meta/runner-contract.txt`, so a run says which path it took.
- **Never a caller input instead.** Every caller would have to know which runner pool has which capability, and the runner already does.
- **Never inferred from `runs-on-self-hosted` alone.** ARC runners are self-hosted too, but have neither of these: they start each job in a fresh pod, and gating on the input alone would make them restore cold or point at a builder that is not there.

## Remote BuildKit

`wf-verify-publish-container-dotnet.yml`, `wf-publish-container-dotnet.yml`, and their generic counterparts `wf-verify-publish-container-generic.yml` and `wf-publish-container-generic.yml` accept `buildkit-endpoint`.
When set, the workflow uses Docker Buildx with the `remote` driver.
When empty and `runs-on-self-hosted` is true, the workflow uses the runner's own `BUILDKIT_HOST` environment variable if it is set (see *Runner-Advertised Capabilities* above).
A runner pool advertises a shared builder this way without every caller hard-coding its address (daedalus: a bounded `buildkitd` run by `ci-runners`).
Otherwise the workflow creates a local `docker-container` builder.
If an endpoint is selected but unreachable, Buildx setup fails; there is no fallback to a local builder.
While an endpoint is in use, the workflow imports the generated `type=gha` build cache but does not export to it: a shared builder already keeps the layers between jobs, and concurrent matrix jobs exporting the same layer blob collide on the Actions cache reservation (`failed to reserve cache`), which fails the build. An explicit `cache-to` input still wins.
This is intended for self-hosted or ARC runners that should not run Docker-in-Docker.
The .NET container workflows also need Bash and .NET SDK setup before Docker Buildx runs; the generic ones need only Bash.

## Rust Workflows

`wf-rust-check.yml` and `wf-rust-test.yml` need no runner label beyond OS and architecture: they install rustup when missing, the toolchain from the caller's `rust-toolchain.toml`, and every cargo subcommand from prebuilt binaries.
Self-hosted runners need Bash, Git, curl, and outbound access to `static.rust-lang.org`, crates.io, and GitHub releases.
`wf-rust-test.yml` with `require-docker: true` additionally needs a reachable Docker daemon (label `docker`); testcontainers 0.27 resolves the bridge gateway when the runner itself is a container, so Docker-out-of-Docker runners such as `daedalus` work.
The opt-in sqlx job in `wf-rust-check.yml` runs on the runner itself and starts Postgres with `docker run`, so the runner needs the `docker` CLI and a reachable daemon.
It uses no job container or service container: on Docker-out-of-Docker runners such as `daedalus` the runner's externals (`/__e/node24`) do not exist inside job containers, so the first JavaScript action fails.
When `/.dockerenv` exists the job reaches Postgres through the default bridge gateway, the address at which a container runner sees ports the host daemon publishes; otherwise it uses `127.0.0.1`.

## Kubernetes Access

`wf-deploy-k8s-aspire.yml` accepts an optional `KUBE_CONFIG` secret.
When omitted, the runner must already have a valid kube context.
This supports cluster-hosted runners where kube access is provided by the runner environment.
Either way the identity must be able to roll the release back and run the schema rollback Job, not only apply it ([deployments.md](deployments.md#auth)).
The job needs Bash on Linux or macOS: the `helm` shim that bounds Aspire's Helm wait is a Bash script.

### Node drains

A deploy job on an in-cluster runner is a pod, and a node drain would evict it in the middle of `helm upgrade`.
The deploy job therefore labels its own runner pod `arkanis.dev/deploy-in-progress=true` before it reads the release, using the pod's service account.
The label is the whole contract: the cluster decides what honours it.

| Cluster side | What it must do |
|---|---|
| Runner service account | May `patch` and `get` its own pod and `get` nodes. Without it the job warns and deploys unprotected. |
| Node reboots (kured) | `--blocking-pod-selector=arkanis.dev/deploy-in-progress=true`: no cordon while such a pod runs on the node. |
| Every other eviction | A PodDisruptionBudget with `maxUnavailable: 0` selecting that label in the runner namespace. |
| Runner pods | Ephemeral, one job each. The label is never removed; it goes away with the pod. |

Only the busy runner is labelled, so an idle warm runner never blocks a reboot.
When the node is already cordoned at job start, the job stops before deploying and asks for a rerun.

## Required Hygiene

- Write temp data under `$RUNNER_TEMP` or the repository `artifacts/` directory.
- Clean up credentials or kubeconfig files where a workflow creates them.
- Prefer exact cache keys.
- Avoid broad restore keys for untrusted triggers.
- Keep self-hosted runner versions current with GitHub runner policy.
