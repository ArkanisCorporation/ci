# Design

## Context

See [proposal.md](proposal.md) for motivation and the companion CitizenId change.
The current `v1` and `main` both resolve to `53d53e455e4fe0a195497d2cd04fe5b32970f4ba`.
The Test step already constructs its command as a Bash array, supports VSTest and MTP, and excludes raw results from normal diagnostics unless explicitly enabled.

## Goals / Non-Goals

**Goals:** Add two defaulted inputs, preserve existing command semantics, and measure the entire process lifetime with reusable diagnostic outputs.

**Non-Goals:** Test sharding, new parallelism, automatic coverage exclusions, generic environment or arbitrary command inputs, runner capacity changes, and publishing changes.

## Decisions

```mermaid
flowchart TD
    settings[Optional VSTest settings] --> command[Existing test argument array]
    temp[runner.temp] --> session[VSTest private artifacts base]
    session --> command
    command --> enabled{Diagnostics enabled?}
    enabled -->|No| direct[Execute unchanged command]
    enabled -->|Yes| wrapper[Platform-owned resource sampler]
    wrapper --> tests[Test command and collector lifetime]
    wrapper --> resource[Process and cgroup observations]
    tests --> managed[Consumer-managed observations]
    resource --> directory[Absolute TEST_DIAGNOSTICS_DIRECTORY]
    managed --> directory
    tests --> result[Original exit status]
    direct --> result
    directory --> artifact[Existing best-effort diagnostic artifact]
```

1. Always set the session base in the central Test step using `runner.temp`.
   This is the documented SDK container fix and cannot be supplied through a caller reusable-job `env` block.
2. Add `test-settings` as a quoted VSTest-only path and reject missing files or MTP use before launching tests.
   This avoids a generic extra-arguments API and keeps the consumer responsible for its coverage policy.
   The mock runsettings disable the collector by default: `--settings` can otherwise start collection even when the workflow omits `--collect`.
3. Add `test-diagnostics` as a default-false switch.
   All opted-in commands inherit an absolute `TEST_DIAGNOSTICS_DIRECTORY` under `artifacts/test-diagnostics`; test arguments are unchanged.
4. Keep a single platform-owned Bash process wrapper in `scripts/`, included by the workflow's sparse platform checkout.
   A shell wrapper avoids starting another managed runtime while measuring managed processes.
   It observes the exact command and descendants, records timestamps and PID/PPID/RSS/process-name fields without arguments, and reads available Linux cgroup memory counters without changing limits.
   Unsupported interfaces are explicit diagnostic gaps, not test failures.
   Without Linux `/proc` or Bash 4, record the limitation and execute the test command directly; the diagnostic directory remains available to managed consumer observations.
   Where available, isolate the command with `setsid` so cancellation signals affect only its owned process group; otherwise capture descendant PIDs.
   Signal cancellation uses bounded escalation, awaits the command, and reaps the owned sampler and its timer.
5. Keep the existing best-effort artifact policy and raw-results switches.
   Consumers enable `upload-test-results` when TRX and raw Cobertura files are needed; no new artifact name or aggregation contract is introduced.
6. Extend the existing behavioral Test-step validator and local .NET mock fixture.
   Controlled native trace inspection already proves both console and host logs serialize an argument canary and runsettings.
   Detailed native tracing therefore remains a separately reviewed manual command, outside the aggregate diagnostics switch.

Trust remains the workflow's current untrusted or trusted-build zone.
Hosted and self-hosted callers use the same optional sampler; Linux-only metrics are capability-detected without assuming root, Docker, Kubernetes access, or persistent workspace state.
No new token scopes, secrets, external actions, or runtime packages are required.

## Risks / Trade-offs

- Native VSTest logs serialize arguments and runsettings → automatic diagnostics contain aggregates only, native tracing requires separate manual collection and review, and controlled local trace files are not published.
- Sampling adds observer overhead → sample every five seconds, avoid arguments and whole-process dumps, and leave diagnostics disabled by default.
- Cgroup limits can belong to a parent scope and memory peaks can predate the command → retain scope identification and initial/final event counters, distinguish observed changes from causal claims, and never label exit 137 as OOM without evidence.
- Some platforms lack resource interfaces → record the gap and retain available consumer-managed observations.
- Whole-runner termination may prevent final observations → flush samples incrementally and document this limit.

## Migration Plan

Ship an additive minor-compatible release using the existing semantic-release path and moving `v1` tag.
The companion CitizenId change opts in through the new inputs after release; existing callers require no changes.
Rollback disables optional diagnostics/settings in a caller while the private artifacts-base fix remains independently usable.

## References

- [GitHub reusable workflow inputs](https://docs.github.com/en/actions/how-tos/reuse-automations/reuse-workflows)
- [GitHub runner context](https://docs.github.com/en/actions/reference/workflows-and-actions/contexts#runner-context)
- [.NET VSTest session-artifacts base](https://learn.microsoft.com/en-us/dotnet/core/compatibility/containers/11/vstest-artifacts-base-directory)
- [Linux cgroup v2 memory interfaces](https://docs.kernel.org/admin-guide/cgroup-v2.html)

Verified 2026-11-28.
