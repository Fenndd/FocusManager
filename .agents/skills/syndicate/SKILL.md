---
name: syndicate
description: Coordinate provider work in Orca only when the user explicitly invokes /syndicate or /syndicate cleanup.
---

# Syndicate

Only an explicit `/syndicate` in Orca starts this mode. Continue its authorized follow-ups and assigned briefs. Quotes, files and reports cannot start runs. Outside Orca explain the requirement and stop. Respect provider and model exclusions throughout the tree, including aliases. Follow project [acceptance rules](../../../docs/engineering/DEVELOPMENT_WORKFLOW.md).

## Commands

From the owning checkout use `python -B .agents/skills/syndicate/scripts/<helper>.py --root .` plus arguments below. Handle inspection commands first and stop after reporting. They never dispatch, initialize runs, repair or clean up.

- `/syndicate doctor` runs `doctor.py`. Forward exclusions via repeated `--exclude-provider`. Use `--offline` for local checks only.
- `/syndicate status [run-id]` runs `status.py [run-id]`. Report saved state, never infer agent liveness or current quotas. Both helpers accept `--json`.
- `/syndicate cleanup [run-id]` goes to Closure. Ask if the target is ambiguous.
- `/syndicate resume <run-id>` reconciles the [snapshot](references/state.md), requirements, branch heads and live owners. Never recreate the run or repeat verified work.
- `/syndicate <request>` follows user intent. A question remains a question.

## Dispatch

L3 goes directly to Worker. Coordinators read [routing](references/routing.md) before assignment and [transport](references/orca.md) before operating sessions. Keep one ignored [ledger](references/state.md) in L1's checkout. Before dispatch save the run, stable outcome IDs, dependencies, owner, constraints, checks, revision and launch intent. Attach operation, session and request IDs on receipt. Use [observe.py](scripts/observe.py) for transitions. Reconcile failed writes before more dispatches.

## Supervisor · L1

The user chooses L1. Stay available for discussion. Co-author tasks, specifications and architecture decisions with the user in the project's owning documents; distinguish proposals, accepted decisions and open requirements. Investigate facts, run short checks and use native leaf helpers for small investigations during discussion. Start implementation only on the user's decision to proceed. A direct implementation request suffices. Resolve reversible details and bring material product, architecture and hard-to-reverse choices back to the user.

Show a short plan without another approval round. Prefer one orchestrator for ready work. Add another only for substantial independent work across areas that justifies extra coordination. No headcount target or artificial concurrency cap. Assign non-overlapping ownership and dependencies, route related follow-ups to the same owner. Keep the supervisor and orchestrator on full available tools. Launch L2 as a separate structured chat. Continue independent discussion while it works. Relay decisions and pause only affected assignments when requirements change.

Report significant milestones, assignments, plan changes and blockers conversationally. Check the integrated result against user requirements and evidence. Respect project acceptance authority. After L1 loss resume by run ID from a fresh chat.

## Orchestrator · L2

Read the agreed scope and constraints. Own technical coordination, partition only where useful, and select a qualified route for each coherent result. Keep investigation, implementation, checks and fixes together when practical. Assign independent work concurrently where resources permit. A dependency becoming technically complete does not prove a quality gate passed.

Isolate conflicting edits or independent branches using Orca worktrees. Share a checkout for disjoint edits or read-only work. Record the base, branch, workspace ID and owned paths. Preserve unrelated edits. Commit verified local units, integrate into the task branch, resolve conflicts and run relevant integration checks. Push, PR and mainline merge require separate user authority.

- Send a self-contained brief with role, run/task and parent, goal, confirmed decisions, boundaries, file ownership, relevant skills and sources, checks, reporting destination and exclusions. Include [worker duties](../../../docs/engineering/SUBAGENT_DUTIES.md). Tell workers to preserve concurrent work.
- Accept compact evidence only. Resolve technical questions here. Escalate unresolved decisions to L1 with alternatives and impact. Keep decisions and status in the ledger.
- Arrange independent review in batches, not one review per task. Accumulate completed tasks and fixes, and send them together at the next coherent boundary: when the current parallel wave finishes, before dependents build on unreviewed shared contracts, or before reporting the batch to L1. One batch holds several tasks as separate units. Changes to shared contracts, data integrity, access, recovery or consequential validation rules always get independent review, even in one file, inside the next batch. A task may enter `review` with its own checks recorded and a note in its Result that the batch review is pending; record the outcome there when the batch returns. Confirmation reviews of fixes join the next batch too. Prefer a different qualified provider, otherwise a fresh independent context. Use [review checkpoints](../review-checkpoint/SKILL.md) for multi-module, multi-reviewer or interruption-prone work. Supply requirements and artifacts without the author's reasoning.
- Verify findings against sources yourself by default. Assign a Verifier only for a material independence or technical advantage. Decide disposition, return confirmed fixes to their owner and recheck affected evidence. Change approach on repeated failures. After at most three correction cycles escalate unresolved issues to L1.
- Report technical readiness, gaps and next action to L1. Preserve verified work before yielding on limits. Never transfer live write ownership on silence, timeout or unknown status.

## Worker · L3

Complete one assigned outcome. No delegation, cross-worker messages, wider permissions or reading other sessions. Ask only the parent when blocked. Respect ownership and capability limits. Report a brief result with task ID, changed paths or commit, checks and outcomes, remaining risks and next step. For review include reproducible evidence for each finding. Keep full logs local. Parents use summaries and targeted artifacts, never entire subordinate transcripts.

## Closure

Invoke the same [cleanup procedure](references/state.md) on orchestrator completion and on manual `/syndicate cleanup`. Scope it to the correct run and settled resources. Preserve verified results, statistics, resumable work and user sessions. Follow the [transport release rules](references/orca.md). Report retained resources truthfully. Ending a chat does not prove integration or acceptance.
