---
id: T121
title: Record owner decisions A through F
milestone: M0
status: done
depends_on: []
area: ["AGENTS.md", "docs/**", "tasks/**", "ROADMAP.md", "STATUS.md"]
---

# T121 — Record owner decisions A through F

## Goal

Capture the owner's 2026-12-14 answers and reconcile the affected plans without starting implementation.

## Sources

Owner answers A1–F4 in chat, [decision log](../docs/spec/decisions.md), [workflow](../docs/engineering/DEVELOPMENT_WORKFLOW.md) and [task format](../docs/engineering/TASK_FORMAT.md).

## Scope

Product decisions, contradictions in specifications and planning, outstanding questions and verification gates. No runtime, contract or fixture changes. No approval of entire ADRs or new implementation.

## Acceptance Criteria

1. Every answer is traceable, including superseded defaults, qualifications and unanswered details.
2. Current specifications and task handoffs identify changed behavior, obsolete work and remaining proof.

## Checks

Inspect changed sources, links, dependency graph, task index, cancellation and diff whitespace.

## Open Questions

See the [current handoff](../STATUS.md#waiting-on-the-user).

## Result

Verified both documentation criteria on 2026-12-14. Decision O records A1–F4. Updated the controlling specifications, proposed ADR notices, coverage, release matrix, task gates and handoff. T113 is cancelled, T122 planned. T032 retains follow-up for historical fixtures. Prior implementation evidence is unchanged.

Checked affected paths and local links, task/roadmap parity, no live dependency on T113, graph acyclicity and diff whitespace. No implementation, platform checks or broader ADR acceptance. Remaining B4 and schedule details are recorded in STATUS.md. Awaiting acceptance of this documentation.

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository). The owner confirmed that the record matches the owner's decisions.
