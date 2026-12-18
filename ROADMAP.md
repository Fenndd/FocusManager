# Roadmap

Task files own scope, dependencies, status and results. This roadmap owns milestone order, goals,
exit criteria and the task index. [STATUS.md](STATUS.md) owns the current handoff.
[Specification](docs/spec/README.md), [owner decisions](docs/spec/decisions.md) and
[architecture](docs/architecture/README.md) remain the owning product sources.
Follow [TASK_FORMAT.md](docs/engineering/TASK_FORMAT.md) and
[AI_ORCHESTRATION.md](docs/engineering/AI_ORCHESTRATION.md).

## How to Execute This Roadmap

Milestones are acceptance checkpoints, not claims of implemented functionality or release dates.
Follow milestone order by default. Within a milestone, check task dependencies, readiness and owner holds.
Assign additions to the milestone that delivers their outcome. A recent task ID or a row near the top
does not confer priority. M0 decision records document prior work and do not form an implementation queue.

Under [P5](docs/spec/decisions.md#p5-final-clarifications-and-session-boundary), the next session is limited
to existing prepared implementation work. The owner allowed task additions arising from this session. Broader planning, product decisions and commercial research are paused.
Windows/shared and Android work follow the task and orchestration gates. Linux development, research,
setup and Linux-host validation are on owner hold from 2026-11-18 until explicit owner resumption;
preserve existing materials and defer Linux-only portions of mixed tasks. See
[decision J1](docs/spec/decisions.md#j1-linux-development-hold). T025 and T026 were accepted under T120.

T001–T025 retain their legacy numeric identities. T026 audits planning; T027–T044 split oversized work
and add missing decision/research/decomposition gates. T047–T052 were added on 2026-11-18 by T027 as proposed children of T016 (then blocked on acceptance of ADR-0009). Milestones were refined at the owner's request
on 2026-11-17; task IDs and requirement meanings are unchanged.

When planning resumes, use the existing planning tasks to create bounded child
implementation tasks from approved decisions/research. Add those children to the appropriate milestone
and coverage map before coding. Completing a planning/research gate never completes the feature or
milestone: all resulting implementation children and the observable exit criteria must be accepted.
Do not invent platform mechanisms to make the distant backlog appear ready.

Under [S81](docs/spec/decisions.md#s81-accept-reviewed-implementations-and-defer-complex-verification), T047, T089, T111, T149 and T153 are accepted as implemented for dependency scheduling. Complex verification is deferred to the [owner QA checklist](docs/reviews/owner-manual-qa.md); the tasks are not certified on untested platforms.

The T017 residual manual check and the T114 browser QA waiver are recorded in [S66](docs/spec/decisions.md#s66-transfer-t017-and-t114-native-checks-to-the-owner). T114 implementation gaps and unrelated prerequisites still apply.

See [requirement coverage](docs/engineering/REQUIREMENT_COVERAGE.md) for every functional area's
implementation or preparation owner. K3 now permits cloud from the first version when needed, subject to
zero/minimal expense priority; T037 retains detailed account/synchronization/release semantics and T060
estimates costs before any paid activation. The previous mandatory no-cloud boundary is superseded.

Acceptance on 2026-12-14 is recorded in [T120](tasks/T120-record-delegated-acceptance.md). The second pass on 2026-12-16 is recorded in [T148](tasks/T148-record-second-delegated-acceptance.md); the owner queue is [2026-12-16-owner-acceptance.ru.md](docs/reviews/2026-12-16-owner-acceptance.ru.md). The task index separates accepted deliverables from outstanding checks. The owner subsequently accepted ADR-0009 through ADR-0016 under [Q5 and R](docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16). The [2026-12-17 delegation](docs/spec/decisions.md#s-delegated-implementation-decisions---2026-12-17) permits prepared implementation and provisional task acceptance, not milestone sign-off. T157 is accepted as research only; R1 presentation and the owner's decision remain prerequisites to T048. T047 is independent of that choice.

## M0 — Development foundation

Goal: Agents can select, implement, verify and hand off bounded tasks using one roadmap and orchestration policy.

Exit criteria:

1. T025 infrastructure and T026 planning/orchestration are reviewed and accepted.
2. Task indexes, dependency graph, source coverage and next-session handoff agree.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T025](tasks/T025-install-ai-development-infrastructure.md) | Adopt the shared AI development infrastructure | — | done |
| [T026](tasks/T026-review-roadmap-and-orchestration.md) | Prepare the roadmap and agent orchestration for development | — | done |
| [T046](tasks/T046-update-shared-ai-agent-infrastructure.md) | Update the shared AI agent infrastructure | — | done |
| [T053](tasks/T053-record-review-and-conserve-linux-work.md) | Record the review handoff and conserve Linux work | — | done |
| [T057](tasks/T057-record-owner-service-android-and-cloud-decisions.md) | Record owner service Android and cloud decisions | — | done |
| [T061](tasks/T061-record-profile-offline-billing-and-default-decisions.md) | Record profile offline billing and default decisions | — | done |
| [T062](tasks/T062-record-uncommitted-rereview-and-handoff.md) | Record the uncommitted rereview and correction handoff | — | done |
| [T064](tasks/T064-update-provider-orchestration-infrastructure.md) | Update provider orchestration infrastructure | — | done |
| [T065](tasks/T065-track-shared-codex-infrastructure.md) | Track shared Codex infrastructure | — | done |
| [T118](tasks/T118-reconcile-owner-gates.md) | Reconcile owner decisions and implementation gates | — | done |
| [T120](tasks/T120-record-delegated-acceptance.md) | Record delegated acceptance and outstanding decisions | — | done |
| [T121](tasks/T121-record-owner-decisions-a-f.md) | Record owner decisions A through F | — | done |
| [T123](tasks/T123-record-statistics-sync-and-release-decisions.md) | Record statistics sync and release decisions | — | done |
| [T127](tasks/T127-finalize-data-decisions-and-handoff.md) | Finalize data decisions and implementation handoff | — | done |
| [T148](tasks/T148-record-second-delegated-acceptance.md) | Record the second delegated acceptance pass and the owner acceptance queue | — | done |
| [T158](tasks/T158-align-accepted-adr-texts-with-owner-decisions.md) | Align the accepted ADR-0009 to ADR-0016 texts with the owner decisions | — | done |

## M1 — PC storage rules and repeatable checks

Goal: The existing Windows application has local storage, explicit path/rule semantics, a migrated SDK and repeatable checks.

Exit criteria:

1. SQLite persistence, old-data compatibility and offline startup meet T002 criteria.
2. The SDK migration and Windows launch are verified; shared path/rule tests and vectors pass on the applicable hosts.
3. Shared and Windows CI jobs are green after an authorized push; unavailable CI evidence prevents milestone acceptance.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T002](tasks/T002-restore-sqlite-storage.md) | Restore local SQLite storage without Windows defaults | — | done |
| [T054](tasks/T054-fix-windows-path-compatibility-after-review.md) | Fix Windows path compatibility after review | — | done |
| [T063](tasks/T063-resolve-uncommitted-rereview-findings.md) | Resolve the uncommitted rereview findings | — | done |
| [T055](tasks/T055-verify-windows-sqlite-startup-and-restarts.md) | Verify Windows SQLite startup and restarts | — | done |
| [T154](tasks/T154-limit-ci-to-necessary-checks.md) | Limit GitHub Actions CI to checks that need CI | T006 | done |
| [T159](tasks/T159-consolidate-and-publish-history.md) | Consolidate unpublished work and publish it through a pull request | — | done |
| [T160](tasks/T160-linear-main.md) | Restore linear main history and configure GitHub merges | T159 | review |
| [T007](tasks/T007-migrate-to-dotnet-10.md) | Migrate to .NET 10 LTS | T002 | done |
| [T001](tasks/T001-make-core-path-rules-os-independent.md) | Make Core path rules independent of the host OS | — | done |
| [T012](tasks/T012-align-core-rules-with-spec.md) | Align Core rules with the new specification | T001 | done |
| [T022](tasks/T022-add-shared-test-vectors.md) | Create shared rule test vectors for all platforms | T012 | done |
| [T087](tasks/T087-align-empty-folder-evaluation-with-prf-004.md) | Align empty folder evaluation with PRF-004 | T012, T022 | done |
| [T119](tasks/T119-ignore-implicit-root-for-folder-activation.md) | Ignore the implicit Windows root when activating folder restrictions | — | done |
| [T109](tasks/T109-share-site-input-normalizer-in-core.md) | Share the SITE-003 site input normalizer in Core and run its vectors against the real implementation | T022 | done |
| [T006](tasks/T006-add-ci-workflow.md) | Add GitHub Actions CI | T001, T002, T007 | done |
| [T045](tasks/T045-make-app-enforcer-kill-test-path-independent.md) | Make the AppEnforcer termination test independent of PATH | — | done |
| [T004](tasks/T004-extract-whitelist-editing-logic-to-shared.md) | Extract whitelist input validation from WinUI into Shared | T001 | cancelled |
| [T010](tasks/T010-migrate-data-from-sqlite.md) | Migrate legacy SQLite data to PostgreSQL | — | cancelled |

## M2 — Desktop UI and background agent

Goal: The Tauri UI controls the Windows background service, with migrated screens, browser enforcement and configurable notifications.

Exit criteria:

1. Accepted service/user-session design is implemented; IPC identity, session-0 handling, logoff/reboot recovery and cleanup are verified.
2. Existing screens and tray behavior pass migration checks before WinUI removal; localization and Linux WebKitGTK shell checks are recorded.
3. Verify Opera and Opera GX as one primary family under E1, with one representative check. T122 covers restart feasibility and strict extension-loss behavior. Notification settings and repeat suppression are verified.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T005](tasks/T005-define-contracts-schema.md) | Define UI-agent JSON Schema contracts and generate types | — | done |
| [T027](tasks/T027-design-windows-service-session-boundary.md) | Design the Windows service and user-session boundary | — | done |
| [T056](tasks/T056-clarify-proposed-service-design-after-review.md) | Clarify the proposed service design after review | — | done |
| [T058](tasks/T058-reconcile-service-design-with-owner-decisions.md) | Reconcile the service design with confirmed owner decisions | T056 | done |
| [T157](tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) | Assess closing the tray and Task Manager exits without a Windows service | T027 | done |
| [T003](tasks/T003-extract-study-mode-orchestration-to-shared.md) | Extract session orchestration from the Windows agent into Shared | T001 | done |
| [T017](tasks/T017-bootstrap-tauri-desktop-ui.md) | Bootstrap the Tauri 2 and React desktop UI | T005, T047 | done |
| [T016](tasks/T016-run-agent-as-windows-service.md) | Run the Windows agent as a service without its own UI | T027, T003, T017, T047–T052 | planned |
| [T047](tasks/T047-add-contract-versioning-and-agent-info.md) | Add protocol versioning, GetAgentInfo and error codes to the UI-agent contract | T005, T027 | done |
| [T048](tasks/T048-make-windows-enforcement-session-aware.md) | Make Windows enforcement session-aware with a policy ledger | T003, T013, T027, T157 | planned |
| [T049](tasks/T049-add-windows-session-helper.md) | Add the Windows session helper for Explorer interaction | T048, T027 | planned |
| [T050](tasks/T050-move-windows-storage-to-service-owned-partitions.md) | Move Windows storage to service-owned per-user partitions | T002, T048, T027 | planned |
| [T051](tasks/T051-harden-agent-ipc-authorization.md) | Harden the agent IPC with token-based caller authorization | T047, T048, T050, T027 | planned |
| [T052](tasks/T052-host-windows-agent-as-service.md) | Host the Windows agent as a LocalSystem service with session supervision | T049, T050, T051, T027 | planned |
| [T018](tasks/T018-migrate-screens-and-remove-winui.md) | Migrate screens to Tauri and remove the WinUI application | T017, T016, T012, T022 | planned |
| [T146](tasks/T146-stop-winui-folders-page-rewrite-on-open.md) | Stop the WinUI Folders page from rewriting storage when it opens | — | cancelled |
| [T013](tasks/T013-support-major-browsers-on-windows.md) | Support major Windows browsers and block unsupported browsers | T012 | done |
| [T122](tasks/T122-assess-windows-browser-restart.md) | Assess automatic Windows browser restart and navigation denial | T013 | partial |
| [T147](tasks/T147-restart-windows-browsers-at-activation-and-release.md) | Restart open Windows browsers at activation and a background Edge at release | T013, T122 | planned |
| [T011](tasks/T011-research-opera-site-filtering.md) | Find a site-filtering mechanism for Opera | — | done |
| [T086](tasks/T086-implement-windows-opera-site-policy.md) | Implement Windows Opera and Opera GX site-policy enforcement | T011, T013 | partial |
| [T014](tasks/T014-enable-block-notifications-with-setting.md) | Enable configurable blocking notifications | T016, T017 | planned |

## M3 — Android blocking foundation

Goal: Android has a buildable localized local-first application with verified core blocking and permission/lifecycle flows.

Exit criteria:

1. T008/T044 evidence supports the selected mechanisms and the T009 skeleton passes emulator/build checks.
2. T031 produces bounded production tasks for app blocking, the single non-VPN website path under D3, permissions, battery guidance and session recovery; those tasks are accepted before this milestone closes.
3. T030 advanced feasibility is recorded or split into explicit follow-up tasks assigned to the corresponding feature milestones; no required feature is silently dropped.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T008](tasks/T008-research-android-enforcement-and-ui.md) | Research Android blocking mechanisms | — | done |
| [T044](tasks/T044-research-android-site-filtering.md) | Research Android website filtering methods | T008 | done |
| [T009](tasks/T009-bootstrap-android-projects.md) | Bootstrap the Kotlin and Compose Android application | T008 | done |
| [T031](tasks/T031-plan-android-enforcement.md) | Plan Android application and website enforcement | T008, T009, T044 | done |
| [T110](tasks/T110-implement-android-installed-app-picker-and-exceptions.md) | Implement Android installed-app picker and essential exceptions | T008, T009 | done |
| [T111](tasks/T111-implement-android-baseline-app-enforcement-and-recovery.md) | Implement Android baseline app enforcement and session recovery | T008, T009, T110 | done |
| [T112](tasks/T112-implement-android-site-vectors-and-method-selector.md) | Implement Android site matching vectors and website editor | T009, T044 | done |
| [T113](tasks/T113-implement-android-local-dns-vpn-site-filtering.md) | Implement Android local DNS VpnService website filtering | T009, T044, T111, T112 | cancelled |
| [T114](tasks/T114-implement-android-browser-accessibility-site-filtering.md) | Implement Android browser Accessibility site filtering and SITE-006 | T009, T044, T111, T112 | partial |
| [T115](tasks/T115-implement-android-permission-onboarding-and-battery-guide.md) | Implement Android permission onboarding and battery guidance | T008, T009, T111, T114 | done |
| [T030](tasks/T030-research-android-advanced-capabilities.md) | Research Android content triggers and protection | T008 | done |

## M4 — Linux service and enforcement foundation

Execution state: **on owner hold** from 2026-11-18. T019/T020/T042/T043 are conserved in `planned`;
do not start them, their children, Linux-only mixed-task work or Linux-host checks until the owner
explicitly resumes Linux development. Existing requirements, sources and research are preserved.

Goal: The desktop UI controls a Linux service with verified core blocking on the owner-approved environment matrix.

Exit criteria:

1. Accepted Linux mechanisms and supported environments gate host and enforcement work.
2. Host/Unix-socket access, reconnect, storage and application/site enforcement meet T020/T042 criteria.
3. T043 produces bounded folder/notification/package tasks; folder parity tasks are implemented and accepted before milestone closure, with remaining notification/packaging work assigned to M8/M12.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T019](tasks/T019-research-linux-mechanisms.md) | Research Linux blocking mechanisms | — | blocked |
| [T020](tasks/T020-bootstrap-linux-agent.md) | Bootstrap the Linux agent | T019, T002, T003, T017 | blocked |
| [T042](tasks/T042-implement-linux-enforcement.md) | Implement Linux application and website enforcement | T019, T020, T012, T022 | blocked |
| [T043](tasks/T043-research-linux-folders-notifications-packaging.md) | Research Linux folders notifications and packaging | T019 | blocked |
| [T155](tasks/T155-run-deferred-linux-work-after-j1.md) | Run deferred Linux work and checks after the J1 hold | — | blocked |

## M5 — Profiles and rule modes

Goal: Users manage profiles and apply allowlist/blocklist rules consistently on the three primary platforms.

Exit criteria:

1. Owner-approved composition semantics, versioned schemas, an empty start under N3 and preservation of subsequent profile data are verified.
2. T032 child tasks deliver profile editors, multi-profile runtime, essential-app behavior, list validation and platform integrations; all are accepted.
3. Shared examples and platform checks cover empty lists, simultaneous profiles, active edit rejection, session cleanup and relevant folder behavior.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T028](tasks/T028-resolve-profile-composition.md) | Resolve simultaneous-profile rule composition | — | done |
| [T021](tasks/T021-define-profile-data-model.md) | Define the profile data model and synchronization format | T005, T028 | done |
| [T029](tasks/T029-migrate-whitelists-to-profiles.md) | Initialize versioned desktop profile storage | T002, T021 | done |
| [T032](tasks/T032-plan-profile-runtime-and-editors.md) | Plan profile runtime and platform editors | T021, T029 | done |
| [T128](tasks/T128-align-active-profile-edit-vectors.md) | Align profile transition examples and validation with active edit rejection | T021, T028 | done |
| [T129](tasks/T129-implement-shared-profile-composition-and-edit-guard.md) | Implement shared multi-profile composition and active profile edit guard | T021, T028, T029, T128 | done |
| [T130](tasks/T130-implement-shared-session-set-and-startup-selection.md) | Implement the shared active session set, default-exception overrides and startup selection | T029, T129 | done |
| [T131](tasks/T131-implement-windows-app-discovery-and-exception-resolver.md) | Implement Windows installed-app discovery and essential exception resolution | — | done |
| [T153](tasks/T153-apply-owner-answers-to-session-set-and-explorer.md) | Apply the owner's last-used and File Explorer answers | T130, T131 | done |
| [T132](tasks/T132-adopt-multi-profile-runtime-in-windows-agent.md) | Adopt multi-profile sessions in the shared controller and Windows agent | T003, T013, T048, T129, T130, T153 | planned |
| [T133](tasks/T133-enforce-windows-default-exceptions-without-broad-exemptions.md) | Enforce Windows Default Exceptions without broad directory exemptions | T131, T132, T153 | planned |
| [T134](tasks/T134-define-profile-and-session-ipc-contract.md) | Define the profile, session and default-exception IPC contract | T021, T047 | done |
| [T135](tasks/T135-serve-profile-and-session-ipc-in-windows-agent.md) | Serve profile, session and default-exception IPC in the Windows agent | T051, T130, T131, T132, T134 | planned |
| [T136](tasks/T136-implement-desktop-profile-list-and-editors.md) | Implement desktop profile management and list editors | T017, T018, T134 | planned |
| [T137](tasks/T137-implement-desktop-default-exceptions-and-app-picker.md) | Implement the desktop Default Exceptions view, installed-app picker and startup selection | T134, T136, T153 | planned |
| [T138](tasks/T138-start-windows-automatic-blocking-on-launch.md) | Start Windows automatic blocking on launch with the startup selection | T130, T135, T153 | planned |
| [T139](tasks/T139-implement-android-profile-composition-and-edit-guard.md) | Implement Android profile composition and active profile edit guard | T009, T112, T128, T129 | done |
| [T140](tasks/T140-implement-android-profile-storage-and-session-set.md) | Implement Android profile storage and the active session set | T110, T111, T112, T139 | done |
| [T141](tasks/T141-implement-android-profile-screens.md) | Implement Android profile management screens | T140 | done |
| [T142](tasks/T142-adopt-profile-composition-in-android-app-enforcement.md) | Adopt profile composition in Android application enforcement | T111, T140, T141 | done |
| [T143](tasks/T143-adopt-profile-composition-in-android-website-filtering.md) | Adopt profile composition in Android website filtering | T114, T142 | partial |
| [T144](tasks/T144-start-android-automatic-blocking-on-launch.md) | Start Android automatic blocking on launch with the startup selection | T140, T142 | done |
| [T145](tasks/T145-verify-windows-and-android-profile-parity.md) | Verify Windows and Android profile behavior parity | T133, T135, T136, T137, T141, T142, T143 | planned |

## M6 — Launch methods and session timers

Goal: Profiles run manually, on schedules, by usage/launch limits and through supported location/network triggers.

Exit criteria:

1. T033 creates and links bounded shared/runtime and per-platform implementation tasks with resolved timing/reset semantics.
2. All child tasks are implemented and accepted: timer/manual, schedule, time/launch limits, Wi-Fi, Android geofence and trigger combination.
3. Offline/restart and clock-change checks demonstrate the approved session behavior; unverified cases remain acceptance blockers.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T033](tasks/T033-plan-triggers-and-timers.md) | Plan launch methods and resilient session timers | T021 | done |
| [T088](tasks/T088-implement-shared-protected-clock-and-session-timers.md) | Implement the shared protected clock and timed session timers | T003, T021, T022, T029 | done |
| [T089](tasks/T089-implement-shared-schedule-network-and-trigger-combination.md) | Implement shared schedules, network matching and trigger combination | T088, T021, T028 | done |
| [T150](tasks/T150-apply-owner-answers-to-schedules-and-combination.md) | Apply the owner's schedule and combination answers | T089, T149 | done |
| [T090](tasks/T090-implement-shared-time-budget-and-launch-limit-engines.md) | Implement shared daily time-budget and launch-limit engines | T088, T089, T029 | done |
| [T149](tasks/T149-apply-owner-answers-to-limit-engines.md) | Apply the owner's limit answers to the shared limit engines | T089, T090 | done |
| [T091](tasks/T091-implement-windows-trigger-runtime-and-adapters.md) | Implement the Windows trigger runtime and platform adapters | T088–T090, T003, T048, T050, T052, T149, T150 | planned |
| [T092](tasks/T092-implement-desktop-trigger-editors-and-status.md) | Implement desktop trigger editors, IPC and status display | T091, T017, T032, T047 | planned |
| [T093](tasks/T093-implement-android-trigger-runtime.md) | Implement the Android trigger runtime and shared-vector tests | T088–T090, T009, T030, T031, T149, T150 | partial |
| [T094](tasks/T094-implement-android-usage-network-and-geofence-adapters.md) | Implement Android usage, launch, Wi-Fi and geofence adapters | T093, T089, T090, T030, T031, T149 | planned |
| [T095](tasks/T095-implement-android-trigger-editors.md) | Implement Android trigger editors and status screens | T093, T094, T032 | planned |

## M7 — Protection levels and emergency exit

Goal: The four specified protection levels and preconfigured emergency exit apply with truthful platform limits.

Exit criteria:

1. T034 decisions/research and child tasks cover friction, code, strict restrictions, weakening rules, emergency defaults and resistant timers.
2. Shared policy and all platform/UI child tasks are accepted; uninstall/settings capabilities have evidence and owner-accepted limitations.
3. Bypass warnings are verified; partner functionality remains deferred.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T034](tasks/T034-plan-protection-levels.md) | Plan protection levels and bypass handling | T021 | done |
| [T096](tasks/T096-implement-shared-protection-levels-and-exit-challenges.md) | Implement shared protection levels, weakening rules and exit challenges | T021, T088 | done |
| [T097](tasks/T097-implement-shared-emergency-exit-allowance.md) | Implement the shared strict-level emergency exit allowance and wait | T021, T088, T096 | done |
| [T098](tasks/T098-implement-shared-sqlite-protection-state-store.md) | Implement the shared SQLite protection state store | T029, T088, T096, T097 | done |
| [T151](tasks/T151-apply-owner-answers-to-protection.md) | Apply the owner's protection answers to the shared protection domain | T096, T097, T098 | done |
| [T099](tasks/T099-research-windows-strict-circumvention-paths.md) | Research Windows strict-level uninstall, process and settings protection | T027, T058 | done |
| [T100](tasks/T100-integrate-protection-runtime-into-windows-agent.md) | Integrate the protection runtime into the Windows agent and IPC contract | T096, T097, T098, T099, T088, T091, T003, T047, T048, T050, T051, T052, T151 | planned |
| [T101](tasks/T101-implement-desktop-protection-settings-and-exit-screens.md) | Implement desktop protection settings, exit screens and warnings | T100, T017, T018 | planned |
| [T102](tasks/T102-implement-android-protection-domain-logic.md) | Implement the Android protection domain logic against shared vectors | T009, T021, T093, T096, T097, T151 | done |
| [T103](tasks/T103-implement-android-protection-flows-and-truthful-warnings.md) | Implement Android protection flows, storage and truthful limit warnings | T102, T093, T030, T031, T144 | partial |
| [T059](tasks/T059-research-optional-windows-account-switch-restriction.md) | Research an optional Windows account switching restriction | T034 | done |

## M8 — Content and notification controls

Goal: Profiles can restrict keywords/sections and suppress blocked-app notifications where validated on the main platforms.

Exit criteria:

1. T035 creates desktop feasibility and per-platform implementation tasks using T030/T043 evidence and owner answers.
2. Keyword/section filtering and selective notification suppression child tasks are accepted, including permissions and rule-update reliability.
3. FocusManager notifications remain distinct from suppressed application notifications; NTF repeat-suppression and settings behavior have platform checks.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T035](tasks/T035-plan-content-controls.md) | Plan content filtering and notification controls | — | done |
| [T116](tasks/T116-research-windows-keyword-and-section-filtering.md) | Research Windows keyword and website section filtering | T013, T011 | partial |
| [T117](tasks/T117-research-windows-blocked-notification-suppression.md) | Research Windows blocked-app notification suppression and capture | T058 | partial |
| [T066](tasks/T066-implement-shared-content-rules-and-windows-filtering.md) | Implement shared keyword and section rules on Windows | T116, T021, T018, T022 | planned |
| [T067](tasks/T067-implement-windows-blocked-notifications-inbox.md) | Implement Windows blocked-app notification hiding and inbox tab | T117, T021, T018, T050 | planned |
| [T068](tasks/T068-implement-windows-closed-ui-blocking-notifications.md) | Deliver Windows FocusManager blocking notifications when UI is closed | T014, T049, T058 | planned |
| [T069](tasks/T069-implement-android-keyword-and-section-filtering.md) | Implement Android keyword and app/website section filtering | T030, T031, T021, T066 | planned |
| [T070](tasks/T070-implement-android-notifications-and-blocked-inbox.md) | Implement Android blocking notifications and Blocked notifications tab | T030, T031, T021 | partial |
| [T071](tasks/T071-implement-linux-content-and-notification-controls.md) | Implement Linux content filtering and notification controls | T042, T043, T066, T067 | blocked |

## M9 — Statistics and progress

Goal: Users view local usage charts, session history, blocked attempts and progress on the primary platforms.

Exit criteria:

1. T036 produces and completes collection, local storage/aggregation and platform UI tasks for STAT-001–STAT-005.
2. Verify offline reporting outside sessions, each genuine blocked attempt and preservation of personal history and awards without age-based expiry. Keep user lists out of telemetry.
3. Include designated rest days and verify achievement rules through T124 follow-ups. No exam mode. Verify cloud merging in M10.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T036](tasks/T036-plan-statistics-and-progress.md) | Plan local statistics and progress views | T021 | done |
| [T104](tasks/T104-implement-shared-local-statistics-store-and-aggregation.md) | Implement shared local statistics store and aggregation rules | T021, T022, T029 | done |
| [T152](tasks/T152-apply-owner-answers-to-statistics.md) | Apply the owner's statistics answers to the shared statistics store | T104 | done |
| [T105](tasks/T105-collect-windows-usage-session-and-blocked-attempt-statistics.md) | Collect Windows application usage, session and blocked-attempt statistics | T104, T003, T048, T049, T050, T152 | planned |
| [T106](tasks/T106-implement-desktop-statistics-ipc-and-screens.md) | Implement desktop statistics IPC and Tauri screens | T104, T105, T017, T018, T047 | planned |
| [T107](tasks/T107-implement-android-local-statistics-store-and-collection.md) | Implement Android local statistics store and collection | T104, T009, T031, T111, T115, T152, T103 | partial |
| [T108](tasks/T108-implement-android-statistics-screens.md) | Implement Android statistics and progress screens | T107, T009 | partial |
| [T124](tasks/T124-plan-achievement-catalog.md) | Plan achievement rules and progress views | T036 | planned |
| [T126](tasks/T126-plan-site-usage-measurement.md) | Assess active website time measurement | T036 | planned |

## M10 — Accounts synchronization and privacy

Goal: Optional accounts provide free basic synchronization and backup while local blocking remains fully functional offline.

Exit criteria:

1. Verify working sync for the first public release under H1. With personal sync enabled, eligible app and domain history defaults on with separate exclusions. Test offline reconciliation and deletion under H4 and P5.
2. Firebase access isolation and T038 child tasks for sign-in, profiles/settings, platform-specific lists, statistics and backup are accepted; live blocking sessions remain independent per device (L2; SYNC-004 removed).
3. Verify separate H8 opt-ins, withdrawal, exclusions and the P5 diagnostic retention periods. Record cost assumptions and privacy-review blockers.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T037](tasks/T037-resolve-account-and-sync-contract.md) | Resolve account and synchronization contracts | T021 | planned |
| [T060](tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md) | Estimate cloud costs before enabling paid services | — | done |
| [T039](tasks/T039-plan-privacy-and-telemetry.md) | Plan consent privacy and technical telemetry | — | done |
| [T072](tasks/T072-define-telemetry-inventory-and-privacy-boundaries.md) | Define telemetry inventory and privacy boundaries | T039, T037 | planned |
| [T073](tasks/T073-implement-desktop-telemetry-consent-and-withdrawal.md) | Implement Desktop telemetry consent and withdrawal | T072, T017, T038 | planned |
| [T074](tasks/T074-implement-android-telemetry-consent-and-withdrawal.md) | Implement Android telemetry consent and withdrawal | T072, T009, T038 | planned |
| [T075](tasks/T075-instrument-desktop-crash-and-usage-telemetry.md) | Instrument Desktop crash reporting and technical analytics | T072, T073, T023 | planned |
| [T076](tasks/T076-instrument-android-crash-and-usage-telemetry.md) | Instrument Android crash reporting and technical analytics | T072, T074, T023 | planned |
| [T077](tasks/T077-verify-telemetry-exclusions-and-privacy-flows.md) | Verify telemetry exclusions and privacy flows | T075, T076 | planned |
| [T023](tasks/T023-set-up-firebase-project.md) | Set up the Firebase project | T021, T037 | planned |
| [T038](tasks/T038-plan-sync-implementation.md) | Plan account and synchronization implementation | T023, T037 | planned |

## M11 — Commercial feasibility (deferred)

Subscriptions remain cancelled under M1. [P5](docs/spec/decisions.md#p5-final-clarifications-and-session-boundary) pauses T125 until the owner resumes business-model work. M11 is outside the M12 release prerequisites. No commercial collection or sale is approved.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T024](tasks/T024-research-subscriptions-and-payments.md) | Research cross-platform subscription payments | — | cancelled |
| [T040](tasks/T040-plan-paid-entitlements.md) | Plan trials billing and shared entitlements | T024, T037 | cancelled |
| [T125](tasks/T125-assess-commercial-statistics-feasibility.md) | Assess permissible commercial statistics by distribution channel | — | planned |

## M12 — Packaging distribution and public release

[Group I](docs/release/owner-release-questions.md) is deferred until the owner chooses public release. Working synchronization is required at that release under H1.

Goal: Verified packages, store submissions and a bilingual website/privacy policy support the first public free, ad-free release (per owner decision [M1](docs/spec/decisions.md#m1-completely-free-product-data-monetization-planning-deferred); future data-monetization is deferred to a separate planning session).

Exit criteria:

1. T041 produces and completes platform packaging/update/uninstall, distribution-channel and parity-acceptance tasks with owner-approved environments/regions.
2. Current official store/testing/signing requirements and Microsoft Store service compatibility are verified at release time; publication has explicit authorization.
3. M1–M10 feature/platform exit criteria and all generated release children are accepted; PAY-004 (no advertising), privacy/legal and rollback gates are met (PAY-006 paid-release gate is superseded by M1).
4. T015 website/downloads/contact/privacy content reflects actual shipped behavior and is verified after authorized publication.

| Task | Title | Depends on | Status |
| --- | --- | --- | --- |
| [T041](tasks/T041-plan-release-and-platform-parity.md) | Plan release packaging and platform acceptance | — | done |
| [T015](tasks/T015-create-product-site.md) | Create a product website with a privacy policy | T039, T041 | planned |
| [T078](tasks/T078-define-os-browser-and-region-support-matrix.md) | Define OS, browser, and region support matrix | T041, T011, T013, T044, T058 | done |
| [T079](tasks/T079-build-windows-service-installer-and-uninstall.md) | Build Windows service installer, upgrade, and uninstall flow | T041, T016, T018, T058 | planned |
| [T080](tasks/T080-verify-microsoft-store-windows-packaging.md) | Verify Microsoft Store packaging and Windows service compatibility | T041, T078, T079 | planned |
| [T081](tasks/T081-package-linux-service-and-ui.md) | Package Linux service and desktop UI for approved distributions | T041, T020, T042, T043 | blocked |
| [T082](tasks/T082-prepare-android-signed-builds-and-play-release.md) | Prepare Android signed builds and Google Play closed testing | T041, T015, T031, T078 | planned |
| [T083](tasks/T083-verify-bilingual-accessibility-and-onboarding.md) | Verify bilingual RU/EN localization, accessibility, and onboarding | T041, T018, T031, T032, T034, T039 | planned |
| [T084](tasks/T084-verify-cross-platform-offline-and-feature-parity.md) | Verify cross-platform offline operation and feature parity | T041, T016, T018, T022, T031, T032, T033, T034, T035, T036, T038, T078 | planned |
| [T085](tasks/T085-verify-operational-rollback-and-release-readiness.md) | Verify operational rollback, cleanup, and free-release readiness | T041, T015, T039, T079, T080, T082, T083, T084 | planned |
| [T156](tasks/T156-validate-on-physical-android-devices.md) | Validate on physical Android devices after main development | — | blocked |

## Deferred and Cancelled Work

- iOS follows finalization of the primary platforms; IOS-001–IOS-002 remain deferred. macOS is not planned.
- Accountability partner functionality remains deferred by PROT-011; do not implement it through protection or synchronization tasks.
- T113 was cancelled under D3. The Android website path in M3 excludes VPN.
- T004 remains cancelled because WinUI is replaced by T018. T010 remains cancelled because PostgreSQL is removed by ADR-0006. T024 and T040 are cancelled by owner decision M1 (2026-12-11: completely free product, no subscriptions; P5 defers commercial research). Their IDs and historical records are retained.
