---
id: T134
title: Define the profile, session and default-exception IPC contract
milestone: M5
status: done
depends_on: ["T021", "T047"]
area: ["contracts/ui-agent-ipc.schema.json", "contracts/generated/ts/ipc.ts", "contracts/generate.mjs", "contracts/README.md", "src/Windows/FocusManager.Contracts/Messages.g.cs", "tests/Windows/FocusManager.Agent.Tests/IpcContract*.cs", "tasks/T134-define-profile-and-session-ipc-contract.md"]
---

# T134 — Define the profile, session and default-exception IPC contract

## Goal

Add versioned UI-agent messages for profile management, manual sessions, Default Exceptions, installed-application discovery and the startup selection, with generated C# and TypeScript types.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles)–[PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [SM-006](../docs/spec/study-mode.md#sm-006-warning-about-empty-categories), [SM-007](../docs/spec/study-mode.md#sm-007-agent-status-in-the-ui), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications)
- Owner decisions [K1 Q7/Q9](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation) as amended by [Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T021](T021-define-profile-data-model.md) `ProfileDocument` and `StartupProfileSelection`, [T047](T047-add-contract-versioning-and-agent-info.md) protocol versioning and error codes, [contracts/README.md](../contracts/README.md), [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md).

The accepted T047 output supplies the verified IPC schema and generated types. T134 does not consume its open unfiltered Windows integration check. T021 is done. The scoped generator change is required to resolve the canonical T021 definitions offline without copying or relaxing their validation rules.

In scope:
1. Additive commands: list, get, create, update and delete profiles carrying the T021 `ProfileDocument`; start a manual session for one or more profile IDs; end a session by ID; list active sessions; list Default Exceptions and Protected System Components with classification, reason, identity and enabled state; enable or remove an ordinary default; list installed applications; get and set `StartupProfileSelection`.
2. An error code for a rejected write to an active profile, and validation errors for a nonexistent or duplicate application and an invalid site or folder entry, following T047's error rules.
3. Retirement plan for `SetStudyMode`, `GetWhitelist` and `SaveWhitelist` under T047's compatibility rules.
4. Regenerated types and schema tests.

Out of scope: agent handlers (T135), UI (T136, T137), early-exit challenges for ending a session (T100, T101), trigger and protection editor messages (T092, T101), synchronization, Linux transport (J1).

## Acceptance Criteria

1. `contracts/ui-agent-ipc.schema.json` defines every command and response in scope with examples; `node contracts/generate.mjs --check` reports no drift.
2. Schema tests accept valid examples, reject malformed profile, session and override messages, and confirm the active-profile rejection error code.
3. `contracts/README.md` documents the new commands, error codes and the legacy-command retirement plan.

## Checks

- `node contracts/generate.mjs` then `node contracts/generate.mjs --check`; `node contracts/validate-profile-model.mjs`.
- `dotnet test FocusManager.Windows.slnf` (contract tests).
- `git diff --check`.

## Open Questions

None.

## Result

Implementation by the delegated contract worker (advanced, GPT-6.3 Astra high),
2026-12-17, on the integrated T151 schema (base `1ab355a`).

1. **Verified**: `contracts/ui-agent-ipc.schema.json` defines 13 request/reply
   pairs (5-17) with executable `x-commandExamples`. `contracts/generate.mjs`
   follows the canonical profile definitions locally. `node contracts/generate.mjs`
   then `node contracts/generate.mjs --check` verified the regenerated
   `Messages.g.cs` and `contracts/generated/ts/ipc.ts`. No T021 schema changes.
2. **Verified**: `IpcContractSchemaTests.cs` registers the model locally;
   `IpcContractProfileTests.cs` validates all examples before and after C#
   round-trip, both profile fixtures, discriminator/payload coupling, malformed
   profiles, sessions, startup settings and immutable overrides. It also checks
   `ActiveProfileReadOnly` and every other new error, and the Q4 picker identity.
3. **Verified**: `contracts/README.md` lists all commands, errors and v1
   retirement rules, including the coordinated T132/T134/T135/T136 cutover
   with T017/T018 rather than silently redirecting legacy writes.

Checks on Windows:

- `dotnet test FocusManager.Windows.slnf --no-restore --filter "(FullyQualifiedName~IpcContractSchemaTests|FullyQualifiedName~WhitelistContractMapperTests)&Category!=Integration" -m:1 -p:UseSharedCompilation=false -v:q`:
  92 passed, zero failed/skipped. These are contract checks, not a full
  Windows run or a live server exercise. No OS integrations selected.
- Review correction: profile-specific errors reject a status/whitelist payload
  and event framing without tightening legacy failures. The same 33 malformed
  cases run from an isolated test-output copy reproduced 3 false accepts
  against the previous IPC schema (`08114ee`), and passed 33/33 against the
  fixed schema. Positive controls preserve explicit nulls, unknown fields and
  legacy shapes.
- `node contracts/validate-profile-model.mjs`: 8 valid, 8 rejected, 18
  composition cases. `git diff --check` passed.
- Additional local `tsc --noEmit --target es2022 --strict --skipLibCheck` check:
  all 13 expanded pairs typed as the generated envelopes and positive/negative
  keyword scope and weekday array checks passed on a temporary fixture.

**Verification boundary.** Independent inspection of the original `08114ee` confirmed that all 13
new command pairs are exercised, with no change to legacy test cases or traits. The independent reviewer cleared the failure-frame correction in `0249b24` against the reviewed tree `9cf5696`. The integration agent also verified that the corrected failure guard covers exactly the 14 new codes, with the original conditions intact, and that all 26 unique schema references resolve locally.
The eight excluded hosted cases exercise only commands 0-3 (one success sequence)
or failures for null, empty, whitespace, malformed JSON, command 1 or 3 without
payload, and unknown command 99. None invokes commands 5-17. They stay unverified
under T047's full-suite check; this is not a claim that every legacy case passed.

**Acceptance.** Provisionally accepted on 2026-12-17 by the delegated integration
agent under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting)
for AC1-AC3 and their scoped contract checks. The independent scope review found
no missing in-scope check or owner gate. [S9](../docs/spec/decisions.md#s9-t134-profile-ipc-compatibility)
records the compatibility choices. No handlers, authorization or UI implemented
or tested here. T135/T137 must still carry the manifest application ID through
discovery and canonical profile storage; the current discovery and path-only
rules do not supply Q4 picker persistence. Regenerate after future canonical
schema changes. Do not separately cut over the legacy UI or agent.
