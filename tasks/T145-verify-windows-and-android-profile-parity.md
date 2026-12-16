---
id: T145
title: Verify Windows and Android profile behavior parity
milestone: M5
status: planned
depends_on: ["T133", "T135", "T136", "T137", "T141", "T142", "T143"]
area: ["tasks/T145-verify-windows-and-android-profile-parity.md", "docs/reviews/**"]
---

# T145 — Verify Windows and Android profile behavior parity

## Goal

Confirm end to end, with synthetic data, that Windows and Android apply the same profile, mode, multi-profile, read-only and essential-exception behavior and record the evidence for M5.

## Sources

- [profiles.md](../docs/spec/profiles.md), [apps.md](../docs/spec/apps.md), [sites.md](../docs/spec/sites.md), [folders.md](../docs/spec/folders.md), [study-mode.md](../docs/spec/study-mode.md); [ROADMAP M5 exit criteria](../ROADMAP.md#m5--profiles-and-rule-modes)
- Owner decisions [J1](../docs/spec/decisions.md#j1-linux-development-hold), [K2](../docs/spec/decisions.md#k2-android-protection-and-validation), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [N3](../docs/spec/decisions.md#n3-start-profiles-from-scratch), [OB B1](../docs/spec/decisions.md#ob-protection)
- Children of [T032](T032-plan-profile-runtime-and-editors.md): T129–T144

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Automatic blocking on launch is verified by T138 and T144 themselves and is not a prerequisite here.

In scope:
1. Run every consumer of `profile-composition.json` and `profile-modes.json` on Windows and Android and record results.
2. A scripted scenario on a disposable Windows VM and an Android emulator: empty start, two profiles in different modes, simultaneous sessions, ending one, read-only active editing, empty categories, Default Exceptions removal and Protected System Components, website restriction with an unsupported browser, and on Windows the folder behaviors FLD-003 to FLD-007. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).
3. A report under `docs/reviews/` listing each check as verified, not verified or failed. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1).

Out of scope: fixing defects (new tasks), release parity (T084), Linux (J1).

## Acceptance Criteria

1. The report lists each scenario step per platform with an outcome and evidence reference.
2. Every discrepancy has a linked follow-up task. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1).

## Checks

- `dotnet test FocusManager.Windows.slnf`; `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`; desktop UI tests defined by T017.
- Manual VM and emulator runs. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

None.

## Result

Not started.
