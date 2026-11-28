# Verification

Source baseline: `main` and `v1` at `53d53e455e4fe0a195497d2cd04fe5b32970f4ba`.
Implementation branch: `codex/dotnet-test-diagnostics`.
Companion consumer change: `ArkanisCorporation/CitizenId` / `improve-test-feedback-performance`.

```mermaid
flowchart LR
    contract[Schema + invocation contracts] --> windows[Complete validator PASS]
    contract --> linux[Linux settings + scope + cancellation PASS]
    real[SDK 10.0.404 coverage smoke] --> lifecycle[5 tests PASS]
    real --> hits[10 tests PASS / 126 covered lines]
    lifecycle --> output[TRX + Cobertura + aggregate/managed metrics]
    hits --> output
    private[Controlled native trace inspection] --> manual[Keep detailed native tracing manual]
```

## Contract checks

| Check | Result |
|---|---|
| Complete workflow validator on Windows | PASS, including schema/default parity, fixtures, documentation generation, permissions, and action-script checks. |
| Linux behavioral invocation tests | PASS for original VSTest/MTP arguments, settings path with spaces, missing settings, MTP rejection, diagnostics disabled, scoped observations, exit 37 preservation, and TERM/INT cleanup returning 143/130 without live owned descendants or sampler. |
| Full Linux validator | The new behavioral checks pass; six remaining failures are restores of uncached Linux NativeAOT/runtime packages in unchanged action scripts and the documentation subprocess. |
| actionlint | PASS on the complete repository using the cached image verified as version 1.7.12. |
| Shell syntax and Git whitespace | PASS. The wrapper contains LF only. |
| Strict OpenSpec validation | PASS. |

The clone is nested inside CitizenId, so Windows validation uses process-only `ImportDirectoryBuildProps=false` and `ImportDirectoryBuildTargets=false` to avoid inheriting the consumer's build rules.
Process-only `NuGetAudit=false`, local cached restore sources, and `RestorePackagesWithLockFile=false` avoid network and generated file-script locks; no production configuration changes implement these workarounds.
Linux validation runs the existing SDK 10.0 image, verified as SDK 10.0.404, and framework-dependent compilation avoids downloading NativeAOT packages for the outer validator.

Local ignored evidence, relative to this repository:

- `artifacts/windows-workflow-validation.log`
- `artifacts/central-workflow-validation.log`
- `artifacts/actionlint.log`
- `artifacts/linux-wrapper-smoke/` and `artifacts/wrapper-command-check/`

## Real coverage lifecycle

The mock fixture's existing locked Test SDK 17.14.1 and adapter 3.1.4 were not cached, and its network restore was cancelled when it stalled.
Its tracked package versions remain unchanged; the local workflow fixture now exercises both new inputs when its normal dependencies are available.

As the approved bounded alternative, a disposable copy of CitizenId.Common test binaries runs in the SDK 10.0.404 Linux container with runtime 10.0.15 and cached Coverlet 10.0.1.
The SDK creates a Linux apphost only in that copy, because the existing xUnit v3 Windows apphost cannot run on Linux.
The collector directory is supplied explicitly to VSTest, and temporary settings select application assemblies, exclude test assemblies, and permit the copied Windows PDB source paths.
SHA-256 checks confirm the Common, Domain, and Domain.Shared DLL copies match their source binaries after collection restores them.

| Probe | Matched / passed | Total time | Coverage result |
|---|---:|---:|---|
| AccountErasureConfirmationTests | 5 / 5 | 15.0195 seconds | TRX and Cobertura produced; lifecycle check. |
| CitizenIdScopesTests | 10 / 10 | 9.4360 seconds | 126 covered lines out of 511 valid lines in CitizenId.Domain.Shared. |

Both runs explicitly set `VSTEST_ARTIFACTS_BASE_DIRECTORY=/tmp` and the shared absolute diagnostic directory.
Neither reports the missing `/run/user/0` session-artifacts warning.
Both capture process/cgroup observations plus consumer-managed JSONL observations through the same directory; cgroup `oom_kill` stays zero.
The first probe samples five process IDs with maximum observed RSS 142,912 KiB; the second samples three IDs with maximum observed RSS 118,056 KiB.
These small smoke observations verify the lifecycle and output contract and make no claim about the failing CI job's memory needs or performance.

The copied Domain assembly has no matching external PDB in this build output, so the smoke covers only the symbol-bearing Shared assembly.
The initial confirmation probe exercises Domain code and therefore reports zero Shared hits; the second probe deliberately exercises Shared code to prove real coverage hits.
This does not replace the companion consumer's application-coverage inventory checks.

Local ignored evidence:

- `artifacts/common-coverage-smoke.log`, `artifacts/common-coverage-results/`, and `artifacts/common-coverage-diagnostics/`
- `artifacts/common-scopes-smoke.log`, `artifacts/common-scopes-results/`, and `artifacts/common-scopes-diagnostics/`
- `artifacts/common-binary-smoke/` contains the disposable copy and temporary apphost/settings setup.

## Detailed trace privacy

A separate controlled VSTest discovery run included explicit non-secret argument and environment canaries.
The 55,877-byte console log and 35,541-byte host log both serialize the argument canary and RunSettings XML; neither happens to include the environment canary.
That is sufficient to exclude automatic native traces from the aggregate diagnostics switch, without attempting secret-redaction heuristics.
The controlled raw trace files remain ignored and local and are not included in publication evidence.

## Consumer handoff

After this additive interface is released through the existing central release path, consumers can opt in with `test-settings: <runsettings path>`, `test-diagnostics: true`, and existing `upload-test-results: true` when TRX/raw coverage should be retained.
No caller environment override, generic command/environment input, new permission, sharding, or concurrency setting is introduced.
Keep the existing stable consumer caller valid until that interface is released.

Configuration-only runsettings disable the collector with `enabled="false"`; explicit `--collect` from `coverage: true` enables it.
The companion consumer's real settings activation probes verify both collection-disabled and collection-enabled behavior without changing application coverage inventories.

## Review and release

Independent review found the owned-process cancellation and aggregate output contract consistent.
Its settings-activation correction is applied to the mock fixture and documentation.
The central change requires its normal reviewed commit/PR and release verification; merge and publication have not been performed.
