---
id: T160
title: Restore linear main history and configure GitHub merges
milestone: M1
status: review
depends_on: [T159]
area: ["AGENTS.md", "ROADMAP.md", "STATUS.md", "tasks/T160-linear-main.md"]
---

# T160 ? Restore linear main history and configure GitHub merges

## Goal

Keep the individual commits from PR #7 visible on main without an aggregate merge commit.

## Sources

Owner approval on 2026-12-18 and [T159](T159-consolidate-and-publish-history.md).

## Scope

Back up main, reparent the acceptance record, publish with an explicit lease and document the approved GitHub settings in [AGENTS.md](../AGENTS.md).

## Acceptance Criteria

1. Preserve all 89 commit IDs and the accepted tree while removing the PR #7 merge from main.
2. Allow rebase and squash, disable merge commits and enable automatic branch deletion.

## Checks

Verify the bundle, compare Git trees and ancestry, inspect remote heads, GitHub repository settings and workflow runs.

## Open Questions

None.

## Result

1. Verified the private backup with `git bundle verify`. Replaced the parent of the T159 acceptance
   commit with `f560eb9`. The original `5c375df` and replacement `23a55d1` have identical trees.
   All 89 commits from PR #7 retain their IDs. Published with a lease on `f63cd9a` and verified
   that only main remained on the remote. PR #7 retained its merged state.
2. Verified all four settings by reading the repository API after the update. Recorded the merge
   policy in AGENTS.md and updated the roadmap and status. The publication changed Markdown only,
   so neither workflow ran on `23a55d1`. No application code changed.

Awaiting owner acceptance.
