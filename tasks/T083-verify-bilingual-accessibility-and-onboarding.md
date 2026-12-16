---
id: T083
title: Verify bilingual RU/EN localization, accessibility, and onboarding
milestone: M12
status: planned
depends_on: ["T041", "T018", "T031", "T032", "T034", "T039"]
area: ["docs/release/bilingual-onboarding-acceptance.md", "tasks/T083-*"]
---

# T083 — Verify bilingual RU/EN localization, accessibility, and onboarding

## Goal

Run and record bilingual (Russian and English) localization, accessibility, and first-launch onboarding acceptance checks across Windows (Tauri UI) and Android (Jetpack Compose UI), with Linux UI verification moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, decision J1).

## Sources

[product.md](../docs/spec/product.md) (`GEN-002`), [platforms/windows.md](../docs/spec/platforms/windows.md) (`WIN-007`), [platforms/android.md](../docs/spec/platforms/android.md) (`AND-004`, `AND-007`), [telemetry.md](../docs/spec/telemetry.md) (`TEL-003`), and [owner decisions](../docs/spec/decisions.md) (`A5`, `J1`, `K1 Q9/Q16(a)`, `K2`, `L1`, `L4`, `L6`). Upstream UI and feature tasks: [T018](T018-migrate-screens-and-remove-winui.md), [T031](T031-plan-android-enforcement.md), [T032](T032-plan-profile-runtime-and-editors.md), [T034](T034-plan-protection-levels.md), and [T039](T039-plan-privacy-and-telemetry.md).

## Scope

In scope:
1. Audit English and Russian UI string catalogs on Windows (Tauri) and Android (Compose) to confirm `GEN-002` compliance: no hardcoded user-facing strings in code, complete RU/EN key parity, and no truncated/untranslated labels.
2. Verify required bilingual terminology and disclosures in both RU and EN:
   - `Default Exceptions` / `«Исключения по умолчанию»` and `Protected System Components` / `«Защищённые компоненты системы»` (`L6`).
   - Truthful per-category enforcement status and agent/version/authorization error states (`K1 Q9/Q16(a)`).
   - Android first-launch permission onboarding (`AND-004`: shows missing permissions and which features do not work as a result), prominent Accessibility disclosure and honest strict-mode limitations (`K2`), and manufacturer battery-optimization guidance (`AND-007`).
   - Registration telemetry consent prompts with distinct crash-reporting and usage-analytics choices and settings withdrawal (`L4`, `TEL-003`).
3. Execute core accessibility acceptance checks on Windows and Android: keyboard-only navigation and focus order on desktop, screen-reader/TalkBack/Narrator semantic labels on primary controls, and text scaling/contrast readability in both languages.
4. Record all results, defects (filed as separate tasks if out of scope), and limitations in `docs/release/bilingual-onboarding-acceptance.md`.

Out of scope: adding languages beyond English and Russian; modifying UI code directly during acceptance (file bounded fix tasks if defects are found); Linux desktop UI verification (explicitly deferred and marked `not verified` under `J1` hold).

## Acceptance Criteria

1. `docs/release/bilingual-onboarding-acceptance.md` records pass/fail evidence for RU and EN key parity, onboarding flows (`AND-004`, `AND-007`, Windows tray/startup `WIN-007`), `L6` exception labels, `K2` disclosures, `L4` consent prompts, and desktop/Android accessibility checks.
2. Zero missing translation keys or hardcoded user-facing strings remain in the audited Windows and Android UIs (or every gap is tracked in a linked follow-up bug task blocking M12 closure).
3. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): Linux UI checks.

## Checks

- Desktop and Android localization/UI test commands do not exist yet (will be established by `T017`/`T018` and `T009`/`T031`); run the documented desktop i18n/lint check and Android lint/string-parity checks once available.
- Manual walkthrough in both `en` and `ru` locales on Windows (Tauri UI + tray + Narrator/keyboard navigation) and Android (emulator + TalkBack/font scaling). Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): the same Android walkthrough on a physical device.
- Verify relative Markdown links and run `git diff --check`.

## Open Questions

None. (Linux localization/UI verification moved to [T155](T155-run-deferred-linux-work-after-j1.md), gated on lifting `J1`.)

## Result

Not started. Created by T041; no implementation or checks have been completed.
