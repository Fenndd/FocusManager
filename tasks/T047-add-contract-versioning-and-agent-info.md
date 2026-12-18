---
id: T047
title: Add protocol versioning, GetAgentInfo and error codes to the UI-agent contract
milestone: M2
status: done
depends_on: ["T005", "T027"]
area: ["contracts/ui-agent-ipc.schema.json", "contracts/README.md", "contracts/generate.mjs", "contracts/generated/ts/ipc.ts", "src/Windows/FocusManager.Contracts/**", "tests/Windows/FocusManager.Agent.Tests/IpcContract*.cs", "tasks/T047-*"]
---

# T047 — Add protocol versioning, GetAgentInfo and error codes to the UI-agent contract

## Goal

Extend the T005 JSON Schema contract with the compatibility mechanisms that the proposed service model needs, before any consumer (T017, T051) depends on them.

## Sources

[ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) (Accepted with R1; D9 and hazard H12; check V9), [study mode / agent availability](../docs/spec/study-mode.md) (SM-007), [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md). Output of [T005](T005-define-contracts-schema.md): the schema layout, the type-generation command and the validation test.

This task implements the contract part of ADR-0009 D9.

## Scope

2026-12-17: T005 and T027 are done. The owner accepted ADR-0009 with R1; D9 is independent of T157. Narrowed the area to the IPC artifacts and the actual T005 test location to keep profile schema work separate; the acceptance criteria are unchanged.

In scope:
1. Envelope field `protocolVersion` (absent means 1) and the compatibility rules in `contracts/README.md`: additive optional fields are compatible; removals and semantic changes raise the major version; unknown fields are ignored in both directions; an unknown command yields `UnknownCommand`.
2. `GetAgentInfo` request and response schema: agent version, supported protocol range, platform, capabilities.
3. `errorCode` values (`InvalidRequest`, `UnknownCommand`, `UnsupportedProtocolVersion`, `Unauthorized`, `Unavailable`, `Internal`) and the rule that the `error` text carries no exception text.
4. Reserved event framing fields (`kind` response or event, `requestId`) as schema only.
5. Transport limits documented in `contracts/README.md` (maximum message size, deadlines, connection model).
6. Enforcement-status fields (whether the caller's session is enforced: `sessionEnforced`; truthful per-category state for `applications`, `folders`, and `sites`: `active`, `inactive`, `unavailable`, `helperUnavailable`) per confirmed owner decision `K1 Q9`/`Q16(a)` (internal codes need not become user-facing labels).
7. Regenerated C# and TypeScript types and extended schema tests.

Out of scope: server-side behavior (answering `GetAgentInfo`, authorization, sanitizing real errors, enforcing limits) belongs to T051. Subscription and event delivery belong to T014. The helper protocol belongs to T049. The generation mechanism itself belongs to T005. No message that T005 describes changes incompatibly.

## Acceptance Criteria

1. The schema contains `protocolVersion` (optional), `GetAgentInfo`, the `errorCode` set and the event framing fields, and `contracts/README.md` documents the compatibility rules and transport limits.
2. Regenerating C# and TypeScript types with the T005 command produces no diff against the committed files.
3. Schema tests pass for: a document with unknown fields; a request without a version (the WinUI client); an error response for each `errorCode`; a document with an unsupported major version, which the validation helper rejects.
4. Existing T005 test documents still validate unchanged.
5. The enforcement-status fields (`sessionEnforced` and per-category `active` / `inactive` / `unavailable` / `helperUnavailable`) validate against the schema per `K1 Q9`/`Q16(a)`.

## Checks

- Run the generation command established by T005 and confirm a clean diff.
- Run `dotnet test FocusManager.Windows.slnf` on Windows, including the schema compatibility tests.
- Inspect `contracts/README.md` for the rules and limits; compare the schema with ADR-0009 D9.

## Open Questions

Update 2026-12-16: ADR-0009 is accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)), with the R1 condition. This contract task does not depend on the T157 outcome.

## Result

Implementation by the delegated contract worker (advanced, GPT-6.3 Astra high).
The IPC schema, generator, generated C# and TypeScript types, C# `IpcProtocol`
helpers and `IpcContractSchemaTests` implement the wire contract. There is no
change to the server loop, the WinUI client or the profile schema.

1. **Verified**: `contracts/ui-agent-ipc.schema.json` and `contracts/README.md`
   checked against ADR-0009 D9: version and discovery, six error codes, reserved
   framing, compatibility, bounded message size, connection count and deadlines.
2. **Verified**: `node contracts/generate.mjs` then `node contracts/generate.mjs --check`
   reported current artifacts (`Messages.g.cs` and `generated/ts/ipc.ts`).
3. **Verified**: unknown fields in either direction, version omission, all six
   errors, discovery/version checks and unsupported major rejection passed.
4. **Verified**: original valid T005 documents and unchanged WinUI serialization
   pass. Two original additional-property rejection samples are now positive
   cases with unchanged JSON per D9. Malformed known fields are still rejected.
5. **Verified**: caller state and all four wire states round-trip. Partial status
   groups, invalid states, mixed discriminators and integer text codes fail.

Windows check: `dotnet test FocusManager.Windows.slnf --no-restore --filter "(FullyQualifiedName~IpcContractSchemaTests|FullyQualifiedName~WhitelistContractMapperTests)&Category!=Integration" -v:q`
passed 49/49 (46 schema, 3 mapper). `node contracts/validate-profile-model.mjs`
passed 8 valid / 8 rejected examples and 18 composition cases. `git diff --check` passed.

**Open required check, not an acceptance criterion failure**: the unfiltered
`dotnet test FocusManager.Windows.slnf` remains unverified. Only contract tests
were selected; unrelated suites and `Category=Integration` (including real
Windows registry writes) were not run on the owner's machine. The owner will run the full
command in an isolated Windows environment during final QA. Downstream consumers
can use the verified schema and generated types without the host integration
check. Runtime behavior and transport enforcement remain T051, delivery T014.
No TypeScript workspace type-check or independent review is claimed by this worker.

**Integration, 2026-12-17.** The delegated intake agent provisionally accepted the verified wire output only ([S5](../docs/spec/decisions.md#s5-t047-wire-contract)). That earlier disposition covered the wire output only; the full Windows check is still unverified.

**Provisional implementation acceptance (2026-12-18).** The versioned wire contract and generated artifacts are accepted for consumers, not the live transport, installed agent or registry. Independent source review on the integrated baseline checked compatibility and discovery, errors, bounded framing, state encoding and the existing contract fixtures (49 targeted tests previously passed). Under [S81](../docs/spec/decisions.md#s81-accept-reviewed-implementations-and-defer-complex-verification), the owner delegated acceptance after independent review and took the outstanding complex check(s) for final QA. Marked `done` for implementation scheduling, not platform sign-off. See the [owner QA checklist](../docs/reviews/owner-manual-qa.md); no new platform run or pass is claimed.
