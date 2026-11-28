# Tasks

## 1. Test settings and private session artifacts

- [x] 1.1 Set the Test-step VSTest artifacts base to `runner.temp` and add schema-backed `test-settings`; verify existing default invocation, quoted settings paths, missing files, and MTP rejection through the behavioral workflow validator.
- [x] 1.2 Update the workflow fixture, consumer README, generated input catalog, and primary references for settings and the SDK base-directory fix; verify schema parity and generated-doc checks.

## 2. Opt-in process diagnostics

- [x] 2.1 Add schema-backed `test-diagnostics` and one platform-owned wrapper with absolute `TEST_DIAGNOSTICS_DIRECTORY`, unchanged test arguments, scoped Linux process/cgroup observations, and owned sampler cleanup; verify success, nonzero exit propagation, disabled behavior, unsupported-interface behavior, and TERM/INT cancellation with no live owned child or sampler.
- [x] 2.2 Extend the local mock coverage fixture and behavioral validator for aggregate diagnostics; document artifact contents, separately reviewed manual native tracing, unsupported interfaces, initial/final event interpretation, and unchanged raw-results controls; verify fixture contracts and generated input docs.

## 3. Integration verification

- [x] 3.1 Run current schema parity, complete workflow validation, generated-doc checks, and actionlint; verify no input defaults, permissions, concurrency, or release gates changed beyond the intended additive contract.
- [x] 3.2 Run a bounded real coverage smoke with the new SDK artifacts base, settings, and aggregate diagnostics, using the mock project when its locked packages are available or disposable consumer binaries otherwise; verify TRX/Cobertura outputs, process/cgroup samples, preserved test exit, and absence of session-directory warnings; record the separate controlled native-trace privacy inspection without publishing its raw logs.
- [x] 3.3 Record validation evidence and the companion CitizenId handoff inputs; verify an independent final diff review and strict OpenSpec validation.

## Workflow follow-up

- Coordinate committing, publishing the central release, and the companion consumer opt-in with the parent task; do not bypass existing release verification.
- Archive this change after implementation and review are complete.
