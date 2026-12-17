---
id: T150
title: Apply the owner's schedule and combination answers
milestone: M6
status: done
depends_on: ["T089", "T149"]
area: ["contracts/profile-data-model.schema.json","contracts/examples/profile-model/**","contracts/validate-profile-model.mjs","contracts/generated/ts/ipc.ts","src/Windows/FocusManager.Contracts/Messages.g.cs","src/Shared/FocusManager.Core/Profiles/ProfileDocumentMapper.cs","src/Shared/FocusManager.Core/Triggers/Schedule/ScheduleActivationSource.cs","src/Shared/FocusManager.Core/Triggers/Schedule/ScheduleProfileReader.cs","src/Shared/FocusManager.Core/Triggers/Network/WifiModels.cs","src/Shared/FocusManager.Core/Triggers/Network/WifiMatcher.cs","src/Shared/FocusManager.Core/Triggers/Network/WifiActivationSource.cs","src/Shared/FocusManager.Core/Triggers/Abstractions/ActivationModels.cs","src/Shared/FocusManager.Core/Triggers/Combination/**","src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs","src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileScheduleMigration.cs","tests/Shared/FocusManager.Core.Tests/ProfileDocumentMapperTests.cs","tests/Shared/FocusManager.Core.Tests/Profiles/VectorProfile.cs","tests/Shared/FocusManager.Core.Tests/Triggers/Combination/**","tests/Shared/FocusManager.Core.Tests/Triggers/Network/NetworkVectorRunner.cs","tests/Shared/FocusManager.Core.Tests/Triggers/Network/NetworkVectorTests.cs","tests/Shared/FocusManager.Core.Tests/Triggers/Network/WifiSourceTests.cs","tests/Shared/FocusManager.Persistence.Sqlite.Tests/ProfileFixtures.cs","tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileScheduleMigrationTests.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Statistics/SqliteStatisticsStoreTests.cs","test-vectors/trigger-schedule.json","test-vectors/trigger-network.json","test-vectors/trigger-combination.json","docs/spec/triggers.md","docs/spec/profiles.md","tasks/T150-*"]
---

# T150 — Apply the owner's schedule and combination answers

## Goal

Schedules, Wi-Fi reasons and the combiner follow the owner's T089 answers of 2026-12-16.

## Sources

[Q1](../docs/spec/decisions.md#q1-limits-and-triggers), C3, C3.1 and C11 in [OC](../docs/spec/decisions.md#oc-triggers), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md), [T021](T021-define-profile-data-model.md) contract rules.

## Scope

Created on 2026-12-16 from the owner's answers (P5 gap). In scope: a versioned profile data model change that removes the per-schedule `timeZone` field and adds an explicit all-day option, with equal endpoints rejected without it; the evaluator reads the all-day option from the profile model; an unavailable network reason keeps the session at the friction and password levels as at strict; confirm in vectors that wired, mobile data and VPN never satisfy a Wi-Fi trigger and that a skipped or repeated end uses its first occurrence.

Uses the already verified shared schedule and activation contracts of T089 and T149; their partial Windows validation is not consumed. Out of scope: Windows 10 build 19045 IANA runtime check (T089 open item), native adapters, real network/host enforcement, unfiltered Windows host tests and editors (T092, T095). The local repair archive is not synchronized.

## Acceptance Criteria

1. The schema, examples and validator reject a schedule with equal endpoints and no all-day option and accept the all-day form; the `timeZone` field is gone under a new contract version.
2. Combination vectors show an unavailable network reason keeping the session at friction, password and strict, and ending it at normal when it was the only reason.
3. Network and schedule vectors cover wired/VPN-only connectivity and skipped/repeated ends as answered.

## Checks

- `node contracts/validate-profile-model.mjs`, `node contracts/generate.mjs --check`.
- `dotnet test FocusManager.Shared.slnf` on Windows.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

**Implemented and independently reviewed.** ProfileDocument v4 replaces the per-schedule zone with required `allDay`. Standard Draft 2020-12 conditions reject equal ASCII `HH:mm` endpoints unless all day is explicit. JS checks every equal and adjacent minute pair; the Core reader checks the same rules and feeds the existing device-zone schedule source. DST gaps use the first valid instant and repeated ends use the first occurrence; repeated-hour non-reopening is covered by the Q1 vectors.

SQLite v11 upgrades readable v3 profiles after the T149 v10 ledger migration. Valid unequal windows keep their enablement, days and wall-clock endpoints; their legacy zones do not shift execution. The local archive retains the original windows when zone metadata is removed or an equal (formerly inert) window is omitted. Invalid/future rows are kept untouched. The archive and profile updates roll back together. Tests verify reopening, preservation of a paused protected timer, existing session and usage ledger, and failure/retry. The repair UI belongs to the editors.

Confirmed Ethernet-only, mobile-only, VPN-only and disconnect are not new matches. Unavailable observations (including unreadable required access-point identifiers) are neither match nor departure. A previously confirmed, unsuppressed network reason only holds its current friction/password/strict session. Confirmed loss starts one finite grace: subsequent missing or mixed network samples cannot reset it. Expiry is repeatable if the first terminal report was missed; an unavailable report with a different explicit occurrence cannot retain the old reason. Unknown or grace-only reports cannot start or attach to a later session after a failed start. Normal can end when the network was the only reason. Manual and other observed reasons remain independent. Existing recovery without source evidence does not infer a match.

Checks on Windows (offline local package cache, synthetic only):

- `node contracts/validate-profile-model.mjs`: 8 valid examples, 9 invalid examples and all 18 composition cases passed.
- `node contracts/generate.mjs --check`: generated C# and TypeScript match.
- `dotnet test FocusManager.Shared.slnf --no-restore -m:1 --disable-build-servers -p:UseSharedCompilation=false`: 1,244 Core and 310 SQLite passed; zero failed/skipped. Five added case executions verify the original protected grace at friction/password/strict, skipped delivery, explicit occurrence mismatch and an independent network that remains active. The obsolete required vector name was updated without removing the coverage check.
- Windows Agent.Tests, same bounded options, `--filter "(FullyQualifiedName~IpcContractSchemaTests|FullyQualifiedName~WhitelistContractMapperTests)&Category!=Integration"`: 92 passed, zero failed/skipped.
- The exact test tree was 54a382f82c30abc4add7f0054a088cab178b72d8 (only this result note was updated afterward). The three scoped .NET TRX files were checked for counts and skips.
- Three vector suites parse; `git diff --check` clean.

No Windows 10 19045, network adapter, registry, enrolled device, emulator/VM or unfiltered host test ran. This does not close the open native evidence in T089/T149.

**Delegated acceptance (2026-12-17).** The integration agent provisionally accepted this shared scope under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting). Independent review cleared the corrected occurrence and grace handling at `a075e8e` after `28ec41a`. The only change from the tested tree was this task's evidence. The integration agent confirmed all three test reports and the generated and example checks. No release approval or additional host coverage is implied.
