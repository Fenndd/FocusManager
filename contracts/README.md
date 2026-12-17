# FocusManager Contracts

This directory holds the JSON Schema contracts that serve as the single source of truth for FocusManager desktop UI ↔ agent IPC messages (ADR-0007) and cross-platform profile/synchronization documents (ADR-0005, ADR-0006, T021).

## Source of Truth

- `contracts/ui-agent-ipc.schema.json` (JSON Schema Draft 2020-12): defines all current desktop UI ↔ agent IPC message envelopes, command enum values, and whitelist DTOs.
- `contracts/profile-data-model.schema.json` (JSON Schema Draft 2020-12): defines versioned schemas (`schemaVersion: 1`) for `ProfileDocument`, `UserPreferencesDocument`, `StatisticsDocument`, `UserAccountEnvelope`, and local-only `DeviceLocalSessionState` (`T021`). See [docs/architecture/profile-data-model-and-sync.md](../docs/architecture/profile-data-model-and-sync.md) for versioning rules, proposed Firestore layout, and decisions deferred to `T037`.

## Generated Files

Do **not** edit generated files manually. Always edit `contracts/ui-agent-ipc.schema.json` and regenerate:

- `src/Windows/FocusManager.Contracts/Messages.g.cs` — C# `enum` and `sealed partial record` message types (`FocusManager.Contracts`).
- `contracts/generated/ts/ipc.ts` — TypeScript numeric command constants, string unions and message interfaces for the planned Tauri desktop UI (`src/Desktop/`).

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

## Desktop IPC v1

The schema and generated types define the wire contract. The limits, dispatch and
error handling below are requirements for T051, **not** a claim that the current
console agent implements them. See [ADR-0009 D9](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md#d9-contract-additions-and-ownership).

### Compatibility and versioning

- Use camelCase JSON. Requests carry integer `command`, responses carry boolean
  `success`. These discriminators are reserved and mutually exclusive.
  Existing commands remain 0 (get study status), 1 (set study mode), 2 (get
  whitelist) and 3 (save whitelist). Unknown integer commands return
  `UnknownCommand`; never dispatch an unknown command as a default.
- In either direction, missing `protocolVersion` means major version 1 (including
  WinUI). Only 1 is supported here. Reject other majors before dispatch with
  `UnsupportedProtocolVersion`. JSON `null` is not an absent version: validate
  the raw JSON before binding nullable fields. C# `IsSupportedVersion` and
  `IsCompatible` check the version and advertised inclusive range respectively;
  deserialization alone does not validate the schema.
- Ignore unknown properties in both directions, including in nested objects.
  Add optional fields or unused command numbers without changing the major.
  Renaming, removing, requiring previously optional fields, changing types,
  nullability or semantics, and renumbering commands require a new major.
  Existing `setStudyMode`, `saveWhitelist`, `error`, `studyModeStatus` and
  `whitelist` retain explicit nulls where permitted. Omit unused new fields.
- `requestId` is an optional nonempty opaque correlation string. Reserve
  `kind` on outbound agent frames for `response` (default) or `event`.
  The example shows correlation; no subscription or event delivery is
  implemented here (T014).

### Agent discovery, status and errors

`GetAgentInfo` (command 4) takes no payload. Example request and reply:

```json
{"command":4,"protocolVersion":1,"requestId":"probe"}
```

```json
{"success":true,"kind":"response","protocolVersion":1,"requestId":"probe","agentInfo":{"agentVersion":"0.5.0","minProtocolVersion":1,"maxProtocolVersion":1,"platform":"windows","capabilities":["studyMode"]}}
```

Return only agent version, supported positive major range (minimum no greater
than maximum), platform and unique capability names. The example values are
illustrative. Ignore unrecognized capabilities; never infer support from the
version number alone. An older agent may not support discovery.

Keep `studyModeStatus.isEnabled` for older clients. Report the caller's
`sessionEnforced` boolean and `applications`, `folders` and `sites` together,
or omit all four for legacy replies. Each category reports `active`,
`inactive`, `unavailable` or `helperUnavailable`. A missing group means unknown,
not inactive; `isEnabled` alone does not establish enforcement.

Failure replies have `success: false`. Use `errorCode` for decisions, not the
optional `error` text. Legacy failures may lack a code. Provide only a safe,
sanitized message: never expose exception text, stack traces or private paths.

| Code | Meaning |
| --- | --- |
| `InvalidRequest` | Malformed request or invalid command payload |
| `UnknownCommand` | Unrecognized numeric command |
| `UnsupportedProtocolVersion` | Unsupported major version |
| `Unauthorized` | Caller not permitted |
| `Unavailable` | Required service or operation unavailable |
| `Internal` | Unexpected internal failure |

### Transport limits (T051 enforcement)

- One request and one reply per local pipe connection, then close. No
  multiplexing. At most eight concurrent connections per agent.
- One UTF-8 JSON line without BOM per direction, terminated by LF or CRLF.
  Maximum 1 MiB (1,048,576 bytes) per payload, excluding the terminator.
  Bound reads before buffering a whole line; close on overflow.
- Agent: 1 second to read a complete request from acceptance and 1 second
  to write the complete reply from write start. Deadlines do not reset per
  byte. Client: 3 seconds total including connect, write and read. Close
  on timeout. A transport failure is not authorization denial or a confirmed
  state change.

## Other contracts

- **Profile and sync schemas (`T021`)**:
  - Defined in `contracts/profile-data-model.schema.json` with representative valid/invalid examples under `contracts/examples/profile-model/{valid,invalid}/` and validated by `contracts/validate-profile-model.mjs`.
  - Synced user/account documents are strictly separated from independent device-local active sessions (`SYNC-004` removed by `L2`); no subscription entitlement fields are included (`M1`).
  - Exact conflict tie-breaking, tombstone retention/GC, offline queue limits, and account/security-rule contracts are deferred to `T037`.
