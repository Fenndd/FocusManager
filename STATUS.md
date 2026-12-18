# Current Status

Updated: 2026-12-18.

## Current Focus

**Integrated task count:** 158 total; 86 done and 6 cancelled. The 66 remaining tasks comprise 11 partial, 47 planned, 8 blocked. [S81](docs/spec/decisions.md#s81-accept-reviewed-implementations-and-defer-complex-verification) and [S91](docs/spec/decisions.md#s91-provisionally-accept-t115-own-app-onboarding-and-battery-guidance) record provisionally accepted implementations with unrun owner QA; a partial result alone does not count as closure.

The owner resumed prepared implementation on 2026-12-17 and delegated technical decisions, testing and provisional acceptance to subagents. [Section S](docs/spec/decisions.md#s-delegated-implementation-decisions---2026-12-17) records those decisions separately from owner answers [Q](docs/spec/decisions.md#q-owner-answers-to-the-acceptance-queue--2026-12-16) and [R](docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16). Task files and the [roadmap](ROADMAP.md) track integrated results; work in isolated branches does not imply acceptance.

- Local baseline: `9ee71b6`. The previous acceptance pass is [T148](tasks/T148-record-second-delegated-acceptance.md). T003, T007, T013, T154 and T158 are done. The owner accepted ADR-0009 through ADR-0016 subject to Q5 and R, including the R1 condition. T113 and T146 are cancelled.
- [T006](tasks/T006-add-ci-workflow.md): provisionally accepted on the T154 hosted Windows job at `9597883` (run 49910122684); no later push or hosted check is implied. At the local baseline, 1,470 shared tests passed on Windows and both Node contract checks passed.
- [T151](tasks/T151-apply-owner-answers-to-protection.md) is done under [delegated task acceptance](docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting) after the post-review shared run (1,478 passed, none skipped) and independent migration checks. T151 introduced v2 profiles and local sessions; T152 and T150 supersede the profile version only. Host enforcement and UI remain separate.
- [T134](tasks/T134-define-profile-and-session-ipc-contract.md) is done for the 13 profile/session command pairs. The corrected scoped contract run passed 92 tests; the eight legacy host cases remain under T047. No handlers, live controls or main cutover were accepted.
- [T152](tasks/T152-apply-owner-answers-to-statistics.md) is done: v3 profile weekdays, record-time calendars, open-day grace and SQLite v9. Shared and selected contracts passed against the integrated session changes. Platform statistics collection and UI remain separate.
- [T150](tasks/T150-apply-owner-answers-to-schedules-and-combination.md) is done for device-local schedules, v4 profile validation, SQLite v11 migration and bounded network retention: 1,554 Shared plus 92 selected IPC tests, generated types and profile examples passed. No live adapter or host claim.
- [T140](tasks/T140-implement-android-profile-storage-and-session-set.md) is done: additive Room migration, transactional management, simulated restart and replacement of the single session source. A combined offline build passed 125 tests per variant, including T141/T142, T114 matching and T093 timer tests. This is not live delivery evidence.
- [T102](tasks/T102-implement-android-protection-domain-logic.md) is done for the pure Kotlin domain. Each variant passed all 309 tests including 164 policy and 20 emergency cases. The T103 storage adapter does not enable protected starts.
- [T141](tasks/T141-implement-android-profile-screens.md) is done after the independently reviewed mounted profile screens on API 26 and 36, bilingual resource checks and the exact offline build. API 36 also verified normal empty-profile start, active read-only and end-one/end-last in the UI. No permission, enforcement, real recovery or minimum-device certification.
- [T144](tasks/T144-start-android-automatic-blocking-on-launch.md) is done for opt-in launch once per boot and separate recovery. Room v5, selection, duplicate handling and rollback passed in the offline build (139 tests per variant). Boot delivery and foreground service behavior on a device remain unverified.
- [T059](tasks/T059-research-optional-windows-account-switch-restriction.md) is done as a feasibility study. The owner was informed that the documented options did not meet per-session isolation. No restriction was enabled.
- T121, T123 and T127 are done. The owner decisions in O and P supersede earlier proposals.

## Obstacles

- [T157](tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md): research accepted. The owner selected [no service and the administrator Task Manager limit](docs/spec/decisions.md#s50-validate-the-no-service-direction). Validate the standard-user direction first; no product implementation or installation was approved. T048 and dependent paths remain unstarted pending usable non-elevated startup and correct account/session routing evidence.
- [T047](tasks/T047-add-contract-versioning-and-agent-info.md) is provisionally accepted as implemented (S81): the wire schema and types passed 49 targeted contract/mapper tests and both Node checks. The unfiltered Windows suite, including real registry operations, is deferred to the owner's final isolated QA. This accepts the contract, not live transport.
- [T122](docs/research/windows-browser-restart.md) is partial. Archived harness exports match all six baselines after each of four clears and at the final export. The Windows test VM remained off for insufficient memory. No safe per-family automatic restart, continuous strict denial or loss/recovery proof; T147 must wait.
- [T136](tasks/T136-implement-desktop-profile-list-and-editors.md) remains planned. [S69](docs/spec/decisions.md#s69-prepare-the-detached-desktop-profile-website-draft-section) records the detached EN/RU website draft section (59 Node tests, TypeScript and contract drift check); [S72](docs/spec/decisions.md#s72-distinguish-fixed-and-user-recursive-folder-roots-in-drafts) adds the detached profile-folder section (67 Node tests, TypeScript and contract check). No route, persistence, agent or native UI is wired.
- [T018](tasks/T018-migrate-screens-and-remove-winui.md) remains planned. [S67](docs/spec/decisions.md#s67-prepare-the-detached-desktop-website-rule-editor) records a verified detached website editor source slice (47 Node tests and locked TypeScript); the [S72](docs/spec/decisions.md#s72-distinguish-fixed-and-user-recursive-folder-roots-in-drafts) folder control edits existing draft rows only. Neither is mounted, and T016, native picking and WinUI cutover remain open.
- [T109](tasks/T109-share-site-input-normalizer-in-core.md): [S93](docs/spec/decisions.md#s93-enforce-the-stored-website-pattern-length-in-shared) applies the profile contract's 255-code-point ceiling in the shared normalizer used by WinUI. All 33 targeted cases passed; the WinUI editor was not run and T018 remains planned.
- [T017](tasks/T017-bootstrap-tauri-desktop-ui.md) is done with its listed residual checks transferred to the owner under [S66](docs/spec/decisions.md#s66-transfer-t017-and-t114-native-checks-to-the-owner). The earlier locked Windows executable and Rust matrix (8/8/9/9) passed. The earlier tray-registration correction passed 16 Node tests and an offline TypeScript/Vite build. Delivered tray events now also defer reconciliation behind pending window commands ([S74](docs/spec/decisions.md#s74-reconcile-delivered-tray-events-after-pending-window-commands); 70 Node tests, TypeScript and contract check). An unconfirmed bootstrap mode now withholds window session claims and controls ([S78](docs/spec/decisions.md#s78-withhold-desktop-session-controls-until-mode-is-confirmed); 77 Node tests, TypeScript and contract check). A delivered window-focus event now discards stale session observations before a guarded refresh ([S82](docs/spec/decisions.md#s82-refresh-the-session-snapshot-when-the-desktop-window-regains-focus); 80 Node tests, TypeScript and contract checks). The existing embedded x64 Windows Debug synthetic fixture [S64](docs/spec/decisions.md#s64-build-the-inactive-windows-qa-fixture) predates these corrections; no new native build, production build or interactive launch was verified. The [manual QA checklist](docs/reviews/owner-manual-qa.md) retains launch, tray/menu, synthetic pipe and live EN/RU in the existing isolated VM. No real service or T052 verification.
- [T153](tasks/T153-apply-owner-answers-to-session-set-and-explorer.md) is provisionally accepted as implemented (S81): startup selection and fixed Explorer behavior passed synthetic checks. Unfiltered Windows verification remains open.
- [T111](tasks/T111-implement-android-baseline-app-enforcement-and-recovery.md) is provisionally accepted as implemented (S81). The two Android build variants each passed 75 tests. Native AC2–4 remain owner QA across API 26/29/36; T142's narrow API 26 result does not establish that matrix.
- [T103](tasks/T103-implement-android-protection-flows-and-truthful-warnings.md) is partial. Room v6 stores the protection snapshot, checkpoint, local settings and dated allowance. The storage build passed 364 tests per variant. A separate AC4 slice passed 440 tests in each variant and checked the unmounted bilingual warnings about unsupported consumer controls and unverified in-app behavior. Authorization UI, lifecycle adapters, clock measurements, protected activation, recovery and emulator validation remain open.
- [T107](tasks/T107-implement-android-local-statistics-store-and-collection.md) is partial. Android statistics replay passed all 21 shared cases; local Room v7 reopen, 91-day retention, synthetic app observations, exact event/receipt deduplication and explicit local clear passed. The current candidate passed 426 tests in both variants. An earlier run of the same candidate observed a SQLite lock in the T103 contention fixture; the subsequent complete run passed it. Live Usage Access, lifecycle wiring and emulator checks remain open.
- [T108](tasks/T108-implement-android-statistics-screens.md) is partial. Detached views use supplied coverage with an exact T107 snapshot; stored data cannot prove a total or zero. The active view range and off-main projection are verified in selected offline Debug tests, including frozen inputs and stale results. The optimized retained-history projection preserved the synthetic outputs and passed the 16 selected statistics cases in [S70](docs/spec/decisions.md#s70-check-the-own-notice-adapter-and-retained-statistics-projection). Superseded history scans stop at bounded checkpoints ([S79](docs/spec/decisions.md#s79-stop-superseded-android-statistics-history-scans), 18 focused Android Debug cases). No mounted route, live collector, settings actions or device rendering proof.
- [T115](tasks/T115-implement-android-permission-onboarding-and-battery-guide.md) is provisionally done for reviewed own-app onboarding and battery guidance ([S91](docs/spec/decisions.md#s91-provisionally-accept-t115-own-app-onboarding-and-battery-guidance)). Home provides revisitable permission guidance and explicit standard Settings steps, app Accessibility status, optional own-notification guidance and the explicit API 37+ Advanced Protection check. The seven APM paths, public compile SDK symbols and 60 EN/RU keys were checked statically; the six authored cases, current Android build and owner native QA did not run. Site filtering and site consent are unimplemented in T114.
- [T112](tasks/T112-implement-android-site-vectors-and-method-selector.md): [S95](docs/spec/decisions.md#s95-use-one-android-literal-parser-and-bound-new-site-rule-patterns) unifies Android IPv6 parsing and bounds new stored patterns, without removing support for valid retained entries. Android/Room/native checks remain deferred; T114 enforcement is unchanged.
- [T114](tasks/T114-implement-android-browser-accessibility-site-filtering.md) is partial: only the synthetic result is provisionally accepted. Under [S66](docs/spec/decisions.md#s66-transfer-t017-and-t114-native-checks-to-the-owner), dependent work need not wait for the owner-run API 26/29/36 matrix. The live Accessibility / committed-navigation bridge, browser enforcement and disclosure/consent still need implementation and are not verified.
- [T070](tasks/T070-implement-android-notifications-and-blocked-inbox.md) is partial. The repeat policy, own-notice text, isolated preference and detached control are joined by a fakeable own-notice dispatch contract. Unsupported or unknown inputs do not send. The Android adapter for the dedicated channel passed the 19 selected notice cases in [S70](docs/spec/decisions.md#s70-check-the-own-notice-adapter-and-retained-statistics-projection). The first acknowledged, still-visible application block and E8 setting now share the own-app notice runtime ([S76](docs/spec/decisions.md#s76-connect-own-app-notices-to-a-still-visible-blocking-screen); 40 selected Debug tests). [S96](docs/spec/decisions.md#s96-distinguish-an-android-notice-preference-loading-state-from-a-read-failure) separates a pending first preference read from failure (source and locale review only). Native permission/channel behavior and delivery, website/content producers, third-party listener/inbox and emulator checks remain open.
- [T143](tasks/T143-adopt-profile-composition-in-android-website-filtering.md) is partial. The compiled EN/RU runtime summary now warns when active profiles contain website rules but no filter is mounted. The 22 site tests in [S68](docs/spec/decisions.md#s68-verify-android-site-warning-and-battery-guidance) passed. No live browser input, SITE-006 enforcement, native rendering or emulator coverage.
- [T142](tasks/T142-adopt-profile-composition-in-android-app-enforcement.md) is done with its listed limits accepted by the owner. Scoped API 26 app enforcement, recovery and ending sessions were verified in [S60](docs/spec/decisions.md#s60-record-the-limited-t142-emulator-matrix); app behavior on API 36 is still not verified. The [manual QA checklist](docs/reviews/owner-manual-qa.md) keeps the broader cases. T111 API 29 and T156 remain separate.
- [T086](tasks/T086-implement-windows-opera-site-policy.md) is partial: 12 in-memory Chromium policy checks passed. The supported catalog and unsupported matcher remain unchanged. No real registry proof or isolated Opera-family matrix; keep the unsupported fallback.
- [T089](tasks/T089-implement-shared-schedule-network-and-trigger-combination.md) is provisionally accepted as implemented (S81): the wall-source guard prevents a schedule start from stale or missing wall data but preserves a protected in-process countdown (45 Shared Core schedule cases in [S75](docs/spec/decisions.md#s75-require-an-observed-wall-clock-before-opening-a-schedule-occurrence)). Minimum Windows build 19045 IANA resolution remains unverified.
- [T149](tasks/T149-apply-owner-answers-to-limit-engines.md) is provisionally accepted as implemented (S81): per-target counters and limit decisions passed shared tests. Old rule-level totals without sufficient provenance cannot be attributed to individual targets. A pending cross-date replay does not erase exhaustion already proven by the readable current-day union ([S71](docs/spec/decisions.md#s71-keep-a-proven-time-budget-exhaustion-during-an-uncertain-replay); seven focused synthetic tests). The full isolated Windows suite is still open.
- [T093](tasks/T093-implement-android-trigger-runtime.md) is partial. The earlier 133 synthetic cases and 893 steps cover timers, schedules and limits. Room adds local timer checkpoints and a transactional trigger usage/launch counter ledger. A retained overlap does not mask already-proven current-day exhaustion ([S73](docs/spec/decisions.md#s73-check-android-detection-grants-and-retained-budget-replay), 15 focused Room and budget cases). [S83](docs/spec/decisions.md#s83-android-time-evidence-stays-separate-from-protected-timer-actions) adds local clock inputs with four direct synthetic JVM passes. Startup reads only the boot count. [S86](docs/spec/decisions.md#s86-bind-android-timed-manual-starts-in-storage-before-mounting-expiry) adds an unmounted Normal manual timer storage binding: three pure checks passed, five Room cases were not run. [S89](docs/spec/decisions.md#s89-restrict-android-timer-reconciliation-to-its-sole-manual-owner) adds a bound-only reconciler with four pure checks passed and one Room case unrun. [S92](docs/spec/decisions.md#s92-run-android-manual-timer-reconciliation-only-in-the-existing-foreground-service) calls it only from the already-foreground service, with four pure checks and a host SQLite wake projection fixture; Room/Android integration was not run. [S94](docs/spec/decisions.md#s94-separate-android-timer-worker-health-from-the-status-of-an-exact-timer) separates process health from the exact-generation status read (six worker and four status projection tests in direct JVM slices); the new delegate and native Room/service are unrun. No timed-start command or platform wake is implemented; native delivery is unverified. Host fixture migration and roundtrips do not verify runtime adoption, live measurements, default-WAL recovery, alarms, Doze or emulator behavior.
- Owner QA: T089 still needs IANA resolution on Windows 10 22H2 build 19045, not a Windows 11 substitute. T116 and T117 remain partial because the live observations are part of the research deliverables themselves.

## Verification and owner handoff

Agents implement, batch independent review and correct findings. Use lightweight checks where useful. Complex live, VM, emulator, cross-platform and end-to-end checks belong in the [owner QA checklist](docs/reviews/owner-manual-qa.md) for after implementation; do not report them as passed or duplicate them now. Physical Android T156 and Linux J1 holds remain.

## Next Step

The prior local `main` checkpoint was `ddd83aca`; no push was performed. Compare `main` and `dot/focusmanager-integration-20261217` before resuming. The active integration checkout is `focusmanager-dot-20261217/integration`. Prior isolated worktree names below refer to verification evidence, not necessarily active branches. Code checkpoints: `c74e5ed` (T152, including T153 and T111), `7d65e10` (T140 data), `f2af30d` (T086 isolated candidate), `1859c39` (T149; 1,526 Shared tests after the final correction). At `721137e` (including T141, T114 and T150), the integration agent reran 1,554 Shared, 92 IPC/mapper, 10 synthetic resolver, 12 in-memory Opera and 5 Desktop Node tests: 1,673 passed, no failures or skips. Generated output, profile validation and Desktop type checks passed. That earlier check did not include Android. No unfiltered Windows suite or hosted CI run. Compare branch heads and working changes against these pins before resuming; never overwrite another agent's uncommitted changes.

At `aab2705` (Android tree `5ca329db5788`), the integration agent ran the bounded offline Android build, unit tests and lint. Debug and Release each passed all **411 tests**, with zero failures, errors or skips. Test identities matched the union of the isolated T103 and T107 suites. All 166 translatable EN/RU keys and format placeholders matched. Lint reported no errors and six warnings. This is a local build and simulated data check, not AVD, physical-device, real permission, service delivery or interactive browser evidence.

At `18dbb5c` (Android tree `aa2568922d1c`), the next bounded offline Android build, lint and both variants covered the T107 local history, T070 repeat-notice policy and T108 fake-reader presentation together. Debug and Release each passed all **449 tests**, zero failures, errors or skips. Test identities matched the three independently reviewed standalone results after reconciling the old v5-to-v6 fixture name with its v5-to-current replacement; 178 EN/RU keys and format placeholders matched. Room v7 retained the independently checked 17 existing schema definitions and four empty additive tables on migration. This does not mount a collector, notification sender or statistics screen, or prove Android permissions or device behavior.

The following combined run at `f2139b6` (Android tree `d43c871ec9be`) adds the isolated T103 warning resources and tests. Debug and Release each passed all **453 tests**, with no failures, errors or skips, and the test identities match the earlier combined run plus exactly four independently reviewed disclosure checks. All 186 EN/RU keys and format placeholders matched. Lint reported no errors and the same six warnings. No warning screen or protection was activated.

The next combined offline Android build at `921f877` (Android tree `c11138c51b87`) covered the T115 permission labels, T070 notice text and T093 timer checkpoint migration. Debug and Release each passed **473 tests** with zero failures, errors or skips: the prior 453 plus eight permission, six notice and six timer/migration tests, matching the independently reviewed standalone identities. All 230 EN/RU keys and placeholders matched. Lint had no errors and the same six warnings. Room v8 retained the 21 earlier entities and seeded rows. The migration test used the normal builder; a separate reopen fixture used a test-only TRUNCATE journal after a host WAL setup failure. This does not verify default-WAL recovery, a mounted UI, delivery, permissions or any physical or emulated device.

At `4313210` (Android tree `b5bec7fef00f`), the next offline build combined the T108 detached statistics panels and T070 private preference adapter. Debug and Release each passed **489 tests** with zero failures, errors or skips. The exact test identities matched the previous 473 plus 6 chart/resource checks and 10 synthetic file checks. All 252 EN/RU strings and both plural resources matched, including placeholders and language-specific quantity forms. Lint retained the same six warnings and no errors. This verifies compiled Compose code, not actual rendering, and local file roundtrips, not a settings screen or notification delivery.

At `2e4ccbd` (Android tree `b6af2d315d36`), the combined offline build covered T115 diagnostics, the T070 notice control and T093 counter-ledger storage. Debug and Release each passed **504 tests** with zero failures, errors or skips. The exact test union consists of the previous 489 plus 1 diagnostics, 6 notice-control and 8 ledger/migration checks. EN/RU resource and plural checks passed, and lint reported the same six warnings and no errors. Room v9 preserves all 22 earlier entities and their seeded rows; the new ledger is empty at migration. Android or device-hosted UI rendering, permissions, notification delivery and runtime capture are not established by this check.

At `a2dfbdd` (Android tree `60fa92671989`), the combined offline build covered the T108 local-stats read adapter and T070 own-notice dispatch port. Debug and Release each passed **515 tests** with zero failures, errors or skips. The exact test union consists of the previous 504 plus 3 local read and 8 fake-dispatch checks. All 263 bilingual strings and both plural formats match; Lint analysis passed with six unchanged warnings and no errors; Gradle reused the byte-identical report. This verifies read-only local fixture behavior and synthetic own-notice outcomes, not live coverage, a mounted route, platform permissions or OS delivery.

The T115 own-app snapshot was verified at 06d2754 (Android tree 59a814f0fc88). The integrated Android subtree is byte-identical to the independently reviewed standalone build, so the exact build evidence is reused, not reported as a second run. Debug and Release each passed **521 tests**, including the previous 515 and 6 synthetic gateway checks, with zero failures, errors or skips. Lint had no errors and the same six warnings. The Room schema and bilingual resources are unchanged. This verifies compiled but unmounted code and an injected gateway, not live system access, permission, delivery or device behavior.

- Android: T141 (`cb0a303`) and T142 (`8339a1f`) now share the sole session repository. T144 (`125e289`) now shares the boot claim between the receiver and first visible opening. Keep automatic starts separate from recovery and preserve unreadable state.
- T115 supplies a synthetic permission mapper (`d20da70`) and detached bilingual status rows (`046b3a5`). T107 (`9ffe01f`) verifies the aggregation cases independently of actual Usage Access and lifecycle checks. T107 history (`8ee346b`) adds only four local Room v7 tables and an injected app-only stream. It preserves the 17 earlier tables and keeps permission loss separate from observed zero. The unmounted same-Room app-usage store now rejects old capture generations after an explicit clear in synthetic tests. A collector still needs its live coverage and lifecycle gate and must retain the original capture lease. T108 may consume the checked reader and unavailable-state distinction only, not app lifecycle, native permission, real collection or device evidence. The delayed-read regression now verifies original caller coverage and profile-name inputs after refresh begins, and a superseded queued projection cannot publish. See [S61](docs/spec/decisions.md#s61-verify-the-detached-android-range-and-site-guards) for the exact focused Android batch.
- T114 (`t114`, `491097d`): keep pure matching separate from any live Accessibility changes. T143 (`1ed4125`) adds pure policy composition but does not close the T114 live browser matrix.
- T149 and T150 integrated from `792860b` and `a075e8e`. T093 timers (`2cb9ddc`) supply only the reviewed clock port and loader to T102 (`t102`, base `f9ca092`). Scheduling, Wi-Fi and combination logic (`f4cd9b1`) preserve those interfaces. Budget and launch rules (`8ecc52e`) use synthetic ledgers only. Room v8 (`0806b49`) adds timer checkpoints only. Keep the T093 runtime and device checks open. T102 (`cf1ea32`) passed those checks without using timed-session reboot credit for an exit challenge. T103 (`8d90c52`) now adds Room v6. No activation until the user has a verified exit and recovery path. Keep protected waits and allowances local.
- Windows agent (`opera`): T086 isolated candidate integrated from `dc5857e`. Do not remove the production fallback before the [live family checks](tasks/T086-implement-windows-opera-site-policy.md).
- Windows agent: reuse only the existing [T055](tasks/T055-verify-windows-sqlite-startup-and-restarts.md) test VM, with stable free memory of at least 6.5 GiB and other builds paused. The SDK images alone are not test definitions. The usual Android locations and tool listings contained none, but a project-only Android API 29 fixture matching T112 was found in the original test evidence directory. API 26 and 36 definitions have not been found. Reuse API 29 only for the approved read-only synthetic scope, with the single resource slot and stable 6.5 GiB headroom; no creation, lock changes, saved-state changes or personal data. The initial API 29 launch was skipped because the installed launcher's handling of existing boot markers in read-only mode was not established. No emulator or ADB session ran.

Serialize subsequent overlapping schema, migration and vector work. Do not start T147 on incomplete T122 evidence. [P5](docs/spec/decisions.md#p5-final-clarifications-and-session-boundary) still excludes unrelated planning and commercial work. [Release group I](docs/release/owner-release-questions.md) stays parked; no push is authorized.

### Continuation after this batch

1. Continue implementation of T093 and T114 with their declared providers accepted. T115 is accepted within its own-app scope (S91), without lifting the T114 exclusions or T107’s remaining T103 gate. Mount only the inputs covered by each task's Scope; retain consent, data-minimization and no-service constraints. T094 is not ready until it can consume T093; T132 is still gated by T048 and T137 by T136. The T132/T135/T136/T018 cutover and WinUI removal are not authorized by acceptance of an upstream implementation.
2. T047, T149 and T153 share one outstanding unfiltered Windows suite in the [owner QA checklist](docs/reviews/owner-manual-qa.md). S51–S56 document earlier attempts, not an instruction to boot the VM or repeat diagnostics. T089's minimum-build IANA check and the R1 standard-user check are separate.
3. Preserve the SQLite v7–v11 upgrade path and serialize schema/migration edits. Shared and targeted evidence remains scoped; when a check is deferred, record it as unverified, not passed.
4. T070's own-app notice producer is mounted under S76; third-party notification collection/inbox is not implemented. T111/T142 acceptance and T144 launch/recovery do not imply native consent, delivery or a general API 26/29/36 pass. Use the existing owner checklist and task-specific limitations.


All earlier reports below are historical, not the current queue.

## Historical Autonomous Orchestration State — 2026-12-12

Owner decision [M1](docs/spec/decisions.md#m1-completely-free-product-data-monetization-planning-deferred) (2026-12-11) recorded: no subscriptions, completely free product; data-monetization (StayFree-like model with possible extensions) is deferred to a separate planning session. `T024` and `T040` are `cancelled`.

No task is currently `in_progress` (paused after Wave 7 Batch B integration & verification, before Batch C, per coordinator reporting instruction; critical ADR acceptances `ADR-0009`–`ADR-0016`, `review` -> `done` transitions, `T013` conflict-policy decision, service implementation `T047–T052`/`T016`/`T018`, external publication/billing, commits/pushes, and `J1` Linux hold remain reserved for the owner).

Blocked (`2026-12-12`):
- [T013](tasks/T013-support-major-browsers-on-windows.md) (`blocked`): `ChromePolicyRegistry.ClearWhitelistAsync` (`lines 77-78`) and `FirefoxPolicyRegistry.ClearWhitelistAsync` (`line 99`) delete entire `URLAllowlist`/`URLBlocklist` and `WebsiteFilter` subkey trees even during empty-site `ClearWhitelistAsync` / `SiteEnforcer.ApplyAsync([])`, and `ApplyWhitelistAsync` clears values unconditionally without tracking FocusManager ownership (`WIN-005`). Coordinator isolated temporary xUnit probe `UnownedPoliciesSurviveClear` (seeding `42=other.example` under each scoped `URLBlocklist` or `WebsiteFilter\Block` in `HKCU\Software\FocusManager.Tests\<guid>` and calling `ForRegistryPrefix(scope.RootPath).ClearWhitelistAsync()`) **FAILED** (`6` expected surviving -> `0` actual). Added persistent isolated regression-evidence tests `WindowsBrowserPolicyRegistry_EmptySiteClear_DeletesPreexistingUnownedPolicies_DefectEvidenceT013` and `SiteEnforcer_EmptyWhitelistApply_DeletesPreexistingUnownedPolicies_DefectEvidenceT013` (`6` seeded -> `0` surviving; zero live enforcement, zero real `HKCU\Software\Policies` modifications, zero tool installs, and zero user data edits); owner asked in [WIN-005](docs/spec/platforms/windows.md#win-005-website-blocking-method) for preexisting-policy conflict behavior. `[T055]` also remains `blocked`.

Completed into `review` on 2026-12-12 (Wave 7 Batch B; `.NET 10.0.201` Windows/Shared scope only, `ADR-0014`–`ADR-0016` remain `Proposed`):
- [T007](tasks/T007-migrate-to-dotnet-10.md) (`review`): migrated Shared and Windows desktop solutions, projects, `global.json` (`10.0.103`, `latestFeature` resolving to `10.0.201`), NuGet packages (`Microsoft.Data.Sqlite` / `Extensions.*` / `System.Management` `10.0.16`, `Microsoft.WindowsAppSDK` `1.8.260921001`, test SDK `18.13.0` / xunit `2.9.3`), `scripts/windows/Start-FocusManager.ps1`, and `docs/architecture/README.md` from .NET 8 to .NET 10 LTS (strictly Windows/Shared only; zero Linux edits and zero Linux validation under `J1`; interactive `Start-FocusManager.cmd` remains unverified pending `T055`).
- [T030](tasks/T030-research-android-advanced-capabilities.md) (`review`): completed primary-source Android `API 26–36+` & Google Play feasibility research (`docs/research/android-advanced-capabilities.md`) and proposed [ADR-0014](docs/architecture/decisions/0014-android-advanced-capabilities.md) covering `L4`-bounded `AccessibilityService` (`CNT-001`/`CNT-002`), `NotificationListenerService` + offline `L5` inbox (`CNT-003`), `UsageStatsManager.queryEvents()`/`elapsedRealtime()`/`BOOT_COUNT`/`NetworkCallback`/`GeofencingClient` triggers (`TRG-003`–`TRG-005`), and `K2`-`unsupported` `PROT-007`/`PROT-008` boundaries; updated `android.md`, `content.md`, `protection.md`, `triggers.md`, and `decisions/README.md` (`K2` emulator/device runtime validation deferred to `T069`/`T070`/`T093`/`T094`/`T103`).
- [T116](tasks/T116-research-windows-keyword-and-section-filtering.md) (`review`): completed Windows `CNT-001`/`CNT-002` research (`docs/research/windows-content-filtering.md`) and proposed [ADR-0015](docs/architecture/decisions/0015-windows-content-filtering.md) (`HKCU` baseline + URL-only companion MV3/WebExtension with `webNavigation` SPA hooks, offline-cached rule updates per `L2`, and no visible-text scraping per `L4`); recorded host browser inventory (read-only) and gating questions in `docs/spec/content.md` (`T066`); live browser runtime remains unverified without policy/browser changes.
- [T117](tasks/T117-research-windows-blocked-notification-suppression.md) (`review`): completed Windows `CNT-003`/`L5` notification research (`docs/research/windows-notification-suppression.md`) and proposed [ADR-0016](docs/architecture/decisions/0016-windows-notification-suppression.md) (`SessionHelper` user-session `UserNotificationListener`, MSIX/signed Sparse Package `19041+` requirement, honest reactive Action Center dismissal without global DND substitution, and local-only non-bypassing UI); recorded gating questions in `docs/spec/content.md` (`T067`); live WinRT runtime prototype remains unverified.
- [T078](tasks/T078-define-os-browser-and-region-support-matrix.md) (`review`): created proposed [docs/release/support-matrix.md](docs/release/support-matrix.md) preserving all OS/browser/channel/region decisions for the owner with explicit `> ❓ Question:` blocks, `J1` Linux hold, `A4`/`K1 Q14`/`M1`/`T013` gates aligned.

Completed into `review` on 2026-12-12 (Wave 7 Batch A; `T013` moved to `blocked` above):
- [T109](tasks/T109-share-site-input-normalizer-in-core.md) (`review`): extracted `SiteInputNormalizer` into `FocusManager.Core.Rules`, wired `SitesWhitelistPage.xaml.cs` and `SharedRuleVectorsTests.cs` (`site-normalization.json` 25/25).
- [T031](tasks/T031-plan-android-enforcement.md) (`review`): decomposed M3 Android app/site enforcement (`ADR-0010` + `ADR-0012`) into `T110–T115` (`planned`, gated on ADR acceptance, `K2` real-device checks, and `SM-003`/`AND-005`/`SITE-006` owner questions).
- [T099](tasks/T099-research-windows-strict-circumvention-paths.md) (`review`): produced primary-source Windows strict-mode circumvention matrix in `docs/research/windows-strict-protection.md` and proposed [ADR-0013](docs/architecture/decisions/0013-windows-strict-circumvention-limits.md), updating `P8` in `docs/spec/protection.md` without altering host settings.

Completed into `review` on 2026-12-12 (Wave 6 recovery & integration + M6/M7/M9 planning decompositions; `ADR-0009`–`ADR-0012` remain `Proposed`, `T055` remains `blocked`, `J1` Linux hold remains in force):
- [T003](tasks/T003-extract-study-mode-orchestration-to-shared.md) (`review`): extracted desktop session orchestration into `FocusManager.Core.Session.SessionController` with OS-independent ports, non-static per-target isolation, folder snapshot path-equivalence check (`SM-003`), 10 `SessionControllerTests`, and 4 `WindowsSessionPortsTests`; verified `Shared` 481/481, `Windows` 636/636, and WinUI `MSBuild.exe` (Linux-host execution deferred under `J1`; interactive `Start-FocusManager.cmd` remains unverified pending `T055`).
- [T022](tasks/T022-add-shared-test-vectors.md) (`review`): delivered 5 shared JSON rule vector suites (`site-matching.json` 32, `site-normalization.json` 25, `app-matching.json` 20, `folder-matching.json` 27, `empty-lists.json` 8; 112 new cases + 113 `SharedRuleVectorsTests`), updated `test-vectors/README.md` and `AGENTS.md`, and created follow-up [T109](tasks/T109-share-site-input-normalizer-in-core.md) (`planned`) to move the `SITE-003` normalizer into Core.
- [T087](tasks/T087-align-empty-folder-evaluation-with-prf-004.md) (`review`): aligned `RuleEvaluator.EvaluateFolderOpen` with `PRF-004`/`E7` (empty `AllowedFolders` imposes no restriction), updated `empty-lists.json` and `FolderEnforcerTests`, and recorded the Windows `FLD-004` `C:\` owner question in `docs/spec/profiles.md`.
- [T044](tasks/T044-research-android-site-filtering.md) (`review`): recovered and verified API 36 emulator prototype evidence (`com.android.chrome` `133.0.6943.137` `url_bar` Accessibility including Incognito and trailing-dot normalization, plus DNS-only `VpnService` returning `NXDOMAIN` on `tun0` IPv4+IPv6, DoH/IP-literal bypasses, and `onRevoke()` single-VPN-slot preemption), cleaned up temporary AVD `fm_t044_api36` (`MedicalTests_API36` intact), updated `docs/spec/platforms/android.md` and `docs/spec/sites.md`, and drafted proposed [ADR-0012](docs/architecture/decisions/0012-android-website-filtering.md) (Samsung Internet/Opera/Firefox, physical devices, and Play review outcomes remain unverified).
- [T033](tasks/T033-plan-triggers-and-timers.md) (`review`): decomposed M6 launch methods & resilient timers into `T088–T095` (`planned`, gated on `TRG-Q1–TRG-Q14` in `triggers.md`).
- [T034](tasks/T034-plan-protection-levels.md) (`review`): decomposed M7 protection levels & emergency exit into `T096–T103` (`planned`, gated on `P1–P9` in `protection.md`).
- [T036](tasks/T036-plan-statistics-and-progress.md) (`review`): decomposed M9 local statistics & progress into `T104–T108` (`planned`, gated on `S1–S10` in `stats.md`).

Completed into `review` on 2026-12-11 (Wave 5 — owner-authorized safe scoped continuation; ADR-0009/0010/0011 remain `Proposed`, T055 remains `blocked`, J1 Linux hold remains in force):
- [T012](tasks/T012-align-core-rules-with-spec.md) (`review`): aligned `RuleEvaluator` with `I1` (full-path-only `APP-002`, removed `.exe` fallback), `E7` (empty app/site list = no restriction `APP-004`/`PRF-004`/`SITE-004`), and `I3` (`example.com` matches domain + subdomains `SITE-002`); added 17 shared vectors in `test-vectors/core-rules-spec.json` + `CoreRulesSpecVectorTests`; updated `apps.md`, `profiles.md`, `sites.md`; verified `Shared` 354/354 and `Windows` 505/505.
- [T021](tasks/T021-define-profile-data-model.md) (`done`): defined Draft 2020-12 `contracts/profile-data-model.schema.json` (38 `$defs`, separating synced user documents from device-local active sessions per `L2`/`SYNC-004` removal, no subscriptions per `M1`), 8 valid + 8 invalid examples, `contracts/validate-profile-model.mjs` (verified exit 0, 17/17 `profile-composition.json` checked), and `docs/architecture/profile-data-model-and-sync.md`. [S77](docs/spec/decisions.md#s77-validate-calendar-spellings-without-normalizing-impossible-dates) corrects the local validator's impossible-date and early-year handling. [S80](docs/spec/decisions.md#s80-count-the-profile-name-limit-in-unicode-code-points) aligns Node and C# profile-name limits with the existing Android code-point rule (ten shared vectors, 57 Core tests, synthetic SQLite reopen and one in-memory Room test). Neither changes the schema.
- [T058](tasks/T058-reconcile-service-design-with-owner-decisions.md) (`review`): reconciled still-`Proposed` `ADR-0009` and 13 linked spec/task files (`T014`, `T016`, `T027`, `T047–T052`) with confirmed `K1`/`L1–L6` owner decisions while preserving all `T056` clarifications and explicitly listing unresolved design gates (`Q17`, `Q18`, `G-ISO-1`, `G-STOP-1`, `SM-003` vs `K1 Q5`) for owner review.
- [T009](tasks/T009-bootstrap-android-projects.md) (`review`): bootstrapped isolated `src/Android/` (Gradle 8.12, AGP 8.9.1, Kotlin 2.1.0, Jetpack Compose BOM `2025.02.00`, Room `2.7.1`, `minSdk 26`, `targetSdk 36`, `<queries>` without `QUERY_ALL_PACKAGES`, `values`/`values-ru` localization, `specialUse` FGS scaffold); verified `.\gradlew.bat build testDebugUnitTest --no-daemon` (3/3 unit tests, 0 lint errors) and Android 16 (API 36) emulator persistence across `am force-stop` and FGS survival after closing UI; updated `AGENTS.md` and `docs/architecture/README.md`.

Completed into `review` on 2026-12-11 (earlier waves; awaiting owner acceptance):
- [T011](tasks/T011-research-opera-site-filtering.md) (`review`): verified on Windows Opera GX `141.0.6089.72` (Chromium `158.0.8127.37`) that native Chromium policies (`URLBlocklist` / `URLAllowlist`, including allowlist mode, path allowlists, and private/incognito windows) work via `HKCU\Software\Policies\OperaSoftware\Opera` (no space in `OperaSoftware`, loaded at startup without hot-reload, while `opera://policy` is disabled). Produced proposed [ADR-0011](docs/architecture/decisions/0011-opera-site-filtering.md), created Windows implementation task [T086](tasks/T086-implement-windows-opera-site-policy.md) (`planned`), and updated `docs/spec/sites.md` and `docs/spec/platforms/windows.md` (Opera One check belongs to `T086`; Linux deferred under `J1`).
- [T008](tasks/T008-research-android-enforcement-and-ui.md) (`review`): installed missing Android SDK components (`cmdline-tools`, `platform-tools` `37.0.3`, `emulator` `37.3.10`, `build-tools/36.0.0`, `platforms/android-36`, API 26/29/36 images) and executed Matrices 1–4 on API 26, 29, and 36 headless emulators using an out-of-repo throwaway APK (`minSdk 26`, `targetSdk 36`, no `QUERY_ALL_PACKAGES`). Verified `UsageStatsManager` polling (250 ms), `SYSTEM_ALERT_WINDOW` BAL requirement on API 29+ for FGS, `BlockingActivity` over `TYPE_APPLICATION_OVERLAY` (hidden over Settings on API 36), `<queries>` essential-app resolution, cold `BOOT_COMPLETED` `specialUse` FGS start on API 36, optional `AccessibilityService` BAL without overlay, and `am force-stop` termination. Produced proposed [ADR-0010](docs/architecture/decisions/0010-android-app-blocking-mechanisms.md), updated `docs/spec/platforms/android.md`, and aligned `T009`/`T030`/`T031`/`T044` (physical device / OEM testing deferred per owner instruction; `K2` real-device gate remains noted for final acceptance).
- [T035](tasks/T035-plan-content-controls.md) (`review`): decomposed M8 content/notification controls into `T066–T071, T116–T117` (`planned`), updated `docs/spec/content.md`, `docs/spec/notifications.md`, `ROADMAP.md`, and `REQUIREMENT_COVERAGE.md`.
- [T039](tasks/T039-plan-privacy-and-telemetry.md) (`review`): decomposed M10 privacy/consent/technical telemetry into `T072–T077` (`planned`), updated `docs/spec/telemetry.md` (with `M1` deferral boundary), `ROADMAP.md`, and `REQUIREMENT_COVERAGE.md`.
- [T041](tasks/T041-plan-release-and-platform-parity.md) (`review`): decomposed M12 free-release packaging/distribution/parity into `T078–T085` (`planned`, Linux `T081` on `J1` hold), updated `ROADMAP.md` and `REQUIREMENT_COVERAGE.md`.
- [T063](tasks/T063-resolve-uncommitted-rereview-findings.md) (`review`): F1 (empty UNC server slot preservation in `PathRules.cs`, tests, >50,000 UNC slot parity checks, and shared Windows vectors committed in `a3862c6`) verified passing on Windows; F2 (reconciled `STATUS.md`, `ROADMAP.md`, `docs/reviews/2026-11-19-uncommitted.md`, `T001`, `T054`, `T063`) completed.
- [T056](tasks/T056-clarify-proposed-service-design-after-review.md) (`review`): independent read-only re-review identified 6 bounded inconsistencies (`M16` re-run contradicting `T016` tray removal, missing `DT3b` table row, `Program.cs` line numbers, `T056` area/Result drift, `T050` `DT1b`/`DT9` wording, `T051` first-instance failure AC/Checks); all 6 were fixed and documentation-checked. ADR-0009 stays `Proposed` and `Q1–Q16` untouched.
- [T005](tasks/T005-define-contracts-schema.md) (`review`): created canonical Draft 2020-12 JSON Schema (`contracts/ui-agent-ipc.schema.json`), zero-dependency Node generator (`contracts/generate.mjs` + `--check`), generated C# (`src/Windows/FocusManager.Contracts/Messages.g.cs`) and TypeScript (`contracts/generated/ts/ipc.ts`), consolidated `IpcProtocol.JsonOptions` and `WhitelistContractMapper`, added `JsonSchema.Net` 7.3.4 schema-validation tests in `FocusManager.Agent.Tests` (54 passed after independent review fixes), and verified clean WinUI `MSBuild.exe` build.
- [T028](tasks/T028-resolve-profile-composition.md) (`review`): aligned `docs/spec/profiles.md` (`PRF-005`) and `docs/spec/study-mode.md` (`SM-004`/`SM-005`), added 17 platform-independent composition examples in `test-vectors/profile-composition.json` (verified against a reference evaluator), and linked `T021` to the approved rule and vectors.
- [T060](tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md) (`review`): produced source-backed Firebase cost/quota report in `docs/research/cloud-costs.md` with 2026-12-11 vendor pricing, Python-verified S1–S5 scenarios against L2's EUR 0 target and EUR 5/month ceiling, and explicit cost-control gaps. No cloud/billing changes made.

## Current Review Remediation — 2026-11-19 (historical)

The owner requested completion of the existing review follow-up without starting new development stages.
[T063](tasks/T063-resolve-uncommitted-rereview-findings.md) is `in_progress` to resolve the two P2
findings. T056 is reopened in `in_progress` to correct two issues found in the independent re-review of
its applied technical clarifications. T055 remains blocked on an isolated Windows environment; the Linux
hold and acceptance gates remain.

## Latest Review Recording — 2026-11-19 (historical)

[T062](tasks/T062-record-uncommitted-rereview-and-handoff.md) is `review`: it records the completed independent
[2026-11-19 rereview](docs/reviews/2026-11-19-uncommitted.md) and its
[retained evidence](docs/reviews/evidence/2026-11-19/README.md). The verdict is **Changes required**:
two P2 findings (extra-leading-separator UNC compatibility and contradictory operative handoff), no confirmed
P0/P1. [T063](tasks/T063-resolve-uncommitted-rereview-findings.md) is `ready`, prepared but not started;
the owner reserves the actual fixes for another session. Do not start them or advance the feature backlog
from this recording request. Older Product Baseline/Next Agent instructions below are the reviewed stale
text and must not be treated as authority to restart T054/T056; this notice is navigation mitigation only,
not closure of the handoff finding. T055 remains blocked; Linux hold and acceptance gates remain.

The completed review verified Shared 297 tests, Windows 411 tests in each of PowerShell/Git Bash, and the
full Windows/WinUI MSBuild build in an isolated copy. Real agent/UI startup/restarts, Linux-host execution
and service runtime assumptions remain unverified. T062's recording-only checks are in its Result; these
earlier test runs were not rerun merely to save the report. The next action is the owner's separate assignment
of T063, preserving T055's environment blocker and T058's design/acceptance gates.

The external automatic continuation watcher for this chat has stopped; its STOP marker is present.

## Confirmed Owner Answers — 2026-11-18

Read [K1–K4](docs/spec/decisions.md#k-owner-answers-on-service-behavior-android-and-cloud--2026-11-18)
before relying on older unanswered-question or proposal text. One service serves all levels; Windows
users keep separate data and enforcement is confined to the associated OS session. Startup settings
are independent from starting new blocking sessions; active-session recovery rechecks forbidden running
applications. Restrictions must also be cleared after service crash/forced termination by an independent
mechanism. Android follows accepted compliant/verified limits. Cloud is permitted from the first version
when needed, prioritizing zero/minimal expenses, without paid-service activation authority. Opera's simple
Chrome-style policy mechanism must be tested before selecting a more complex approach.

[T058](tasks/T058-reconcile-service-design-with-owner-decisions.md) is planned after T056 to reconcile
these product decisions with the still-Proposed ADR and task design. Do not overwrite the concurrent
T054/T055/T056 work or infer architecture/implementation acceptance. [T059](tasks/T059-research-optional-windows-account-switch-restriction.md)
is planned under T034 for the optional switching restriction (new PROT-012). [T060](tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md)
is ready for cost research only. No source implementation, service/database/billing change, or Linux work
is performed by T057.

## Latest Owner Answers — Profiles and Independent Device Sessions

Read [L1–L6](docs/spec/decisions.md#l-owner-profile-offline-billing-and-privacy-answers--2026-11-18)
before any earlier open-question/proposal text. Profile restrictions combine; no seeded profiles exist.
T061 selects the removable Android/Windows ordinary defaults in APP-007 and the Default Exceptions view.
Emergency defaults are once/day with a five-minute wait; friction remains pause/phrase with screen-based
pausing. The owner confirmed separately displayed protected technical OS components and a countdown that
progresses only with the FocusManager waiting screen visible. Both T061 clarification blockers are resolved.
Startup uses last-used or explicitly selected
profiles when the separate new-blocking toggle is enabled.

A shared account is not a shared live session: SYNC-004 is removed, and device-local blocking sessions are
independent. Google/email sign-in, latest-change-wins and offline local functions are decided. Firebase/Blaze
is permitted if needed with EUR 0 target and EUR 5/month accepted operating-budget ceiling; billing is not
changed by these documents. Mobile payments use Google Play/App Store and desktop Stripe, subject to actual
Store distribution compatibility checks. Exact prices/features/limits/remaining trial choices are held
until the owner explicitly requests them. Popular blocked-item collection and general visible-text keyword
analysis are deferred. Consent is requested at registration, with no inferred guest consent. CNT-003 requires
a local Blocked notifications tab available during active sessions; retention/sensitive-display details
remain to be defined before storage implementation. T059's separate account-switch setting is removed by
emergency exit with the relevant controls.

T028 is now ready for the examples/model handoff; no vectors or implementation are claimed by recording
its resolved product rule. T021/T032/T034/T035/T037/T038/T039/T040/T060 carry the corresponding next work.
Existing Windows service reconciliation and J1 Linux hold remain in force; no old platform/control feature
is reactivated by account synchronization or this documentation change.

## Historical work

### Closeout package state — 2026-11-19 (after the session pause and automatic continuation)

Main-agent verification on Windows 11 (SDK 8.0.419), run after the last edit: `dotnet test FocusManager.Shared.slnf` — Core 261, SQLite 36, 0 failed; `dotnet test FocusManager.Windows.slnf` — Core 261, SQLite 36, Agent 29, Platform.Windows 85, 0 failed. Not verified: Linux (owner hold J1, deferred), any real agent/UI launch, the WinUI page, a UNC server, non-root per-drive current directory. Nothing is committed or pushed.

- [T054](tasks/T054-fix-windows-path-compatibility-after-review.md): `review`. The four reproduced differences, 8.3 names, device/verbatim roots, UNC root slots and the production composition are fixed with test-first evidence and 17 vectors in `test-vectors/windows-path-compat.json`. Two independent reviews (both accept-with-fixes) found no blocker; every finding was applied except documented, deliberately kept divergences (see "Known remaining divergences from HEAD" in its Result: three leading separators, legacy NUL device name, degenerate `\?`/`\??`, blank allowed folder no longer allowing every backslash-prefixed candidate, non-idempotent Normalize). The UI persistence step is mirrored in a test, not executed through WinUI. T001 stays `review` and is not accepted by this.
- [T055](tasks/T055-verify-windows-sqlite-startup-and-restarts.md): `blocked`. No safe isolated Windows environment (Windows 11 Home, no Hyper-V/Sandbox). Owner action: provide a disposable Windows VM or a spare test PC, then run `docs/reviews/evidence/T055/runbook.md`. T002 AC1 stays partly verified.
- [T056](tasks/T056-clarify-proposed-service-design-after-review.md): `review`. ADR-0009 stays **Proposed**; Q1–Q16 untouched, Q17/Q18 added. The independent review (accept-with-fixes, 3 major) was applied to D6/D10, T050, T051, T052, T016 and T027. These fixes were **not independently re-reviewed**, and nothing in D6/D10 has run (assumptions A12, A21–A23, A27, A29, A30 untested). T058 must reconcile the ADR with owner decisions K1/L (Q1 premise, D6 refusal/reboot consequence vs K1 Q5, D7 HKLM remarks, D8 snapshot and service stop wording).
- Owner decision raised for T058: whether the UI should persist full paths (stored `D:`, `\Study` and relative names depend on the process's current drive/directory and would resolve differently in a session-0 service).
- Resume order after acceptance or explicit continuation authority: T058, then the T047–T052 children only after ADR-0009 acceptance; T007/T012/T022/T006 as before. The Linux hold J1 and K/L decisions remain in force.

- [T061](tasks/T061-record-profile-offline-billing-and-default-decisions.md) is `review`: both owner clarifications are integrated, the separate protected-system group and visible FocusManager waiting-screen condition are recorded, and documentation checks passed. The former block is resolved; implementation/ADR acceptance and the Linux hold remain separate.
- [T057](tasks/T057-record-owner-service-android-and-cloud-decisions.md) is `review`: the owner's Windows/Android/cloud answers and Opera clarification are recorded in K1–K4 and owning specifications (subsequently clarified by L1–L6); documentation checks and independent review passed. T054/T055/T056 are concurrently owned elsewhere; this task did not overwrite their source, task results or proposed ADR.
- Phase: close out the independent review of uncommitted work before advancing feature development. M1 development started at the owner's request on 2026-11-17 while M0 awaits acceptance; no milestone is accepted.
- [T053](tasks/T053-record-review-and-conserve-linux-work.md) is `review`: the report, retained evidence, executable follow-up tasks and the owner's Linux hold are recorded. Documentation checks and independent verification passed; no implementation fix or acceptance is performed by T053.
- Start the next handoff at [the review and closeout instructions](docs/reviews/2026-11-18-uncommitted.md).
- Closeout tasks (T054 and T056 are now `review`, T055 is `blocked`; see the closeout package state above):
  - [T054 — Windows path compatibility](tasks/T054-fix-windows-path-compatibility-after-review.md): fix the P1 normalization and P2 colon/filename regressions, cover UI/persisted inputs, and add minimal shared regression examples (done, in review).
  - [T055 — Windows SQLite startup/restarts](tasks/T055-verify-windows-sqlite-startup-and-restarts.md): verify the real application/agent flow using synthetic current/legacy data in an isolated Windows environment. A checkout or working-directory change alone does not isolate LocalApplicationData, named pipes, registry policies or the launcher's process-by-name cleanup.
  - [T056 — Proposed service design clarifications](tasks/T056-clarify-proposed-service-design-after-review.md): clarify pre-created data-tree safety and the console/service tray boundary. Keep ADR-0009 Proposed; K1 now records the owner answers and T058 owns design reconciliation after T056.
- T054/T055/T056 rework or verify unaccepted submissions. They do not consume accepted outputs or authorize T007/T012/T047–T052 or other feature implementation. Completion enters `review`; owner acceptance remains separate.

## Owner Hold — Linux

The owner explicitly stopped Linux development on 2026-11-18 until the owner personally decides to resume.
See [decision J1](docs/spec/decisions.md#j1-linux-development-hold).

Preserve existing code, research, tasks and architecture. Do not continue Linux research, implementation,
prototypes, setup/provisioning, Linux-host tests, Linux CI or packaging, including Linux-only parts of mixed
tasks. T019 changed from `ready` to `planned`; T020/T042/T043 remain `planned` with an explicit hold.
Dependency completion or a generic instruction to continue the backlog does not lift it.

Windows and shared-code work verified on Windows may continue under normal task gates; retain existing
pure Unix-style data cases without adding Linux-platform work or claiming Linux runtime support.
Linux criteria in T001/T006/T022 and other tasks are deferred and unverified, not waived or passed.
The current closeout does not require a Linux environment. Any later acceptance that changes an original
criterion needs the owner's explicit scope decision; the hold alone does not establish that acceptance.

## Submitted Work and Acceptance

- [T001](tasks/T001-make-core-path-rules-os-independent.md): `review`, unaccepted. T054 repaired the previously reproduced practical regressions; the later F1 compatibility finding is being addressed by T063. Other documented edge divergences remain; T001's original Linux criterion is deferred under the hold.
- [T002](tasks/T002-restore-sqlite-storage.md): `review`; no confirmed introduced storage defect in the independent review. Store tests pass, but application startup/restart AC1 remains partly verified and is assigned to T055.
- [T045](tasks/T045-make-app-enforcer-kill-test-path-independent.md): `review`; PowerShell and Git Bash Windows suites passed, and a fresh isolated mutation check confirmed the termination test detects a missing notification. Owner acceptance is pending.
- [T027](tasks/T027-design-windows-service-session-boundary.md): `review`; ADR-0009 is Proposed; K1 supplies the owner answers, while T058 must reconcile recovery, independent crash cleanup and session scope after T056. Newer/residual questions still need evidence or owner answers. T056 can clarify technical details without accepting the proposal. Children T047–T052 stay `planned` and may not start from this handoff.
- [T025](tasks/T025-install-ai-development-infrastructure.md), [T026](tasks/T026-review-roadmap-and-orchestration.md), [T046](tasks/T046-update-shared-ai-agent-infrastructure.md): remain `review`, awaiting owner acceptance. This review does not establish every historical criterion of T025/T026 anew.
- [T011 Opera](tasks/T011-research-opera-site-filtering.md) and [T008 Android](tasks/T008-research-android-enforcement-and-ui.md): now `review` (2026-12-11 prototypes completed on Windows Opera GX and Android API 26/29/36 emulators; proposed `ADR-0011` and `ADR-0010` await owner acceptance; `T086` created for Windows Opera implementation; Linux remains conserved on `J1` hold, and Android physical-device/OEM validation under `K2` remains a recorded acceptance limitation). Linux desk research T019 is conserved on hold.

## Product Baseline

Only the Windows implementation exists. The agent stores settings and allow-lists in SQLite at
`%LOCALAPPDATA%\FocusManager\focusmanager.db`, the historical location/schema; PostgreSQL is removed.
`RuleEvaluator` takes explicit path semantics (`IPathRules`, with `WindowsHostPathRules` registered in the Windows agent).
T054 repaired the previously reproduced practical compatibility regressions and T063 verified the F1 empty-UNC-server-slot fix (committed in `a3862c6`); remaining documented edge divergences (F3–F5 in T054) and T001 acceptance remain open.
UI-agent IPC messages now have a canonical JSON Schema (`contracts/ui-agent-ipc.schema.json`), deterministic C#/TypeScript generation (`node contracts/generate.mjs`), and consolidated DTO-to-Core mapping in `FocusManager.Contracts` (T005, in `review`).
The UI remains WinUI 3. Windows service and Tauri production implementations are planned; Android is planned;
Linux work is conserved under J1. Existing Windows/Linux sharing boundaries remain in effect.

Earlier review handoffs and path/SQLite work were committed in `a3862c6`–`1247b29`. The current session's `T063`/`T056`/`T005`/`T028`/`T060`/`T035`/`T039`/`T041` (`T066–T085, T116–T117`), `T011` (`ADR-0011`, `T086`), `T008` (`ADR-0010`), and `M1` edits remain uncommitted in the working tree; no commit, push, service installation, or external cloud/billing change has been made.

## Review Evidence and Verification

The independent review compared the final working tree to `3035e03de6b3c25545bd6b252bfd1f5ab622aed9`:
48 changed/deleted tracked paths, 23 non-ignored untracked files, no staged changes. This describes the reviewed
input before T053 adds its report/tasks/hold documentation. The report preserves the original verdict and
distinguishes subsequent owner instructions. Retained evidence is linked there.

Executed in isolated Windows copies before T053:

- `dotnet test FocusManager.Windows.slnf` from PowerShell and Git Bash: Core 88, SQLite 35, Platform.Windows 6 and Agent 26 passed on each run (155 total, no failures).
- Old/new evaluator differential probes on .NET 8: 4 differences in 5 cases, including UI-compatible drive roots and colon filenames. These expose missing regression coverage despite the passing submitted suite.
- Mutation of the notifier call in an isolated copy: T045's target test failed as expected; bytes were restored and the full Windows suite passed.
- Visual Studio MSBuild full Windows build passed, including WinUI. `dotnet build` failed with MSB4062/ExpandPriContent on both the reviewed tree and an isolated HEAD copy; it is a baseline tooling limitation, not a new regression.
- Static task/link/dependency/preset review passed; source and index preservation were checked by hashes at the end of the read-only review.

Not verified: real application startup/persistence across agent restarts (T055); service session-0, reboot,
access isolation and assumptions A1–A20; Android/Opera prototypes; CI (T006 not started); live Firebase/store
requirements. Linux runtime verification is now explicitly deferred by the owner, not an execution target.
The earlier submitted test runs in individual tasks remain historical evidence; the report owns this fresh
independent execution record. Documentation checks for T053 are recorded in its Result when completed.

## Prepared Foundation

ROADMAP has 13 milestones M0–M12 and 109 indexed task records T001–T109. T047–T052 are the proposed service
implementation children; T053 records the review handoff and T054–T056 define its bounded follow-up work; T057 records owner answers and T058–T060 own their design/research follow-ups; T062 retains the rereview and T063 resolves its two corrections; T066–T085, T116–T117 are the planning decompositions from T035, T039, and T041; T086 is the Windows Opera policy implementation task created from T011; T087 resolves empty-folder evaluation under PRF-004; T088–T108 are the planning decompositions from T033, T034, and T036; T109 shares the SITE-003 normalizer in Core.
[Requirement coverage](docs/engineering/REQUIREMENT_COVERAGE.md) maps all 108 requirement definitions/retained removed identifiers to owners/gates;
coverage is not implementation. Earlier implementation/research used delegated tier-2 workers and independent
review as recorded in its tasks. Wave 6 recovery and continuation use Gemini 4 Hydrogen High per explicit owner model override.

## Historical handoff

1. **Pending owner acceptance (`review`, 37 tasks):** `T025`, `T026`, `T046`, `T053`, `T057`, `T061`, `T062`, `T001`, `T002`, `T045`, `T054`, `T063`, `T027`, `T056`, `T058`, `T005`, `T028`, `T060`, `T035`, `T039`, `T041`, `T011`, `T008`, `T012`, `T021`, `T009`, `T033`, `T034`, `T036`, `T003`, `T022`, `T087`, `T044`, `T109`, `T013`, `T031`, `T099`. Do not restart completed work wholesale or mark tasks `done` without owner acceptance.
2. **Remaining `ready` tasks:** **none (0 `ready` tasks)**.
3. **Cancelled / deferred by owner decisions:**
   - `T024` and `T040` are `cancelled` by owner decision `M1` (2026-12-11: completely free product, no subscriptions). Future data-monetization (StayFree-like model with possible extensions) is deferred to a separate owner planning session.
   - Linux work (`M4`: `T019`/`T020`/`T042`/`T043`, plus `T071`, `T081`) and Linux-host criteria remain on owner hold (`J1`), deferred and unverified.
4. **Blocked / gated items:**
   - `T055` remains `blocked`: real Windows agent/UI startup and restart checks require a disposable isolated Windows VM or spare test PC and `docs/reviews/evidence/T055/runbook.md`. Do not touch the owner's live database, registry, pipes, or processes.
   - `ADR-0009`, `ADR-0010`, `ADR-0011`, and `ADR-0012` remain `Proposed`: `T058` reconciliation is in `review` (`ADR-0009` awaits owner decision on `Q17`, `Q18`, `G-ISO-1`, `G-STOP-1`, `SM-003` vs `K1 Q5`); `T047–T052`/`T016` require `ADR-0009` acceptance; `T086` requires `T011`/`ADR-0011` and `T013`; Android implementation tasks from `T031` require `ADR-0010`/`ADR-0012` acceptance and `K2` real-device validation.
   - Safe eligible Wave 7 continuation candidates (dependencies in `review`, no ADR acceptance / service / Linux / external gates): `T109`, `T013`, `T031`, `T099`, `T007`, `T029`, `T030`, `T117`, followed by `T006` (after `T007`), `T116` (after `T013`), `T078` (after `T013`/`T044`).

## Owner Decisions and Future Gates

The owner answered ADR-0009 product questions in K1, including all-level service and independent crash
cleanup in follow-up answers. T058 owns design reconciliation; newer/residual questions and acceptance of
submitted results remain separate gates. The owner has not accepted tasks merely
by requesting this report or follow-up preparation. Technical findings can be repaired without inventing
new product choices. Opera (`ADR-0011`, `T011`) and Android (`ADR-0010`, `T008`) prototypes are recorded in `review` and await owner ADR acceptance (plus `T086` Opera One verification and `K2` real-device Android validation).
Linux decisions, environment selection and prototypes are frozen until explicit resumption.

Later gates remain: owner acceptance of `T028`/`T035`/`T039`/`T041`/`T060`, Android implementation/prototypes and exception mapping
(T008/T031/T032), protection timer/feasibility design (T034), account/conflict-contract details (T037), and the separate owner planning session for data-monetization under M1 (2026-12-11; subscriptions `T024`/`T040` are cancelled). The earlier no-cloud-first-version restriction is superseded by K3; cloud may be used when needed.
Detailed release/feature/account semantics remain with T037, and T060 provides the baseline Firebase cost/quota analysis (with Option B subscription webhooks superseded by M1).

Duplicate case-variant list entries still throw and roll back (legacy behavior). The agent returns the error
and UI handlers display it; the earlier “no user-facing message” claim is corrected. ADR-0009's proposed
T013 → T048 order remains a proposal, not an accepted product decision.

## Infrastructure Maintenance — 2026-11-18

[T046](tasks/T046-update-shared-ai-agent-infrastructure.md) remains `review`. Shared routing/process updates,
fixed presets, evaluation guidance, optional Codex executor defaults and provenance were applied from source
revision `5ab76bf2f5b726998b690b362a15c6e164f4ae85`; application/preservation evidence is in the
[receipt](docs/engineering/INFRASTRUCTURE_PROVENANCE.md). This does not establish T025/T026/T046 acceptance,
effective client loading/model execution, usage savings or product completion.

### Recovery checkpoint — 2026-12-12

The interrupted Wave 6 executor was stopped after repeated tool-host failures (`codex-code-mode-host.exe` unavailable). Its changes are preserved. During Wave 6 recovery (`task_1cd6dd51a12c`), `T003`, `T022`, `T087`, and `T044` were verified and integrated into `review` (`ADR-0012` drafted as `Proposed`; `T033`/`T034`/`T036` reconciled in `STATUS.md`; `T109` added to `REQUIREMENT_COVERAGE.md`); `dotnet test FocusManager.Shared.slnf --nologo` (481 passed), `dotnet test FocusManager.Windows.slnf --nologo` (636 passed), WinUI `MSBuild.exe` (`MSBUILD_EXIT=0`), `node contracts/generate.mjs --check`, `node contracts/validate-profile-model.mjs`, and `git diff --check` passed. Linux-host checks remain deferred under `J1`, and interactive `Start-FocusManager.cmd` remains pending `T055`.

## Infrastructure Maintenance — 2026-12-13

[T064](tasks/T064-update-provider-orchestration-infrastructure.md) is `review` for the owner-requested shared infrastructure update to `2b1482e19ec84909b782ef77cc4b952d8084235d`. Static payload, configuration, local links, offline inspection and preservation checks passed; owner acceptance is pending. Existing product follow-up, Linux hold, blocked checks and acceptance gates remain as recorded above. See [provenance](docs/engineering/INFRASTRUCTURE_PROVENANCE.md) for transfer evidence.

## Codex Infrastructure Tracking - 2026-12-13

[T065](tasks/T065-track-shared-codex-infrastructure.md) is `review` for the owner-requested tracking of shared Codex infrastructure. Product work, the Linux hold and acceptance gates are unchanged.
