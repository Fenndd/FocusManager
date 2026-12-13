# State, statistics, and cleanup

`scripts/state.py` stores orchestration state in `.agent-local/syndicate/state.sqlite3`. This is project-local, ignored by Git, and shared across supervisor sessions for one checkout. Run one command at a time for a given run; SQLite uses a busy timeout, write-ahead logging, full synchronous commits, and immediate write transactions to serialize state transitions. A process interrupted before commit leaves the prior state available for resume.

State and statistics contain task/run IDs, short task summaries, roles, provider/model/effort, status transitions, duration, observed token counts and quota readings, retry counts, checks and review counts. Do not store prompts, responses, credentials, private source text or secrets. Use structured labels and metrics. The helper accepts only a fixed metric field set and does not call AI to produce, summarize or analyze metrics.

## Commands

Call the helper with the repository root before the subcommand:

```powershell
python .agents/skills/syndicate/scripts/state.py --root . init
python .agents/skills/syndicate/scripts/state.py --root . run-start run-2026-001 --summary "Implement a tested infrastructure skill"
python .agents/skills/syndicate/scripts/state.py --root . task-set run-2026-001 T001 ready --summary "Build the state helper" --role executor --provider claude --model "claude-haiku-5-5" --effort high
python .agents/skills/syndicate/scripts/state.py --root . task-set run-2026-001 T001 in_progress
python .agents/skills/syndicate/scripts/state.py --root . snapshot run-2026-001
python .agents/skills/syndicate/scripts/state.py --root . stats --run-id run-2026-001
python .agents/skills/syndicate/scripts/state.py --root . run-status run-2026-001 paused --next-action "Resume after quota reset"
```

`task-set` records a transition event, inherits previously saved role and model assignment fields, and measures duration from the latest start/retry transition when work reaches review, failure, partial or verified status. It preserves an existing parent task when an update omits one. A task may reference only an existing parent in the same run, and cycles are rejected. The `observe.py --root . task-set ...` wrapper records the transition first, then samples Orca quota where available. A quota sampling failure leaves the task transition intact.

Use the `event` command for structured milestones such as provider switches and reviews. Supply only the metric keys accepted by `state.py`; values are numeric. `snapshot` returns the run, current tasks, registered scratch/worktrees, recent events and the next action. `stats` aggregates event counts by role, provider, model, effort and event type, plus numeric metrics. It does not infer a provider ranking or change routing rules.

### Measurement coverage

`stats` counts events, including repeated transitions. It does not count distinct agents. Each aggregate has a `samples` count. No samples gives null, while a measured zero stays zero. `run_elapsed_ms` sums completed run wall times. `duration_ms` sums recorded work intervals, including overlapping parent and child work. Neither estimates billable time. Session, weekly and monthly quota observations are account snapshots, not attributable per-task costs.

Task model and effort are requested settings. When execution evidence exists, record it separately with `event RUN --type execution_observed --task-id TASK --model ID --outcome client` (source: `client`, `provider` or `runtime`). Include only observed provider and effort. Missing fields remain unknown. `observed_models`, `observed_providers` and `observed_efforts` count these reports separately. No launch receipt alone establishes runtime identity.

The ledger can reconstruct assignment attempts and provider choices. Token use, check counts, review findings, task category and complexity need explicit evidence via `event`. Missing coverage prevents reliable first-pass quality, cost and profile comparisons. No performance analysis, rankings or policy changes run automatically.

Complete a run only after tasks are verified or deliberately cancelled. Save a concise checked outcome in a project-local text file and pass it to the completion command:

```powershell
python .agents/skills/syndicate/scripts/state.py --root . run-complete run-2026-001 --verified-summary-file .agent-local/syndicate/runs/run-2026-001/verified-results.md --next-action "None"
```

The saved result and transition history remain in SQLite for recovery and later user-requested analysis.

Verified results and run state are committed first. Read the bounded continuation snapshot before cleanup so the supervisor can still resume any work marked incomplete. Invoke the shared cleanup helper manually or from the supervisor's completion hook with:

```powershell
python -B .agents/skills/syndicate/scripts/state.py --root . cleanup <run-id>
```

## Disposable scratch

Create only explicitly disposable, Syndicate-owned scratch through the helper:

```powershell
python .agents/skills/syndicate/scripts/state.py --root . scratch-create run-2026-001 build-probe
```

The returned directory is registered in the database and carries a matching ownership marker. Keep source files, user data, local settings and unsaved work elsewhere. Cleanup removes only registered scratch paths for a completed run with verified results already committed. It checks the exact run-scoped path, the ownership marker, symlinks/junctions in all ancestors and descendants, and refuses unsafe or modified path redirections. It removes successfully cleaned or already absent registrations from the current snapshot and preserves entries that fail a safety check.

## Registered Git worktrees

After creating a disposable worktree with Orca, save its exact `orca worktree create --json` response inside `.agent-local`, then explicitly register its ID, path, branch and intended integration ref:

```powershell
python .agents/skills/syndicate/scripts/state.py --root . worktree-register run-2026-001 <worktree-id> --path <absolute-worktree-path> --branch refs/heads/<branch> --target-ref <integration-ref> --creation-receipt-file .agent-local/syndicate/runs/run-2026-001/worktree-create.json
```

Registration requires Orca's `created-by-cli` provenance and exact matching receipt, path, branch and Git worktree metadata. During cleanup, the helper checks that the registered path exists, is a separate worktree, has the recorded branch, is clean (including untracked files), and that its HEAD is an ancestor of the target ref. It identifies the primary checkout from Git's worktree list, since the current ledger root may itself be linked.

The helper never removes a Git worktree, branch, Orca session or terminal. It writes `cleanup-manifest.json` under the run state directory. The supervisor must check Orca's current workspace and agent/worker liveness, inspect ignored files and project-local user data, and repeat Git checks immediately before removing the exact registered worktree without force. Preserve its branch and all user-created files, settings, worktrees and sessions. If any fact is unknown, keep the worktree.
