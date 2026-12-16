---
id: T147
title: Restart open Windows browsers at activation and a background Edge at release
milestone: M2
status: planned
depends_on: ["T013", "T122"]
area: ["src/Windows/FocusManager.Platform.Windows/**", "src/Windows/FocusManager.Agent/**", "tests/Windows/FocusManager.Platform.Windows.Tests/**", "tests/Windows/FocusManager.Agent.Tests/**", "docs/spec/sites.md", "docs/spec/platforms/windows.md"]
---

# T147 — Restart open Windows browsers at activation and a background Edge at release

## Goal

Site rules take effect at once in browsers that are already open when blocking starts, and Microsoft Edge stops enforcing them at once when blocking ends, even when Edge keeps running in the background.

## Sources

[OE E1, E1.1, E1.2](../docs/spec/decisions.md#oe-browsers-and-content), [sites](../docs/spec/sites.md), [T013](T013-support-major-browsers-on-windows.md) (policy writers and N1 restoration), [T122](T122-assess-windows-browser-restart.md) (safe restart per browser family), [N1](../docs/spec/decisions.md#n1-temporary-replacement-and-restoration).

## Scope

Created on 2026-12-16 from the owner's T013 live check (a gap from this session, allowed by P5).

In scope: after the agent writes site policies at activation, restart every affected browser that is running, using the per-family method that T122 found safe, with the unsaved-work warning and the actual-enforcement report that E1 requires. At release, after the policies are restored under N1, restart Microsoft Edge when its processes are still running with no open window, so the removed policies take effect. A browser that is not running is not started at activation; it applies the policies when the user opens it. Unit tests with fake process and restart ports; live checks on the isolated Windows VM with synthetic profiles.

Out of scope: strict extension-loss navigation denial (E4, T122 and its follow-ups), Opera/GX policy enforcement (T086), multi-profile runtime (T132), Linux (J1).

## Acceptance Criteria

1. When blocking starts with an affected browser open, the agent restarts it and the new policy is in force after the restart, for Chrome, Edge, Firefox and Brave; a closed browser is not started.
2. When blocking ends and Edge is still running in the background with no window open, the agent restarts it and the restored policies are in force; an Edge that is not running is not started.
3. The user is warned about unsaved work before a restart, and the reported enforcement state matches the actual state until the restart has applied the policies.
4. A failed or refused restart is reported and does not stop the session or leave policies unrestored; repeated activation and release cause no restart loop.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows, including restart-decision tests with fake process ports.
- Live checks on the isolated Windows VM with synthetic browser profiles: open and closed browsers at activation for each of the four browsers; Edge in the background at release; policy comparison before and after.

## Open Questions

None. E1.1 and E1.2 settle when to restart. T122 supplies the safe restart method per family; any family that cannot be restarted safely is returned to the owner through T122.

## Result

Planned only. No implementation or tests.
