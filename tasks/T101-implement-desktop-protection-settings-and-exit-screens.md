---
id: T101
title: Implement desktop protection settings, exit screens and warnings
milestone: M7
status: planned
depends_on: ["T100", "T017", "T018"]
area: ["tasks/T101-implement-desktop-protection-settings-and-exit-screens.md", "src/Desktop/**/protection/**"]
---

# T101 — Implement desktop protection settings, exit screens and warnings

## Goal

Provide the Tauri desktop UI for protection: choose and configure the protection level, run the friction, code and emergency-exit screens with visible-time reporting, show why edits are blocked, and show truthful circumvention warnings.

## Sources

- [PROT-001](../docs/spec/protection.md#prot-001-four-protection-levels)–[PROT-006](../docs/spec/protection.md#prot-006-weakening-protection), [PROT-009](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention), [SM-006](../docs/spec/study-mode.md#sm-006-warning-about-empty-categories), [SM-007](../docs/spec/study-mode.md#sm-007-agent-status-in-the-ui), [GEN-002 localization](../docs/spec/product.md).
- [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection): the exit wait advances only while the FocusManager waiting screen is visible; [K1](../docs/spec/decisions.md#k1-windows-service-and-session-behavior) Q9 (truthful per-capability state; wording explains the affected capability and need not show internal codes).
- Agent surface and capability report: [T100](T100-integrate-protection-runtime-into-windows-agent.md); UI foundation: [T017](T017-bootstrap-tauri-desktop-ui.md), [T018](T018-migrate-screens-and-remove-winui.md); [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).
- Owner questions [P3 and P4](../docs/spec/protection.md#prot-002-friction), [P5](../docs/spec/protection.md#prot-004-strict-level), [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention).

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites.

In scope:
1. A protection section component for the profile editor: level selector, friction pause and phrase, code entry with confirmation (the code is sent to the agent for hashing and is never stored by the UI), strict options (emergency-exit enabled with its allowance and wait, uninstall-protection consent, settings-screen blocking) shown only where the capability report says they can work. It is mounted in the existing profile screen; the profile editors themselves are planned in T032 and are not rebuilt here.
2. Exit screens: the friction waiting screen with progress, phrase input and a visible-state heartbeat to the agent (visible, hidden, minimized, closed); the code prompt; the strict state that disables Stop and offers emergency exit with remaining allowance and wait; clear messages when an edit is blocked because the active session is protected.
3. Circumvention warnings from the capability report, shown at the moments the owner selects in P8, with the limitation wording agreed from T099.
4. English and Russian strings only in the translation files (GEN-002).
5. UI tests for these flows against a schema-conformant fake agent.

Out of scope: agent logic and persistence (T100); the account-switch setting (PROT-012, T059); the profile editors, list editors and default-exceptions view (T032 children); Android (T103); accountability partner (PROT-011); Linux and WebKitGTK verification (J1 hold). The exact source tree under `src/Desktop` is defined by T017; refine the `area` patterns to the real component and translation-file paths before this task becomes ready.

## Acceptance Criteria

1. With the fake agent, each level shows the correct exit path: no extra step (normal), pause and/or phrase (friction), code prompt (password), disabled Stop with emergency exit (strict).
2. The waiting screen reports visible, hidden and minimized transitions to the agent, and the displayed progress comes from the agent's credited time, not from a local timer; after hiding and restoring it shows the accumulated amount.
3. The UI explains why edits to any active profile are blocked, regardless of level. Verify editing after deactivation.
4. Warnings appear only for capabilities the report marks partial or unsupported or unverified, and match the T099 wording; no text promises protection that the report does not mark supported.
5. All visible strings exist in `en` and `ru` translation files; the UI test suite and build commands established by T017 pass.

## Checks

- Run the UI build and test commands established by T017/T018. They do not exist yet; do not invent them.
- Manual on Windows with the real agent after T100: end a friction session with and without hiding the window, check the strict screen and emergency exit, and observe the warnings. Not verified until performed.
- Review translation files for missing `en`/`ru` keys.

## Open Questions

- [P3/P4](../docs/spec/protection.md#prot-002-friction) (what counts as visible and the phrase rules), [P5](../docs/spec/protection.md#prot-004-strict-level) (strict without an end time) and [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention) (warning moments and acknowledgement) gate the affected screens.

## Result

Not started. Created by T034. No implementation or checks have been completed.
