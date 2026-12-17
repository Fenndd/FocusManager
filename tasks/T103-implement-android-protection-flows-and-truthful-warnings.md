---
id: T103
title: Implement Android protection flows, storage and truthful limit warnings
milestone: M7
status: partial
depends_on: ["T102", "T093", "T030", "T031", "T144"]
area: ["tasks/T103-implement-android-protection-flows-and-truthful-warnings.md","src/Android/app/src/main/java/com/focusmanager/android/protection/data/**","src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt","src/Android/app/schemas/com.focusmanager.android.data.FocusManagerDatabase/6.json","src/Android/app/src/test/java/com/focusmanager/android/protection/data/**","src/Android/app/src/test/java/com/focusmanager/android/profiles/data/ProfileStorageMigrationTest.kt","src/Android/app/src/main/java/com/focusmanager/android/ui/protection/**","src/Android/app/src/test/java/com/focusmanager/android/ui/protection/**","src/Android/app/src/main/res/values/protection_strings.xml","src/Android/app/src/main/res/values-ru/protection_strings.xml"]
---

# T103 — Implement Android protection flows, storage and truthful limit warnings

## Goal

Connect the Android protection domain to the app: persist protection state in Room, supply the Android time and visibility inputs, show the exit and emergency-exit screens, and present only truthful strict-mode limitations under the K2 policy-compliance rules.

## Sources

- [PROT-001](../docs/spec/protection.md#prot-001-four-protection-levels)–[PROT-010](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted), [AND-001](../docs/spec/platforms/android.md), [AND-007](../docs/spec/platforms/android.md), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state).
- [K2](../docs/spec/decisions.md#k2-android-protection-and-validation): Google Play compliant model; no promise to prevent uninstalling or disabling without technical and policy evidence; Accessibility is not blanket authorization for anti-disable behavior; settings, Play Store and installers are not exempt or blocked wholesale; mechanism acceptance needs emulator coverage; the physical-device check moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository). [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection) (exit wait only while the waiting screen is visible; display-off and device lock pause it).
- [T102](T102-implement-android-protection-domain-logic.md) (domain logic), [T093](T093-implement-android-trigger-runtime.md) (Kotlin protected clock and shared-vector tests), [T030](T030-research-android-advanced-capabilities.md) (strict-mode uninstall/settings evidence; owns any accepted anti-disable mechanism's own implementation task), [T031](T031-plan-android-enforcement.md) (session service and recovery tasks), accepted [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md).
- [ADR-0014 §6](../docs/architecture/decisions/0014-android-advanced-capabilities.md), [A7](../docs/spec/decisions.md#oa-windows) and [OD D5](../docs/spec/decisions.md#od-android) govern the limitations disclosed at initial strict setup and after material changes.
- Owner questions [P3 and P4](../docs/spec/protection.md#prot-002-friction), [P5](../docs/spec/protection.md#prot-004-strict-level), [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention), [P9](../docs/spec/protection.md#prot-005-emergency-exit) (missing or tampered local records, which Android clear-data and reinstall can cause).

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites. This delivery consumes only T093's verified clock port (not runtime or emulator checks) and T144's v5 Room lineage. This covers the storage portion of item 1, unregistered storage adapters, migration/transaction tests and the disconnected warning model and localized text from item 5. The warning model consumes T030 as research and the T102 protection level only, not a platform observation. Items 2–4, actual presentation of item 5, protected start/exit service and UI, live visibility/device/reboot checks and B7 backup or release handling stay open.

In scope:
1. Room entities, DAO and migration for protection state: the allowance ledger, the started-with protection (as P1(c) requires) and any resumable wait (P4(b)), with the P9 outcome for missing or corrupt records; state survives process death and `BOOT_COMPLETED` recovery.
2. Android adapters for the T102 ports (the protected clock itself comes from T093): visibility signals from the Compose lifecycle, display-off and device-lock broadcasts, and picture-in-picture or split-screen state as P4 defines.
3. Compose screens: protection level and parameter settings (mounted in the existing settings area; profile editors are T032 children), friction waiting screen with visible-time progress, code entry, strict state with emergency exit, and blocked-edit messages. English and Russian strings in the new resource files.
4. Gating of end-session, protection change and rule edit entry points in the existing session service by the T102 decision function.
5. A capability status that reports each strict-mode path as supported, partial, unsupported or unverified according to T030 evidence, with warning text that states limits truthfully (PROT-009, K2). Any anti-disable or settings-screen mechanism that T030 accepts is implemented by its own task, not here; until then the status is unverified or unsupported and no promise is shown.

Out of scope: the domain logic (T102); implementing uninstall protection or settings-screen blocking (T030 children, only if policy-compliant); profile/list editors and session recovery implementations (T031, T032 children); accountability partner (PROT-011); cloud sync of protection state; iOS; Linux.

## Acceptance Criteria

1. Instrumented or Robolectric tests show protection state and the allowance ledger survive process recreation and a simulated boot, and that the Room migration from the previous schema version preserves existing session state.
2. A friction, password and strict session each present the correct exit path in the UI; the waiting screen progresses only while resumed and the display is on and the device is unlocked, and resumes from the accumulated amount.
3. Device date changes select the correct quota ledger and rollback restores prior usage. Clock edits never shorten elapsed timers or exit waits.
4. The capability status and warnings match the T030 evidence: no text claims uninstall or disable resistance, or blocks an entire Settings, Play Store or installer, that T030 has not verified and accepted.
5. All strings exist in `values` and `values-ru`; `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android`.
6. Emulator checks are recorded as run or explicitly not verified (K2). Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- From `src/Android`: `.\gradlew.bat build testDebugUnitTest --no-daemon` (existing command; requires Android SDK and JDK 17/21).
- Instrumented test command: not yet created for this project; do not invent it. Record the actual command used once `T009`/`T031` tooling provides one.
- Manual on an emulator (K2) (physical-device part moved to [T156](T156-validate-on-physical-android-devices.md)): run each level, hide and restore the waiting screen, switch the display off, change the date and time, kill and restart the app, and reboot. Not verified until performed.

## Open Questions

- [P3/P4](../docs/spec/protection.md#prot-002-friction) (what counts as visible; resumable waits), [P5](../docs/spec/protection.md#prot-004-strict-level) (strict without an end time), [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention) (disclosure and acknowledgement) and [P9](../docs/spec/protection.md#prot-005-emergency-exit) (tampered records) gate the affected parts. T030 must first record which strict-mode mechanisms are policy-compliant.

## Result

**Protection storage and disclosure model; T103 remains partial.** Implemented the additive Room 5→6 migration with four device-local tables for the started-with snapshot, resumable waits, singleton emergency settings and a date-keyed allowance ledger. The generated v6 export preserves all 13 v5 tables, including the boot marker. No snapshot, deadline or rule is invented for any retained session. The existing active-set profile locks and normal-only command guards remain unchanged.

- The storage insert checks the current profile revision, a valid started-with configuration and a finite protected deadline for strict sessions. The exact serialized record must round-trip through the reader before either row is created. Only local credential hash metadata is retained, no plaintext credential or remembered phrase success. The private unregistered challenge adapters persist only accrued waits and never treat wall time or downtime as visible credit.
- An emergency handle is bound to the exact session, checked finite deadline, exact wait kind/UUID/required duration and a monotonic settings revision, including changes away and back. The date comes from the device-calendar port on explicit final confirmation. One Room transaction rereads those bindings and the typed ledger, charges and ends only the selected session, or rolls back both. Reaching zero, cancelling, duplicate confirmations and failures do not spend a use. A stale checkpoint requires deliberate discard; a damaged or newer row is never overwritten. There is no default-policy write on an absent or damaged setting; genuine absence of quota rows is a valid empty ledger.
- Missing, corrupt, newer and unavailable data are distinct outcomes. In particular malformed singleton keys, wait identity/discriminators or credential snapshot payloads do not get fixed up into usable data. B7's actual protected-backup recovery, scoped release and user reporting belong to future host wiring. Across a boot without separately restored protected deadline evidence the unregistered strict adapter refuses a commit; no persisted visible-time anchor is credited.
- Full offline Android Gradle build passed with **364/364 each** in Debug and Release (zero failed, errored or skipped), including 15 protection-storage and 4 migration tests per variant. The first run exposed file-backed fixture setup on Windows; shorter fixture paths and IO-only assertion reads fixed it without touching production code. Lint: 0 errors and 6 warnings outside the changed storage scope. The tests cover file reopening, a simulated boot refusing an unverified strict deadline, date rollover/rollback, exact cancellation and grant isolation, changed settings, concurrent Room handles, a forced failed end rolling back the debit, corrupt/future records, and preservation of v5 rules, prior sessions and the boot claim.
- Exact tested staged source tree: dfb08ad5505a9d0f3e36f8c9288daf74972639c2. Only the generated Room schema and this task evidence note were staged afterward. The v6 schema SHA-256 is E51B2A4896AA6AAECDABC6F22BBFB1E96631B4593294815157FECFDBC2E90987.

Independent review confirmed the exact storage candidate `8d90c52` and both test reports. The integration agent also compared the v5 upgrade with fresh v6 under SQLite: all 17 table structures matched and the existing boot marker remained intact.

**AC4 and AC5, disclosure portion (delegated Astra 6.3 xhigh).** The isolated `ui/protection/StrictDisclosure.kt` model returns the same complete limitations at initial strict setup and after a material change, and no strict disclosure for other levels. Removal prevention, disable prevention and control of Android Settings are unsupported (T030, ADR-0014 §6). In-app exit checks and protected timing remain unverified on devices. Only the protection level is used; stored consent, permissions or synthetic flags cannot promote the capability. The model neither enables strict sessions nor records acknowledgement.

- The eight entries in each `protection_strings.xml` cover actual limitations, including loss of permissions, force stop, clear storage, uninstall, safe mode and the potential impact of Android 17 Advanced Protection on accessibility features. No instructions to bypass restrictions or claims of control over system apps are included.
- From `src/Android`, `.\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain "-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8" -Pkotlin.compiler.execution.strategy=in-process` passed on tree `aefce17ba61d8ed1be020d66ae144301332e47a8`. Debug and Release each passed **440/440** tests, including two `StrictDisclosureTest` checks and two `StrictDisclosureResourcesTest` checks resolving compiled EN/RU resources under Robolectric, with zero failures, errors or skips. Lint: 0 errors, 6 warnings outside the changed files. Only this evidence record changed after the build.

No service or screen was wired or run, no permissions/system settings changed, and no existing VM, emulator or physical device was started. Actual display at setup and on changes, live visibility and elapsed-time evidence, resumable runtime after actual boot, B7 release/backup, protected UI/command authorization and emulator acceptance remain open under T103. T156 still owns physical-device verification.
