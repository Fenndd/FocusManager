# FocusManager Contracts

This directory holds the JSON Schema contracts that serve as the single source of truth for FocusManager desktop UI ↔ agent IPC messages (ADR-0007) and cross-platform profile/synchronization documents (ADR-0005, ADR-0006, T021).

## Source of Truth

- `contracts/ui-agent-ipc.schema.json` (JSON Schema Draft 2020-12): defines all current desktop UI ↔ agent IPC message envelopes, command enum values, and whitelist DTOs.
- `contracts/profile-data-model.schema.json` (JSON Schema Draft 2020-12): defines `ProfileDocument` at `schemaVersion: 4` (T150: device-local schedules, retaining T152 rest weekdays) and local-only `DeviceLocalSessionState` at `schemaVersion: 2` (T151); `UserPreferencesDocument`, `StatisticsDocument` and `UserAccountEnvelope` remain at `schemaVersion: 1`. The envelope's version is independent of each nested profile's version. Each schedule requires `allDay`. Equal endpoints require `allDay: true`, and `timeZone` is invalid even when null. See [docs/architecture/profile-data-model-and-sync.md](../docs/architecture/profile-data-model-and-sync.md) for versioning rules, proposed Firestore layout, and decisions deferred to `T037`.

## Generated Files

Do **not** edit generated files manually. Edit the source schema and regenerate after changes to `contracts/ui-agent-ipc.schema.json` or the T021 definitions it references:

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

### Profile and session commands (T134)

These additions do not change the default major. Callers must discover support
(`profiles` capability for this command set). These are wire requirements, not
implemented handlers: T051 authenticates and bounds requests; T135 dispatches
only in the caller's partition. Do not select a partition from a message field.
A receiver must classify unsupported majors and unknown numeric commands
before strict v1 shape validation so the corresponding errors remain distinct.

Each row names the command, required request field and successful reply field.
New successes include `success: true` and `replyTo` equal to the numeric command;
an acknowledgement needs no other payload. Clients check that `replyTo` matches.
Failures use `success: false` and `errorCode` without a success payload or `replyTo`.
For the profile-specific error codes below, omit `kind` or use `response`;
legacy `studyModeStatus` and `whitelist` may be omitted or explicitly null.

| Command | Request | Successful reply |
| --- | --- | --- |
| 5 ListProfiles | none | `profiles`: live profile documents (possibly empty) |
| 6 GetProfile | `profileId` | `profile` |
| 7 CreateProfile | `profile` | stored `profile` |
| 8 UpdateProfile | `profile`, identified by its own ID | stored `profile` |
| 9 DeleteProfile | `profileId` | acknowledgement |
| 10 StartManualSessions | nonempty, unique `profileIds` | `sessionStarts`, one outcome per ID in request order |
| 11 EndSession | `sessionId` | acknowledgement |
| 12 ListActiveSessions | none | `activeSessions` on this device |
| 13 ListDefaultExceptions | none | `defaultExceptions`, including protected components |
| 14 SetDefaultException | `defaultException`: `key` and `enabled` | acknowledgement |
| 15 ListInstalledApplications | none | `installedApplications` with display name, path and source |
| 16 GetStartupSelection | none | `startupSelection` |
| 17 SetStartupSelection | `startupSelection` | effective `startupSelection` |

Example request and reply (separate lines on the wire):

```json
{"command":10,"profileIds":["study","missing"]}
```
```json
{"success":true,"replyTo":10,"sessionStarts":[{"profileId":"study","state":"started","session":{"sessionId":"a","profileId":"study","triggerKind":"manual","startedAtUtc":"2026-12-17T09:00:00Z"}},{"profileId":"missing","state":"profileNotFound"}]}
```

See `x-commandExamples` in `ui-agent-ipc.schema.json` for every pair. In these
templates only, `{"$fixture":"profile-study-allowlist.json"}` stands for the
whole [valid profile](examples/profile-model/valid/profile-study-allowlist.json),
not a wire token. The C# tests expand that one local fixture before validating
and round-tripping both directions.

The schema references `ProfileDocument`, `ActiveLocalSession` and
`StartupProfileSelection` by relative URL in `profile-data-model.schema.json`.
Register that local file by its `$id` when validating. Its own document
versions and closed shapes still apply; the IPC version and unknown-field
rule do not override document validation. The generator follows those local
references only, emits reachable records with a `Dto` suffix and does not
fetch anything. Regenerate when either schema changes. Validate raw messages
before binding: generated records alone cannot enforce conditional fields.
Never log full profile or credential material. Never return a truncated list
or treat an oversized message as a successful write.

Owner [Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions)
supersedes the older removable Explorer and packaged-app assumptions:

- A manual start returns `started` with the created session, `alreadyActive`
  without adding a reason, `profileNotFound`, `profileDeleted` or
  `unsupportedTrigger`. Batch success means outcomes are available, not that
  every profile started. Last-used IDs are agent-owned (all still-active
  manual starts); setting startup preferences must not replace them with
  client-supplied history. Windows startup means sign-in.
- Ordinary defaults `clock` and `calculator` accept `enabled: false` to remove
  and `true` to re-enable. `file-explorer` is a `fixedDefault`, not a removable
  entry. A `protectedSystemComponent` is never editable; its key is stable
  even if a path or package is unavailable. The system drive root is a
  non-app entry, not a recursive grant. Folder restrictions still apply.
- Packaged picker rows require `package.familyName` and `package.applicationId`.
  A versioned package full name or executable path is not a substitute.
  T135/T137 must wire discovery and profile persistence for that identity;
  no guessing an application ID when unavailable.

Use the following additional errors **only for these commands**. Existing
commands keep the original error set and sanitized text rules.

- `ActiveProfileReadOnly`: reject a write, replacement or deletion of an active
  profile at every protection level without mutating it.
- `InvalidApplication`, `ApplicationNotFound`, `DuplicateApplication`,
  `InvalidSite`, `DuplicateSite`, `InvalidFolder`, `DuplicateFolder`: invalid
  entries, missing executables or normalized duplicates. Existence, path and
  host normalization and immutable roots require handler checks.
- `ProfileNotFound`, `DuplicateProfile`, `SessionNotFound`: missing target or
  duplicate create. `ProtectedSession`: exit needs an unavailable challenge.
  `FixedDefault` and `ProtectedSystemComponent`: immutable target, never
  treated as an ordinary override.

**Legacy retirement.** Until the coordinated T132/T134/T135/T136 desktop
cutover, preserve the current WinUI and tray commands. After cutover keep
recognizing 1 `SetStudyMode`, 2 `GetWhitelist` and 3 `SaveWhitelist` in v1 but
return `Unavailable` when there is no legacy store/control. Never silently
select a profile, migrate old lists into a profile or report a no-op as
success. Command 0 remains the status query. Removing or reinterpreting a
command requires a new major and coordinated client migration. Never reuse
the numbers.

## Other contracts

- **Profile and sync schemas (`T021`)**:
  - Defined in `contracts/profile-data-model.schema.json` with representative valid/invalid examples under `contracts/examples/profile-model/{valid,invalid}/` and validated by `contracts/validate-profile-model.mjs`.
  - Synced user/account documents are strictly separated from independent device-local active sessions (`SYNC-004` removed by `L2`); no subscription entitlement fields are included (`M1`).
  - Exact conflict tie-breaking, tombstone retention/GC, offline queue limits, and account/security-rule contracts are deferred to `T037`.
