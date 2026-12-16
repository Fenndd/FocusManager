---
id: T158
title: Align the accepted ADR-0009 to ADR-0016 texts with the owner decisions
milestone: M0
status: done
depends_on: []
area: ["docs/architecture/decisions/00{09,10,12,13,14,15,16}-*.md", "docs/architecture/decisions/README.md", "docs/spec/product.md", "docs/spec/content.md", "docs/spec/protection.md", "docs/spec/platforms/android.md", "tasks/T158-*"]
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

Done by a worker (tier sonnet-high, documentation) under L1, run fm1214-dev, 2026-12-16. Documentation only; no decisions were added. Status is left to L1.

Changes per file:
- ADR-0009: the Acceptance line states acceptance with the R1 condition (T157), the old proposal-revision bullets are marked historical, and a new section "Owner decisions in force (R1, OA, Q)" lists R1, OA A1–A7, Q4 (File Explorer is a fixed, non-removable default exception), G-ISO-1 option A, N1 prior-policy restore, the Windows 10 22H2 minimum (Q1) and the J1 hold. D8.1 no longer has the SM-003 start exemption or snapshot (OA A6). Q17, Q18 and G-STOP-1 are marked resolved, with pointers, in the K1 map, the D6 R2 text, D8.2, the open-questions table and the gates list. D7 gains the prior-policy restore bullet, the D7.1 gate is resolved, the D8.2 cleanup service is marked as selected (OA A4), and A7 notes the E1.1/E1.2 browser restart.
- `docs/spec/product.md`: the MSIX minimum-version question is replaced by a resolved note pointing to Q1.
- ADR-0010: OD D1/D2 immediate blocking, the Q5 device rule (T156, revisit if a mechanism fails), Google Play review moved to T082 as a release condition.
- ADR-0012: rewritten around consented address-bar filtering (D3, D4); the dual-method proposal, the VPN evidence and the VPN alternatives are kept under "Historical proposal (superseded)"; the gate is T114.
- ADR-0013: OA A5/A7 and R3 administrator limit; "awaiting P8/G-STOP-1" removed; the reserved IDs T116–T119 are replaced by "child tasks of T099, IDs assigned when created".
- ADR-0014: VPN references removed; aligned with C7–C12, Q1, E5–E7, F1–F3 and D5; R2 verification rule (emulator per task, devices in T156).
- ADR-0015: E3 (ask the user to enable the extension in private mode, no default shutdown), E4 behavior, E2/E5–E7; T116 live evidence open and not a gate.
- ADR-0016: F1–F4 and Q1 minimum; the "unsupported on the website channel" option is superseded; T117 prototype evidence open and not a gate.
- `docs/architecture/decisions/README.md`: rows for ADR-0009, 0010, 0012–0016 and the paragraph after the table now match.

Questions added (not settled by the decisions): ADR-0009 (which parts of D1–D10 still apply if T157 shows no service is needed) and ADR-0015 (where the signed section-rule catalog is hosted, E7).

Checks:
- Grep of the edited ADRs for `VpnService`, `VPN`, `snapshot`, `T116`–`T119`, `Proposed` and `pending`: every remaining hit is current text, a description of existing code (the H-table), or inside a marked historical section. Verified.
- Relative-link and anchor check (GitHub-style slugs) over the seven ADRs, the README and `product.md`: 0 broken. Verified.
- `git diff --check`: clean. Verified.
- No .NET or contract checks apply (documentation only).

L1 additions after the worker: `docs/spec/content.md`, `docs/spec/protection.md` and `docs/spec/platforms/android.md` now call ADR-0014, ADR-0015 and ADR-0016 accepted, and the protection.md P8 note points to R2; ADR-0015 and ADR-0016 carry an R1 caveat for the SessionHelper host.

Independent review (2026-12-16, reviewer preset in a fresh context, read-only): accept; no statement contradicts R, Q or O outside marked historical sections; links and anchors resolve; `git diff --check` clean. Its two low findings (this record's file list; the SessionHelper caveat) are fixed; the nit on G-ISO-1 option C wording is procedural and kept.

Limitations: the task files T047–T052, T066, T067 and T114 keep older wording in their bodies; their Open Questions carry the 2026-12-16 ADR acceptance notes. T112 is done and historical.

Accepted on 2026-12-16 under the owner's delegation ([T148](T148-record-second-delegated-acceptance.md)): documentation only, all three criteria verified, independent review clean after the fixes.
