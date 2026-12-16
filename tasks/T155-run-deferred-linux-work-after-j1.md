---
id: T155
title: Run deferred Linux work and checks after the J1 hold
milestone: M4
status: blocked
depends_on: []
area: []
---

# T155 — Run deferred Linux work and checks after the J1 hold

## Goal

Collect every Linux acceptance criterion, check and scope item that was separated from other tasks under the owner's Linux hold, so that it can be run in one place once the owner resumes Linux development.

## Sources

- [Owner decision J1](../docs/spec/decisions.md#j1-linux-development-hold) (Linux development hold) and [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository) (2026-12-16: the Linux parts of all tasks are separated into their own tasks with status `blocked`).
- [Linux platform requirements](../docs/spec/platforms/linux.md), [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md) and [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).
- The source tasks named in Scope. Each keeps its Windows and shared parts, a pointer to this task and its own history.

## Scope

In scope: the Linux criteria, checks and scope items listed below, each moved out of its source task unchanged in meaning. When the owner resumes Linux, split this task into one-session child tasks and follow the dependency order of M4 (T019, T020, T042, T043) before the items that need a Linux agent or host.

Moved items:

- Held whole (all content stays in the task, which is `blocked`): [T019](T019-research-linux-mechanisms.md), [T020](T020-bootstrap-linux-agent.md), [T042](T042-implement-linux-enforcement.md), [T043](T043-research-linux-folders-notifications-packaging.md), [T071](T071-implement-linux-content-and-notification-controls.md), [T081](T081-package-linux-service-and-ui.md).
- From [T001](T001-make-core-path-rules-os-independent.md): AC1 — `dotnet test FocusManager.Shared.slnf` reports no failures on Linux; check: run it on a Linux host and inspect both path-style (Windows, Unix) case sets of `RuleEvaluatorTests`. (Status of T001 -> done on 2026-12-16 per decisions Q5.)
- From [T003](T003-extract-study-mode-orchestration-to-shared.md): AC2 (Linux part) — the controller tests for SM-002, SM-003, SM-004 and SM-005 pass on Linux; check: `dotnet test FocusManager.Shared.slnf` on a Linux host including the controller cases.
- From [T006](T006-add-ci-workflow.md): Scope 1 and AC1 (Linux part) — the `shared` CI job on `ubuntu-latest` running `dotnet test FocusManager.Shared.slnf` exists and is green on main; the Linux-host job checks and the note forbidding a Linux-job workaround while J1 holds.
- From [T007](T007-migrate-to-dotnet-10.md): Result/Checks — Linux build and validation of the .NET 10 migration (build and test of the Shared solution on a Linux host); recorded as not run under J1. (T007 stays partial: its open item is the live Windows launcher/blocking check, AC2.)
- From [T011](T011-research-opera-site-filtering.md): Scope 1/2 and AC1 Linux parts — test whether current Opera and Opera GX on Linux ignore Chromium JSON policies (Chrome-style policy directories and any Opera-specific path); Linux AT-SPI address-bar comparison; the Linux per-platform chosen method and the Linux spec (`docs/spec/platforms/linux.md`) update for Opera.
- From [T015](T015-create-product-site.md): Scope 2 — the Linux download entry on the product website.
- From [T017](T017-bootstrap-tauri-desktop-ui.md): Scope 3 — a transport interface for Linux Unix sockets (agent control from the Tauri core); Scope 6 and AC1 — build and start the desktop UI on Linux; AC3 — record WebKitGTK rendering verification (the main ADR-0007 risk) and escalate serious issues to the owner as a question about Electron; Check — on Linux, build/start and inspect WebKitGTK rendering, recording distribution/runtime versions and limitations.
- From [T022](T022-add-shared-test-vectors.md): AC2 (Linux part) — the C# vector-based tests (`SharedRuleVectorsTests`, `CoreRulesSpecVectorTests`) pass on Linux; check: `dotnet test FocusManager.Shared.slnf` on a Linux host including the file-driven cases. Windows execution of Unix fixtures does not substitute. (Status of T022 -> done on 2026-12-16 per decisions Q5.)
- From [T073](T073-implement-desktop-telemetry-consent-and-withdrawal.md): Checks — Linux-host verification of the consent/registration UI (consent state defaults, registration opt-in independence, withdrawal persistence).
- From [T075](T075-instrument-desktop-crash-and-usage-telemetry.md): Checks — Linux-agent crash/analytics hookup and Linux-host validation of the telemetry bridge.
- From [T077](T077-verify-telemetry-exclusions-and-privacy-flows.md): AC3 (Linux part) — the privacy-and-telemetry inventory (`docs/research/privacy-and-telemetry-inventory.md`) explicitly records the unverified Linux-host checks.
- From [T083](T083-verify-bilingual-accessibility-and-onboarding.md): Goal and AC3 — Linux UI localization, accessibility and onboarding checks (recorded `not verified`).
- From [T084](T084-verify-cross-platform-offline-and-feature-parity.md): Goal and AC4 — Linux parity rows of `docs/release/platform-parity-acceptance.md`.
- From [T085](T085-verify-operational-rollback-and-release-readiness.md): AC3 (Linux part) — Linux release/rollback items of the release checklist (recorded `not verified`); Linux rollback drills.
- From [T089](T089-implement-shared-schedule-network-and-trigger-combination.md): Checks — run the shared vector suites (schedule, network, combination) and tests on a Linux host; recorded as "Linux is not verified (J1 hold)".
- From [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md): Checks — run the shared vector suites (time budgets, launch limits) and tests on a Linux host; recorded as "Linux is not verified (J1 hold)".
- From [T106](T106-implement-desktop-statistics-ipc-and-screens.md): Checks — Linux WebKitGTK rendering check of the statistics screens.
- From [T145](T145-verify-windows-and-android-profile-parity.md): Scope 3 and AC2 — Linux rows of the Windows/Android profile parity report (recorded as deferred).

Out of scope: any Linux work before the owner's explicit instruction to resume it; changing the meaning of a moved criterion; Windows, shared-on-Windows and Android work, which stays in the source tasks.

## Acceptance Criteria

1. After the owner's explicit resumption of Linux, every moved item above is run on the owner-approved Linux environment, and its outcome (verified, not verified or failed) is recorded here with evidence and in the Result of its source task.
2. The held tasks T019, T020, T042, T043, T071 and T081 leave `blocked` only on the owner's explicit instruction and then proceed under their own criteria.
3. Until then no Linux research, prototype, environment setup, CI job, packaging or Linux-host check is performed, and no moved item is reported as verified.

## Checks

Each moved item carries its own command or manual step in the quoted wording of Scope; none runs during the hold. After resumption, confirm criterion 1 by inspecting the recorded outcome in this Result and in each source task, and criterion 2 by comparing the held tasks' front matter with the owner's instruction.

## Open Questions

The owner's explicit instruction to resume Linux development (J1), and the distribution, environment and package choices of `LNX-001` (H2) that the held tasks need. No agent may infer either from dependency completion or from a general request to continue the backlog.

## Result

Blocked by the owner's Linux hold J1 (2026-12-16, decisions Q5); resumes only on an explicit owner instruction.
