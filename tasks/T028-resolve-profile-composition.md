---
id: T028
title: Resolve simultaneous-profile rule composition
milestone: M5
status: done
depends_on: []
area: ["docs/spec/profiles.md", "docs/spec/study-mode.md", "test-vectors/**"]
---

# T028 — Resolve simultaneous-profile rule composition

## Goal

Obtain and record the owner decision needed to define the profile model and simultaneous-session semantics.

## Sources

[Profiles](../docs/spec/profiles.md) (PRF-005), [sessions](../docs/spec/study-mode.md) (SM-004, SM-005),
[L1 owner answers](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection).

## Scope

In scope: present concrete allowlist/blocklist conflicts, empty categories, ending one of two sessions and live edits; record the owner answer next to PRF-005 and encode approved examples.
Out of scope: choosing a composition rule for the owner, implementation or unrelated product questions.

## Acceptance Criteria

1. PRF-005 contains the explicit owner-approved rule with decision provenance.
2. Approved examples cover overlapping modes, empty lists, ending one session and live edits; T021 links to that rule.

## Checks

- Review the owner answer against the updated specification and examples.
- Check that no proposal is represented as an accepted decision.

## Open Questions

None. The owner confirmed composition in L1 on 2026-11-18; apply PRF-005 and preserve PRF-004 empty-category behavior.

## Result

Completed specification alignment, shared examples, and T021 handoff (tier-2 executor `model: inherit`; independent read-only review verdict: **Accept**; moved to `review` awaiting owner acceptance):

- Verified L1 provenance and clarified the owner-approved composition rule in [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles) (nonempty allowlists intersect, nonempty blocklists union, any block takes precedence, empty categories impose no restriction per PRF-004, ending one session removes only its contribution per SM-004, permitted live edits recompute immediately per SM-005/PROT-004/PROT-006) and linked [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions) and [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session) to PRF-005 and the shared examples.
- Added 17 platform-independent shared examples in [test-vectors/profile-composition.json](../test-vectors/profile-composition.json) and documented their format in [test-vectors/README.md](../test-vectors/README.md), covering allowlist+blocklist overlap, allowlist+allowlist overlap and disjoint intersection, blocklist+blocklist union, empty allowlist/blocklist categories (alone, combined, and cross-category), ending one of two active sessions and ending the last session, and live profile edits (adding to blocklist/allowlist, emptying a category, and strict-level edit rejection under PROT-004).
- Linked [T021](T021-define-profile-data-model.md) directly to [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles) and [test-vectors/profile-composition.json](../test-vectors/profile-composition.json).

Checks:
- `python -c "import json; data = json.load(open('test-vectors/profile-composition.json', encoding='utf-8')); print('Loaded', len(data['cases']), 'cases')"` — **verified** (17 cases, valid JSON).
- Reference-evaluator semantic check across all 17 cases against PRF-004/PRF-005/SM-004/SM-005/PROT-004 — **verified** (17 unique cases, all assertions pass).
- Relative markdown link and heading-anchor check across all 5 edited markdown files — **verified**.
- `git diff --check` — **verified** (clean, no whitespace errors).
- Runtime test-vector loader execution — **not verified** (`test-vectors/profile-composition.json` is a specification-level shared vector set; wiring into a runtime loader and profile runtime belongs to T022/T032, and no C# code was modified).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
