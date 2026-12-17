---
id: T122
title: Assess automatic Windows browser restart and navigation denial
milestone: M2
status: partial
depends_on: ["T013"]
area: ["docs/research/windows-browser-restart.md", "docs/spec/sites.md", "docs/spec/content.md", "tasks/T122-*"]
---

# T122 — Assess automatic Windows browser restart and navigation denial

## Goal

Determine where automatic restart at activation and strict extension-loss handling work safely.

## Sources

[OE E1–E4](../docs/spec/decisions.md#oe-browsers-and-content), [sites](../docs/spec/sites.md), [content](../docs/spec/content.md), [T013](T013-support-major-browsers-on-windows.md), [T086](T086-implement-windows-opera-site-policy.md) and [T116](T116-research-windows-keyword-and-section-filtering.md).

## Scope

Reuse T013, T086 and T116 evidence as available. Test one representative per supported family including Opera/GX as a single family. Keep prototypes isolated. Record required implementation work separately. No production changes, publication or use of personal browser data.

## Acceptance Criteria

1. Record open and closed browser behavior at activation, automatic restart feasibility, unsaved work risks, restored tabs, private windows, local session boundaries and N1 restoration per family.
2. Distinguish ordinary missing-extension status from immediate strict restart into navigation denial. Verify an independent warning, no page access during restart or tab restoration, no restart loop and recovery when re-enabled. Report unsupported cases explicitly.
3. Identify remaining decisions or implementation tasks and separate observed results from expectations.

## Checks

AI agents use an isolated Windows VM or dedicated machine with synthetic browser profiles. Record exact builds, test outcomes and before/after policy comparison. Reuse earlier equivalent evidence.

Owner clarification [E1.1](../docs/spec/decisions.md#oe-browsers-and-content) (2026-12-16): restarting an open affected browser at activation is required, not optional. For AC1 this assessment determines how to restart each family safely and reports any family where an immediate restart is not possible, rather than whether to restart. The implementation of the restart is owned by [T147](T147-restart-windows-browsers-at-activation-and-release.md); T013 excludes it. Owner decision [E1.2](../docs/spec/decisions.md#oe-browsers-and-content) (2026-12-16): do not measure how long an open browser takes to pick up a policy change by itself; also determine how to restart a Microsoft Edge that keeps running in the background after its windows are closed, at release.

## Open Questions

If strict denial is technically unavailable, return the affected browser and demonstrated alternatives to the owner.

## Result

Partial, 2026-12-17. [Assessment and qualification matrix](../docs/research/windows-browser-restart.md).

- AC1: recorded family-specific T013 and GX observations. Rechecked the six synthetic browser policy trees: all six changed on each of five diagnostic applies, and all six matched baseline on each clear and final export. This does not prove a safe automatic restart. The existing VM stayed off because host memory headroom was insufficient.
- AC2: ordinary unavailable status and strict restart, independent warning, uninterrupted denial, loop prevention and recovery have distinct test oracles. No live loss/recovery proof for any family.
- AC3: separated observed evidence from remaining T147, T086 and T066/T116 work. No production changes or new owner decisions.

Integration check (2026-12-17): independently recomputed SHA-256 differences in the archived T013 harness exports: 0/6 at session-on, 6/6 in each of five applications, 0/6 at each of four clears and final export; one digest across all five applied backups. This is not a new product or browser run. [S6](../docs/spec/decisions.md#s6-t122-evidence-for-restart-and-navigation-denial) keeps T147 gated. An independent agent checked the T013 and GX claims and remaining gates against their sources with no blocking findings. Delegated Windows, intake and review agents, Astra 6.3 high requested. No task acceptance claimed.
