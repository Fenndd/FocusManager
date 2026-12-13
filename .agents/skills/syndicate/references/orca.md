# Structured Orca transport

Use the installed orca-cli guide and its executable selection rules. Read the installed orchestration guide for native Orca operations. Examples below use ORCA as a placeholder. Pin the local environment and the intended exact workspace. Do not copy these commands to a remote host. This version supports local Orca only.

## Responsibility boundary

| Capability | Decision and reason |
| --- | --- |
| Identity, model catalog, worktrees, account readings | Use Orca. Match workspace identity and branch, consult actual launch catalogs and report missing data. |
| Run / Task / Dispatch, worker-start | Do not use for new Syndicate chat assignments on builds where worker-start follows the tab preference and can start a terminal with the real brief. An Orca Task succeeding also does not imply a passed review. Keep ownership and gates in the local ledger. |
| Chat creation | Request a blank chat first. Even agent launch with --surface chat can fall back to a terminal. No business prompt in launch arguments. |
| Delivery and completion | Use direct chat send and request-scoped wait, or addressed Orca mail with a reply. This works between ordinary sessions without requiring a dispatched worker to create a nested Run. Never mix both delivery methods for the same assignment. |
| Review, routing, reserves, recovery | Apply Syndicate decisions and the local state record. Never infer provider budgets, actual execution settings or stopped processes from a launch receipt. |

## Start a separate L2 or cross-provider L3 chat

1. Check the user exclusions, role, allowed tools and selected model against `ORCA agent models --agent <provider> --environment local --json`. Use the exact catalog ID and supported effort. Preserve direct user settings. If a restriction requires positive runtime proof that Orca cannot provide, skip this route. Never switch to another model silently.
2. Get the exact worktree ID from the selected Orca workspace. Record launch intent and a unique task ID before mutation. From the skill directory run `python scripts/chat.py <provider> "<repoId>::<path>" --model <id> --effort <effort>`. Persist emitted IDs as they arrive. A new empty chat may have no placement until its first message. Only a fixed readiness probe without project content may be sent then, after a structured launch receipt and matching workspace and chat ID. A terminal fallback receives nothing. Report the unused resource and leave unrelated tabs alone.
3. Require successful exit and a final placement_confirmed result for the selected provider and workspace. Bind the new session and launch operation to this run and task. Before reuse match the original ledger record, assignment owner and scope. Inspect placement again with `python scripts/chat.py <provider> "<repoId>::<path>" --check <session>`. This does not prove ownership or model. Do not reuse a session with changed, ambiguous or unknown lineage. Client-reported execution evidence goes in separate fields from requested settings.
4. Send one compact brief to the verified child. For background discussion use `ORCA orchestration send --environment local --to orca_session_id:<id> --type question --subject "<task id>" --body-file <brief> --json` with a request for one reply via `orchestration reply` to the message ID. Use a UTF-8 brief in ignored storage. The receipt confirms storage only. A plain chat is not an Orca Dispatch. Never fake Task IDs or use worker_done in a plain chat. Replies should identify the task and reference verifiable work. Yield for incoming messages where supported. Do not run a background mailbox reader.
5. For a bounded synchronous turn use `ORCA agent send orca_session_id:<id> "<single-line brief>" --environment local --json` and save receipt.requestId. Use `ORCA agent wait <requestId> --timeout 45 --environment local --json`. Check the session and request, done, success and own. A shared turn needs independent task correlation. On timeout continue the same wait as needed. Read only the final summary with `ORCA agent read <id> --limit 1 --environment local --json`, checking role and task ID. A truncated preview from agent show may omit evidence. Never read a full history.
6. On uncertain delivery preserve all IDs and follow only the CLI recovery instructions, replaying the exact original request with its reported retry ID where supported. Do not resend on silence. A failed launch, refusal, fenced chat or ambiguous completion requires reconciling live ownership, local changes and the run record before further work.

## Release

For a settled, owned Orca Dispatch use the installed worker teardown guide and verify release. A direct chat has no dispatch ID. If this build provides no targeted chat close operation, retain and report its ID after saving results. Do not substitute terminal close, workspace-wide cleanup or browser tab commands. The cleanup hook may remove only scoped disposable resources after the state checks. Never remove an active workspace or a user's checkout. Preserve the original session for related follow-ups when useful.
