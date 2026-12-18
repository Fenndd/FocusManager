---
id: T142
title: Adopt profile composition in Android application enforcement
milestone: M5
status: done
depends_on: ["T111", "T140", "T141"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/enforcement/**", "src/Android/app/src/main/java/com/focusmanager/android/service/**", "src/Android/app/src/test/java/com/focusmanager/android/enforcement/**", "tasks/T142-adopt-profile-composition-in-android-app-enforcement.md", "src/Android/app/src/main/java/com/focusmanager/android/FocusManagerApplication.kt", "src/Android/app/src/main/java/com/focusmanager/android/MainActivity.kt", "src/Android/app/src/main/java/com/focusmanager/android/apps/AppRuleRepository.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/blocking/AppDetectionPanel.kt", "src/Android/app/src/main/java/com/focusmanager/android/profiles/composition/ProfileCompositionEvaluator.kt", "src/Android/app/src/main/java/com/focusmanager/android/profiles/data/ProfileRepository.kt", "src/Android/app/src/test/java/com/focusmanager/android/profiles/data/ProfileRepositoryTest.kt", "src/Android/app/src/test/java/com/focusmanager/android/ui/profiles/ProfileManagementViewModelTest.kt", "src/Android/app/src/main/res/values/profile_adoption_status.xml", "src/Android/app/src/main/res/values-ru/profile_adoption_status.xml", "src/Android/app/src/main/java/com/focusmanager/android/ui/profiles/ProfileEditors.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/profiles/ProfileManagementScreen.kt"]
---

# T142 — Adopt profile composition in Android application enforcement

## Goal

Make Android application blocking and recovery use the effective restrictions of all active profiles in both modes, including Default Exceptions and Protected System Components.

## Sources

- [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state)–[SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [APP-001](../docs/spec/apps.md#app-001-blocking-launch), [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [AND-003](../docs/spec/platforms/android.md)
- Owner decisions [K2](../docs/spec/decisions.md#k2-android-protection-and-validation), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [OD D1/D2](../docs/spec/decisions.md#od-android)
- [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md), [T140](T140-implement-android-profile-storage-and-session-set.md), [T139](T139-implement-android-profile-composition-and-edit-guard.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Shared manifest, Gradle and string edits run sequentially with T110–T115.

T111 is accepted under S81: consume its tested source interfaces, consent and non-privileged delivery design, not the unverified real API 26/29/36 app-launch, BAL, Accessibility, foreground, cleanup or reboot results. Synthetic app-start checks do not substitute for the device matrix.

At handoff T140 was partial: only its verified v4 storage and session-set repository were inputs, never a presumed prior live adoption. T142 owns the atomic live cutover after the injectable T141 feature is available. Preserve and do not read/import legacy session and app/site rows in the new enforcement path; Default Exceptions overrides continue to use their existing storage. The existing receiver and action remain; recovery only resumes service for existing active profiles, not T144 auto-start. New visible starts and endings are normal-only until T103; unsupported or protected settings cannot insert or delete a session. A known already-active profile is a read-only Q4 no-op regardless of protection level. Restoring the runtime never applies unsupported or protected sessions before T103 and never deletes their saved rows; supported normal profiles remain independent.

T141's independently reviewed injectable feature port is consumed at `cb0a303`; its unverified on-device rendering/interaction on API 26/36 is not consumed. The joint checks mount it in the only launcher composition. After the author handoff, the single T141 test adapter uses the guarded end contract and its startup editor explicitly hides controls when saved preferences are unreadable. The two saveable selection declarations are read-only List values, with the same serializable ArrayList storage. Other staged UI remains its reviewed historical candidate.

In scope:
1. Replace T111's single-list decision with the T139 evaluator over T140 active sessions, with T110 Protected System Components and enabled ordinary defaults as inputs.
2. Immediate foreground blocking on each session start and on recovery after boot (SM-002, SM-003, D2); ending one session recomputes restrictions from the rest (SM-004).
3. Expose the effective website restriction state for T143.

Out of scope: website filtering (T143), automatic blocking on launch (T144), protection flows (T103), Linux (J1).

## Acceptance Criteria

1. Unit tests with fake usage events show intersection, union and mixed-mode blocking of packages, ordinary default removal taking effect, protected components never blocked and the foreground app blocked at session start.
2. A simulated boot restores two sessions; ending one leaves only the other's restrictions.
3. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes.
4. Emulator runs on API 26 and API 36 record the results, or report each as not verified. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.
- Emulator checks; record exact `adb` steps. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

None.

## Result

The staged T141 profile feature is mounted in the only launcher composition. The profile command port, application service and preserved boot receiver use the same Room active set. Legacy singleton sessions and old rule lists are retained without importing, clearing or applying them. The existing device-local Default Exceptions stay guarded by raw session presence inside their write transaction. Recovery starts no sessions and ignores T144 preferences.

New visible starts and ends are normal-only, checked against the authoritative rows in the same write transaction. A known already-active protected slot returns Q4 AlreadyActive without insert or source conversion (an all-existing request does not start the service). Protected or unreadable persisted rows remain stored but are not enforced or restored until their policy is supported. Readable ordinary sessions remain enforceable and their End controls stay reachable even with unknown peer sources, profile fields or startup preference modes. Raw active markers still prevent writes and duplicate starts. Unknown startup preferences remain unreadable rather than being reset.

The service evaluates exact package decisions with T139 intersections/unions and applies enabled ordinary defaults only to allowlists. T111 consent, live role lookup, grant checks and tokened focused-display acknowledgement remain. Changes to the active set invalidate stale requests and reevaluate the currently observed package where the source supports that read; Accessibility without Usage Access still sees new switches only. T143 receives site-restriction status without filtering, starting a browser or collecting page data.

Synthetic tests cover fake foreground UsageStats, recovery of an existing mixed Room set, end-one recomposition, stale legacy and auto-start rows, the Q4 mixed batch, protected/unknown filtering, and a visible normal End despite unreadable peer source/mode/protection/startup. At the implementation checkpoint neither emulator was tested; no owner device or database was modified, and T144 auto-start was unwired. See the later scoped emulator results below. The separate T111 API 29 gate remains open, and physical-device testing still belongs to T156.

Verified on Android source tree `050aee71b8ca916623c08692e32cf690db905ffc`: `.\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'` exited 0 in 3m21s. Debug and Release each ran 102 tests in 26 suites, with zero failures, errors or skips. Lint: 0 errors and 6 baseline warnings. Earlier interrupted and pre-repair results are not used as final evidence.

The integration agent provisionally accepted this independently reviewed increment on 2026-12-17. At `8339a1f` the profile repository became the sole live session authority for these callers. The additional integration check is recorded in [T140](T140-implement-android-profile-storage-and-session-set.md). The JVM and simulated boot evidence cannot establish native behavior.

The independently reviewed [limited emulator matrix, S60](../docs/spec/decisions.md#s60-record-the-limited-t142-emulator-matrix), tested the pinned Debug APK and only the inert packages A/B/C. **API 26:** two named normal app-only blocklists denied A/B with the focused blocker and allowed C, including after one real reboot with automatic startup off and before FocusManager was reopened. Ending one allowed its fixture and kept the other denied; ending the last allowed all three and removed the app-owned foreground service. **API 36: not verified.** The disposable emulator booted; the route isolation guard stopped before APK installation, grants, app launch or the recovery scenario. Both disposable profiles and their owned test resources were removed. The exact ordered ADB receipts are in the sealed evidence identified in S60. Native allowlist/mixed composition, ordinary defaults (including removal), protected system exceptions and immediate interception of an already-foreground app at manual Start remain unverified, in addition to the API 36 enforcement/recovery and end behavior.

**Owner acceptance (2026-12-17 18:58:47 UTC+01:00).** The owner accepted this bounded T142 result as done, with the remaining native cases explicitly deferred to the [owner manual QA checklist](../docs/reviews/owner-manual-qa.md). This records acceptance of the verified subset, not a successful API 36 or physical-device result.
