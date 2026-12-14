---
id: T064
title: Update provider orchestration infrastructure
milestone: M0
status: done
depends_on: []
area:
  - AGENTS.md
  - .agents/**
  - .claude/**
  - .codex/**
  - .gemini/**
  - docs/engineering/AI_ORCHESTRATION.md
  - docs/engineering/SUBAGENT_DUTIES.md
  - docs/engineering/INFRASTRUCTURE_PROVENANCE.md
  - tasks/T064-update-provider-orchestration-infrastructure.md
  - ROADMAP.md
  - STATUS.md
---

# T064 — Update provider orchestration infrastructure

## Goal

Update shared agent infrastructure to source `2b1482e19ec84909b782ef77cc4b952d8084235d`, preserving FocusManager-specific rules and the existing product work and acceptance gates.

## Sources

- Owner's explicit infrastructure transfer and local commit request on 2026-12-13.
- [Repository working rules](../AGENTS.md), including Task Execution.
- [Infrastructure provenance](../docs/engineering/INFRASTRUCTURE_PROVENANCE.md).

## Scope

Shared rules, routing and verification duties, the complete explicit Orca Syndicate skill and adapter, affected presets, provenance, and this maintenance task with one M0 row and status note. Preserve the existing ignored Codex policy, adapted workflow and all product specifications, requirements, source and task acceptance states.

## Acceptance Criteria

1. The source delta is installed with FocusManager Context and the Linux hold preserved.
2. Complete Syndicate resources, adapters, model/effort presets, hooks and local links pass static checks; offline doctor and status work without creating a ledger.
3. Provenance records the full baseline, installed paths, adaptations, preserved prior evidence and actual verification limits.
4. T064 appears once in M0 with matching task and status records; product work and acceptance gates remain unchanged.

## Checks

- Three-way comparison against `07398caf888fef3583a4528ba70f0395f7335a59`; original file hashes and scoped Git diff/whitespace checks.
- Destination static checker functions, TOML/JSON parsing, Markdown links and client includes.
- Installed `doctor.py --offline --json`, `status.py --json`, both synthetic usage-guard modes and `digest.py list`.
- Payload manifest, preserved Context bytes, task ID uniqueness and M0/status consistency.
- Product builds, Linux-host checks, live provider calls and actual client loading are outside this infrastructure-only task.

## Open Questions

None for the authorized transfer. Owner acceptance remains pending.

## Result

Verified on 2026-12-13: all four criteria have implementation evidence in the provenance receipt and ignored transfer manifest. Shared payload consistency, parsed configuration, installed offline inspection, synthetic hooks, links, preservation hashes and scoped whitespace checks passed. The FocusManager Context, adapted workflow and existing product records were preserved. Codex files remain locally ignored under the existing project policy. Product runtime tests, client loading, hook trust and live provider execution were not verified. Implementation is in review; owner acceptance has not been inferred.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
