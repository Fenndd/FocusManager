# Selecting an assignment

The [role matrix](../scripts/matrix.json) is the authoritative list of requested models and reasoning efforts. P1, P2 and P3 are subscription preferences within a role, independent of reasoning difficulty. Never assign to use up a quota. One qualified executor can inspect, implement, test, document and correct a coherent result. Do not spread a task across roles just because the roles exist.

| Role key | Selection |
| --- | --- |
| supervisor | User-selected initiating chat. Do not switch it. |
| orchestrator | Coordinate substantial work. Estimate coordination difficulty separately from worker difficulty. |
| explorer | Targeted, read-only local discovery where a separate search is useful. |
| executor | Default implementation owner. Include bounded diagnosis and checks. |
| advanced_executor | Start here for a concrete known capability gap. Escalate from executor if evidence shows poor progress or inadequate results. Pass the failing example and verified partial work. |
| reviewer | Independent read-only assessment at a coherent review boundary. |
| external_researcher | Optional, targeted investigation of external documentation, discussions or research. Cite primary sources and distinguish evidence from inference. |
| verifier | Optional independent test of a specific claim when technical ability or independence materially improves the orchestrator's own check. |

For cases outside the matrix use the [shared routing gates](../../../../docs/engineering/AI_ORCHESTRATION.md). Preserve any stronger quality, independent review or safety requirement. Do not change a role to bypass a provider limit. Never silently substitute a different model version.

## Run the router

From the project root, inspect a sanitized snapshot with `python -B .agents/skills/syndicate/scripts/route.py --mode quota`. Write the assignment request to an ignored UTF-8 JSON file, then run `python -B .agents/skills/syndicate/scripts/route.py --request <file>`. For example, when a provider is excluded for this run:

```json
{"role":"executor","purpose":"new","session_constraints":{"excluded_providers":["claude"]}}
```

Pass exclusions on every request. Set `advanced_required` for known insufficiency or `basic_executor_failed` after poor execution. Use `unavailable_models` for individual unsupported model IDs. A nonzero exit means no dispatch. Inspect warnings, confirm the provider, model and effort against actual launch capabilities, then carry them into the assignment. A recommendation alone never starts a model.

Record transitions with `python -B .agents/skills/syndicate/scripts/observe.py --root <ledger-root> task-set <run> <task> in_progress --role <role> --provider <provider> --model <requested-id> --effort <requested-effort> --owner <handle>`. Use the same command with the outcome status and evidence summary after the assignment. The helper records current subscription usage before and after without copying account details. Concurrent work and resets affect readings, so differences are not per-agent costs. Missing or stale measurements stay unknown. Keep observed runtime identity and any available token counts as separate evidence in the ledger.

## Budget assumptions

The matrix starts with provisional hard and soft floors of 5% and 10% per window and equal capacity weights. These are adjustable starting assumptions, not measured provider equivalences. The fallback score combines pressure on each usable window with time until reset. Exact ties follow role priority. For a manually calibrated comparison supply a complete `balance_basis` with `calibrated: true`, `capacity_work_units`, `spent_work_units` and `estimated_assignment_work_units` keyed by provider. Never infer those units from raw percentages.

For dynamic headroom, populate `reserve_forecast` per provider from the current plan. Include the supervisor and active orchestrators in the commitments. Supply only known figures, in percentage points of each individual window. Example fragment for one subscription:

```json
{
  "reserve_forecast": {
    "codex": {"hours_to_cover": 2, "session_burn_percent_per_hour": 4,
              "weekly_burn_percent_per_hour": 1, "committed_session_percent": 6,
              "committed_weekly_percent": 2}
  },
  "estimated_quota_cost_percent": {"codex": {"session": 3, "weekly": 1}}
}
```

Omitted forecasts cannot protect unrecorded commitments. Report uncertain admission when the cost is unknown. Use `purpose: new` for fresh work. Reserve `continue` and `cleanup` for bounded completion and handoff. A user override of the hard floor must be specific and explicit.

## Selection order

1. Apply explicit user restrictions to all descendants, including model families exposed through another provider. Filter for capabilities, tools, role independence, available models and effort settings. Never guess an unsupported combination. Use the same qualification check after a replacement.
2. Consult fresh quota before significant dispatches, after large stages, on refusal and on stale data. Refresh once when supported. Discount aged readings. Unknown capacity is a last choice, never evidence of a full budget. Track current commitments and supervisor needs across simultaneous work. Neither raw percentages nor task counts alone measure comparable capacity.
3. Choose within the qualified role by usable budget relative to resets, short and weekly windows, expected work and reserves. Prefer P1 under comparable conditions, P2 if needed and P3 if P2 would worsen balance. Do not reassign healthy active work for marginal changes. Preserve a useful existing context for related corrections. Native launch and chat creation overhead confer **no** ranking advantage.
4. Only then choose transport. For the same provider use the narrowest verified native profile for the exact model and effort. A legacy role name is insufficient when it selects a different model or effort. Use a matching roleless profile and put role, read/write boundaries and specific skill paths in the brief. If supported, grant missing tools only to this child for this task and remove temporary grants on completion. Otherwise use a verified full profile when needed, disclose the wider access and never claim tool isolation. Do not create persistent ad hoc profiles. For another provider follow [Orca transport](orca.md).
5. Preserve requested and observed settings separately. Report meaningful substitutions and unavailable evidence. Operational quota decisions can use current readings and active reservations. Do not analyze stored performance statistics or adjust policy without a separate user request.

## Limited or interrupted work

When no route can protect reserves, stop new assignments. Use soft reserve only for bounded completion, checkpoints and handoff. Preserve hard capacity for the supervisor's conversation and recovery unless the user overrides it. Save the constraint and earliest known reset. Resume automatically only on a verified wake mechanism for still-authorized work. Recheck ownership, quota and changed requirements before resuming. Otherwise leave a resumable checkpoint and tell the user.

For a limited leaf, reconcile committed and uncommitted changes, verify that the prior writer cannot continue, then transfer just the unfinished portion. For a limited orchestrator the supervisor first inventories active children and pending messages. Preserve their assignments, issue one new L2 owner and redirect summaries where supported. If the previous owner cannot be fenced, keep affected writes paused. Never mistake a request timeout, a missing quota reading or a closed tab for proof of exit.
