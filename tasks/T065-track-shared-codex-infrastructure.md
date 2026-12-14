---
id: T065
title: Track shared Codex infrastructure
milestone: M0
status: done
depends_on: []
area:
  - .gitignore
  - .codex/**
  - docs/engineering/INFRASTRUCTURE_PROVENANCE.md
  - tasks/T065-track-shared-codex-infrastructure.md
  - ROADMAP.md
  - STATUS.md
---

# T065 - Track shared Codex infrastructure

## Goal

Version the installed shared Codex agents, hooks and executor defaults so clones receive the same infrastructure.

## Sources

- Owner request on 2026-12-13 to remove shared Codex ignores and commit the infrastructure.
- [Repository rules](../AGENTS.md).
- [Transfer provenance](../docs/engineering/INFRASTRUCTURE_PROVENANCE.md).

## Scope

Remove the broad Codex ignore and stage the twelve canonical infrastructure files. Preserve product files and client trust/global settings.

## Acceptance Criteria

1. All ten agent presets, hooks.json and config.toml are tracked and match the canonical source.
2. TOML/JSON, routing, hook references and scoped whitespace checks pass.
3. Provenance and task bookkeeping describe the tracked infrastructure accurately.

## Checks

Compare installed bytes with canonical files, parse TOML/JSON, invoke destination-aware routing/hook checks and inspect the staged path list and whitespace. Product tests and live client execution are outside this configuration-only change.

## Open Questions

None. Owner acceptance remains pending.

## Result

Verified: twelve shared Codex files match canonical source bytes; eleven TOML files and hooks JSON parse; destination routing/hook checks and ignore checks pass. Staged scope and whitespace are checked before commit. No product files changed. Client loading and effective execution remain unverified. Implementation is in review; owner acceptance is pending.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
