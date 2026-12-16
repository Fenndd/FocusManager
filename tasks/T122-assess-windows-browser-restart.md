---
id: T122
title: Assess automatic Windows browser restart and navigation denial
milestone: M2
status: ready
depends_on: ["T013"]
area: ["docs/research/windows-browser-restart.md", "docs/spec/sites.md", "docs/spec/content.md", "tasks/**"]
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

Planned only. No tests run.
