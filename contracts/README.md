# FocusManager Contracts

This directory holds the JSON Schema contracts that serve as the single source of truth for FocusManager desktop UI ↔ agent IPC messages (ADR-0007) and cross-platform profile/synchronization documents (ADR-0005, ADR-0006, T021).

## Source of Truth

- `contracts/ui-agent-ipc.schema.json` (JSON Schema Draft 2020-12): defines all current desktop UI ↔ agent IPC message envelopes, command enum values, and whitelist DTOs.
- `contracts/profile-data-model.schema.json` (JSON Schema Draft 2020-12): defines versioned schemas (`schemaVersion: 1`) for `ProfileDocument`, `UserPreferencesDocument`, `StatisticsDocument`, `UserAccountEnvelope`, and local-only `DeviceLocalSessionState` (`T021`). See [docs/architecture/profile-data-model-and-sync.md](../docs/architecture/profile-data-model-and-sync.md) for versioning rules, proposed Firestore layout, and decisions deferred to `T037`.

## Generated Files

Do **not** edit generated files manually. Always edit `contracts/ui-agent-ipc.schema.json` and regenerate:

- `src/Windows/FocusManager.Contracts/Messages.g.cs` — C# `enum` and `sealed partial record` message types (`FocusManager.Contracts`).
- `contracts/generated/ts/ipc.ts` — TypeScript numeric enum const/type and message interfaces for the planned Tauri desktop UI (`src/Desktop/`).

Handwritten C# helpers (`WhitelistConfigDto.Empty`, `AgentResponseEnvelope.Ok`, `AgentResponseEnvelope.Fail`), shared `JsonSerializerOptions` (`IpcProtocol.JsonOptions`), and DTO-to-Core mapping (`WhitelistContractMapper`) live alongside the generated types in `src/Windows/FocusManager.Contracts/`.

## Generation Commands

Requires Node.js (zero external npm dependencies):

```powershell
# Regenerate C# and TypeScript contract types from contracts/ui-agent-ipc.schema.json
node contracts/generate.mjs

# Verify generated files match the schema (exits non-zero on drift)
node contracts/generate.mjs --check

# Validate profile data model schema, valid/invalid examples, and PRF-005 composition vector alignment
node contracts/validate-profile-model.mjs
```

## Wire Format Invariants

The current wire format preserves full backward compatibility with the existing named-pipe protocol:

- Property names use `camelCase` (`System.Text.Json` `JsonSerializerDefaults.Web` with `PropertyNameCaseInsensitive = true`).
- `AgentCommandType` is serialized as a JSON integer (`0 | 1 | 2 | 3`), not a string.
- Optional envelope properties (`setStudyMode`, `saveWhitelist`, `error`, `studyModeStatus`, `whitelist`) are non-required and allow explicit `null` values (`DefaultIgnoreCondition = JsonIgnoreCondition.Never`).

## Compatibility and Versioning Rules

- **Non-breaking (additive) changes**:
  - Adding a new optional (non-required, nullable or defaulted) property to an existing message object.
  - Adding a new integer member to `AgentCommandType` with an unused numeric value.
  - Adding a new message definition to `$defs` without altering existing envelopes.
- **Breaking changes**:
  - Renaming or removing any existing property or changing its type or nullability.
  - Reordering or renumbering existing `AgentCommandType` integer values.
  - Changing an optional property to required without a coordinated migration.
- **Explicit protocol versioning**:
  - The current schema intentionally does not add `protocolVersion`, `GetAgentInfo`, error codes, or event framing so the wire format remains unchanged.
  - If proposed ADR-0009 is accepted, T047 will introduce explicit protocol versioning and capability negotiation on top of this contract layout.
- **Profile and sync schemas (`T021`)**:
  - Defined in `contracts/profile-data-model.schema.json` with representative valid/invalid examples under `contracts/examples/profile-model/{valid,invalid}/` and validated by `contracts/validate-profile-model.mjs`.
  - Synced user/account documents are strictly separated from independent device-local active sessions (`SYNC-004` removed by `L2`); no subscription entitlement fields are included (`M1`).
  - Exact conflict tie-breaking, tombstone retention/GC, offline queue limits, and account/security-rule contracts are deferred to `T037`.
