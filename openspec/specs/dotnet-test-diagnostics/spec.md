# dotnet-test-diagnostics Specification

## Purpose

Allows .NET test workflow consumers to select VSTest settings and diagnose test-process, coverage, and runner-memory behavior without changing their default execution policy.

## Requirements

### Requirement: Writable private VSTest session base

The test step SHALL provide `VSTEST_ARTIFACTS_BASE_DIRECTORY` using the runner's writable temporary directory before starting `dotnet test`.
The workflow MUST let the SDK manage its private per-run artifacts directory.

#### Scenario: Container has no user runtime directory

- **WHEN** a containerized Linux runner lacks `/run/user/<uid>`
- **THEN** the test process receives the runner temporary directory as its VSTest artifacts base
- **AND** the workflow does not override `VSTEST_ARTIFACTS_DIRECTORY`

### Requirement: Optional VSTest settings

The workflow SHALL accept optional string input `test-settings`, defaulting to empty.
A nonempty value SHALL be passed as one `--settings` argument to VSTest after confirming the file exists.
The workflow SHALL reject this input for MTP before invoking tests.

#### Scenario: Settings path contains spaces

- **WHEN** a VSTest caller supplies an existing settings file whose path contains spaces
- **THEN** that exact path reaches `dotnet test` as one settings argument

#### Scenario: Missing settings file

- **WHEN** a caller supplies a settings file that does not exist
- **THEN** the workflow fails with an actionable settings error before executing tests

#### Scenario: MTP settings mismatch

- **WHEN** an MTP caller supplies `test-settings`
- **THEN** the workflow rejects the VSTest-specific setting before executing tests

### Requirement: Diagnostics are explicitly enabled

The workflow SHALL accept optional boolean input `test-diagnostics`, defaulting to false.
When enabled, it SHALL expose an absolute `TEST_DIAGNOSTICS_DIRECTORY` within the caller's diagnostic artifact directory and collect aggregate resource observations.
When disabled, it SHALL create no test diagnostic files or sampler.

#### Scenario: Existing caller uses default inputs

- **WHEN** a caller does not enable diagnostics
- **THEN** the current test arguments and execution policy remain unchanged apart from the private session-base fix

#### Scenario: Consumer emits managed observations

- **WHEN** an opted-in consumer reads `TEST_DIAGNOSTICS_DIRECTORY`
- **THEN** it receives the same absolute output directory used by the platform diagnostics

### Requirement: Scoped resource observations

Enabled diagnostics SHALL sample the test command and its descendant process memory through command completion, including coverage shutdown.
On Linux they SHALL record available cgroup memory usage, limits, peaks, and events before, during, and after execution.
Unavailable resource interfaces SHALL be identified without failing the test command.

#### Scenario: Collector continues after framework completion

- **WHEN** a collector remains active after the test framework reports completion
- **THEN** resource sampling continues until the outer test command exits

#### Scenario: Resource interfaces are unavailable

- **WHEN** a runner lacks Linux process or cgroup interfaces
- **THEN** diagnostics identify the unavailable observations and preserve the test result

### Requirement: Preserve execution and result

Diagnostics SHALL preserve the existing command arguments and test exit status.
They MUST NOT change module or framework concurrency, coverage inclusion, runner selection, workflow permissions, or release gates.
Sampler cleanup SHALL be limited to processes it owns, and signal cancellation SHALL stop and await its owned command subtree with bounded escalation.

#### Scenario: Test command fails

- **WHEN** an instrumented test command returns a nonzero status
- **THEN** the workflow returns that status and retains available diagnostics

#### Scenario: Diagnostic command is cancelled

- **WHEN** the wrapper receives TERM or INT while its test command has a child
- **THEN** it stops its owned command subtree and sampler, awaits cleanup, and returns 143 or 130 respectively

### Requirement: Diagnostic sensitivity and upload controls

Resource samples MUST NOT contain command-line arguments or environment dumps.
The diagnostics switch MUST NOT collect native traces or serialize runsettings or arguments; detailed native tracing SHALL remain a separately reviewed manual action.
Existing `upload-test-results` SHALL continue to control raw results and coverage inclusion, while diagnostic uploads remain best-effort and controlled by `upload-diagnostics`.

#### Scenario: Opted-in diagnostic run fails

- **WHEN** diagnostics are enabled and tests fail
- **THEN** the diagnostic upload is attempted under the existing best-effort policy
- **AND** raw test results remain excluded unless their existing upload control or runner debug includes them
