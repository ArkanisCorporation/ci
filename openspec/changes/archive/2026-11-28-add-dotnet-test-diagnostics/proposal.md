# Proposal

## Why

Consumers need to distinguish test work, coverage shutdown, and resource exhaustion without changing test concurrency or collecting diagnostics on every run.
New .NET SDKs also require a writable VSTest session-artifacts base in containerized runners.

## What Changes

- Always provide the test step with a writable `VSTEST_ARTIFACTS_BASE_DIRECTORY` from `runner.temp`.
- Add optional `test-settings` for a VSTest runsettings file and `test-diagnostics` for aggregate Linux process and cgroup memory samples.
- Expose an absolute `TEST_DIAGNOSTICS_DIRECTORY` to opted-in test processes so consumers can add managed-runtime observations to the same diagnostic artifact.
- Preserve test arguments, exit status, current concurrency, permissions, release gates, and existing raw-results upload controls.
- Keep detailed native tracing a separate manual action because controlled inspection proves traces serialize arguments and runsettings; verify a bounded mock coverage run before publishing aggregate diagnostics.

## Capabilities

### New Capabilities

- `dotnet-test-diagnostics`: Optional test settings and scoped diagnostics for the public .NET test workflow, including private VSTest session-artifact support.

### Modified Capabilities

None.

## Impact

Changes are limited to `wf-dotnet-test.yml`, its input schema, a platform-owned diagnostic wrapper, associated fixtures and behavioral validation, and consumer documentation.
The inputs are additive and disabled by default, with no extra packages or required secrets.
This is the central CI companion to the approved `ArkanisCorporation/CitizenId` OpenSpec change `improve-test-feedback-performance`; CitizenId owns its runsettings and managed assembly metrics.
