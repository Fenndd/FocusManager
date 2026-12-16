---
id: T158
title: Align the accepted ADR-0009 to ADR-0016 texts with the owner decisions
milestone: M0
status: in_progress
depends_on: []
area: ["docs/architecture/decisions/00{09,10,12,13,14,15,16}-*.md", "docs/architecture/decisions/README.md", "docs/spec/product.md", "tasks/T158-*"]
---

# T158 — Align the accepted ADR-0009 to ADR-0016 texts with the owner decisions

## Goal

The texts of the ADRs the owner accepted on 2026-12-16 state the decisions in force, so that implementers do not follow superseded proposal text.

## Sources

[Owner decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16), [O](../docs/spec/decisions.md#o-owner-answers-a-through-f--2026-12-14) and [Q](../docs/spec/decisions.md#q-owner-answers-to-the-acceptance-queue--2026-12-16); the revision notes in [2026-12-16-adr-0009-0016-overview.ru.md](../docs/reviews/2026-12-16-adr-0009-0016-overview.ru.md).

## Scope

Created on 2026-12-16 from the owner's ADR acceptance (P5 gap). Documentation only; no decision changes.

In scope:
1. ADR-0009: R1 condition and T157; OA A1–A7; remove the SM-003 snapshot from D8.1 (OA A6); mark Q17, Q18 and G-STOP-1 resolved; G-ISO-1 option A; File Explorer is a fixed default (Q4); prior browser policy restore (N1, OA A4); close the outdated MSIX minimum question in `docs/spec/product.md` (Q1 minimum Windows 10 22H2).
2. ADR-0010: OD D1/D2 and the Q5 device rule (T156).
3. ADR-0012: remove the VPN and method choice; keep the prototype evidence as history; D3, D4 and the T114 gate.
4. ADR-0013: OA A5/A7; remove "awaiting P8/G-STOP-1"; replace the reserved task IDs T116–T119, which belong to other tasks, with "child tasks of T099, IDs assigned when created"; R3 administrator limit.
5. ADR-0014: remove VPN references (including the VpnService declaration); align with C7–C12, E5–E7, F1–F3; R2 verification rule.
6. ADR-0015: E3 (no default private-mode shutdown), E4 behavior; T116 live evidence open.
7. ADR-0016: F1–F4; T117 prototype evidence open.
Historical proposal text may be kept only when marked historical; the decision sections must state the current decisions.

Out of scope: new decisions, implementation, Linux (J1).

## Acceptance Criteria

1. Each listed ADR's decision text matches R, O and Q, with no remaining statement that contradicts them outside a marked historical section.
2. ADR-0013 no longer reserves task IDs that belong to other tasks.
3. The README index rows match each ADR's status and summary.

## Checks

- Read each ADR against the listed decisions; grep for `VpnService`, `VPN`, `snapshot`, `T116`–`T119` and `Proposed` in the edited ADRs and confirm each remaining hit is current or marked historical.
- Markdown link check and `git diff --check`.

## Open Questions

None.

## Result

In progress under L1 (run fm1214-dev), started 2026-12-16.
