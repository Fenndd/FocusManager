# Infrastructure Provenance

- Transfer date: 2026-12-13
- Source: canonical AI Development Infrastructure (`Fenndd/AgentsInfrastructure`).
- Source baseline: `2b1482e19ec84909b782ef77cc4b952d8084235d` (`master`, clean source tree).
- Prior installed baseline: `07398caf888fef3583a4528ba70f0395f7335a59`.
- Destination before update: `214dc6f0deb71efa4c3caba8763aabe7411e7ac3`; 0 pre-existing dirty paths preserved.
- State: applied and statically verified; included in the local infrastructure commit.
- Protected local snapshot: ignored `.agent-local/infrastructure-transfer/2026-12-13-2b1482e/` (original files, absent paths, hashes, prior Git state and verification manifest).

## Installed or Merged Paths

Directory rows include every tracked source resource recursively. The local manifest records each file and its source/destination hashes.

| Source path | Destination path | Outcome |
| --- | --- | --- |
| `.agents/agents/` | `.agents/agents/` | 9 file(s): updated; verified unchanged |
| `.claude/agents/` | `.claude/agents/` | 10 file(s): updated; verified unchanged |
| `.claude/hooks/` | `.claude/hooks/` | 3 file(s): verified unchanged |
| `.claude/settings.json` | `.claude/settings.json` | 1 file(s): verified unchanged |
| `.codex/agents/` | `.codex/agents/` | 10 file(s): updated; verified unchanged |
| `.codex/hooks.json` | `.codex/hooks.json` | 1 file(s): verified unchanged |
| `.editorconfig` | `.editorconfig` | 1 file(s): verified unchanged |
| `.gemini/agents/` | `.gemini/agents/` | 10 file(s): updated; verified unchanged |
| `.gitattributes` | `.gitattributes` | 1 file(s): verified unchanged |
| `.gitignore` | `.gitignore` | 1 file(s): retained destination adaptation |
| `CLAUDE.md` | `CLAUDE.md` | 1 file(s): verified unchanged |
| `GEMINI.md` | `GEMINI.md` | 1 file(s): verified unchanged |
| `docs/engineering/AI_ORCHESTRATION.md` | `docs/engineering/AI_ORCHESTRATION.md` | 1 file(s): updated |
| `docs/engineering/DEVELOPMENT_WORKFLOW.md` | `docs/engineering/DEVELOPMENT_WORKFLOW.md` | 1 file(s): retained destination adaptation |
| `docs/engineering/SUBAGENT_DUTIES.md` | `docs/engineering/SUBAGENT_DUTIES.md` | 1 file(s): updated |
| `docs/engineering/TASK_FORMAT.md` | `docs/engineering/TASK_FORMAT.md` | 1 file(s): verified unchanged |
| `docs/engineering/USAGE_GUARD.md` | `docs/engineering/USAGE_GUARD.md` | 1 file(s): verified unchanged |
| `presets/codex-config.toml` | `.codex/config.toml` | 1 file(s): verified unchanged |
| `templates/AGENTS.md` | `AGENTS.md` | 1 file(s): three-way merged |
| `.agents/skills/command-digest/` | `.agents/skills/command-digest/` | 2 file(s): verified unchanged |
| `.agents/skills/model-routing/` | `.agents/skills/model-routing/` | 1 file(s): updated |
| `.agents/skills/review-checkpoint/` | `.agents/skills/review-checkpoint/` | 2 file(s): updated; verified unchanged |
| `.agents/skills/security-best-practices/` | `.agents/skills/security-best-practices/` | 13 file(s): verified unchanged |
| `.agents/skills/security-threat-model/` | `.agents/skills/security-threat-model/` | 5 file(s): verified unchanged |
| `.agents/skills/session-teacher/` | `.agents/skills/session-teacher/` | 1 file(s): verified unchanged |
| `.agents/skills/syndicate/` | `.agents/skills/syndicate/` | 12 file(s): installed |
| `.claude/skills/command-digest/SKILL.md` | `.claude/skills/command-digest/SKILL.md` | 1 file(s): verified unchanged |
| `.claude/skills/model-routing/SKILL.md` | `.claude/skills/model-routing/SKILL.md` | 1 file(s): verified unchanged |
| `.claude/skills/review-checkpoint/SKILL.md` | `.claude/skills/review-checkpoint/SKILL.md` | 1 file(s): verified unchanged |
| `.claude/skills/security-best-practices/SKILL.md` | `.claude/skills/security-best-practices/SKILL.md` | 1 file(s): verified unchanged |
| `.claude/skills/security-threat-model/SKILL.md` | `.claude/skills/security-threat-model/SKILL.md` | 1 file(s): verified unchanged |
| `.claude/skills/session-teacher/SKILL.md` | `.claude/skills/session-teacher/SKILL.md` | 1 file(s): verified unchanged |
| `.claude/skills/syndicate/SKILL.md` | `.claude/skills/syndicate/SKILL.md` | 1 file(s): installed |
| Transfer receipt | `docs/engineering/INFRASTRUCTURE_PROVENANCE.md` | Updated; prior receipt evidence retained |

## Deliberate Adaptations and Omissions

- Preserved all project-specific instructions, source pointers, unrelated skills/presets, existing hook settings, configuration, product files and unfinished work.
- Three-way reconciliation used the prior source, current source and destination for changed paths; unchanged upstream paths retain destination adaptations.
- Syndicate remains Orca-only and explicitly invoked; this installation does not dispatch providers.
- Retired material from earlier transfers was retained; this source delta retires no payload paths.
- Source root instructions, README, templates/presets directories, transfer procedure, comparison/checker scripts and source tests were not copied.
- Usage-reader setup deferred; no external tools, trust entries, global settings or permissions changed. Client loading and hook trust were not observed.
- Destination adaptations preserved or merged: `.gitignore`, `docs/engineering/DEVELOPMENT_WORKFLOW.md`, `AGENTS.md`.
- Owner update on 2026-12-13 (T065): removed the broad `.codex/` ignore and versioned all ten shared agent presets, `hooks.json` and `config.toml`. Their bytes match the source baseline; optional executor defaults remain unchanged.
- Preserved FocusManager Context (including the Linux hold) and adapted workflow. Task T064, one M0 row and one status note satisfy the project task-first rule; no product acceptance status changed.

## Verification

- Verified 99 payload files against source/merged/preserved bytes, skills/adapters, routing and presets, context/duty references, skill resources and Claude/Codex hooks; parsed 14 JSON/TOML files and resolved 48 local Markdown links.
- Installed `doctor.py --root . --offline --json` and `status.py --root . --json` exited 0 without creating a Syndicate ledger. Offline readiness is separate from live provider readiness.
- Synthetic `PostToolUse` inputs to both usage-guard client modes exited 0 silently; `digest.py list` succeeded and `.agent-local/` is ignored.
- Preservation audit: 288 unrelated existing files and 0 pre-existing dirty paths retained their original bytes. Payload boundary and scoped Git whitespace checks passed before commit.
- Product build/runtime tests, provider sessions/live catalogs, effective model execution, client loading and hook trust: not verified; no product implementation was changed.

## Prior Transfer Evidence (receipt before 2026-12-13)

The retained receipt below describes earlier transfers; its checks and limitations are historical.

# Infrastructure Provenance

- Transfer date: 2026-12-11 (initial transfer 2026-11-18)
- State: applied and committed locally; post-application static checks passed. Client loading and execution remain unverified.
- Source: canonical AI Development Infrastructure source template (`AgentsInfrastructure` repository).
- Source baseline: `07398ca` (source `master`, working tree clean).
- Prior installed baseline: `5ab76bf2f5b726998b690b362a15c6e164f4ae85` (2026-11-18).

## Latest Update Delta (2026-12-11, `5ab76bf` -> `07398ca`)

- Installed `.agents/skills/command-digest/`, `.agents/skills/review-checkpoint/`, and their `.claude/skills/` adapters; updated `model-routing` and `session-teacher` canonical skills and Claude adapters.
- Installed `.agents/agents/` (9 Antigravity presets) and `.gemini/agents/` (10 Gemini CLI presets).
- Updated `.claude/agents/` (all 10 presets including `haiku-high`, `sonnet-high-lean`, `reviewer`, `verifier`, `scout`, `Explore`) and installed `.claude/hooks/` + `.claude/settings.json` (usage guard + 300k `autoCompactWindow`).
- Installed `.codex/agents/` (all 10 presets), `.codex/hooks.json`, and updated `.codex/config.toml` to `gpt-6-luna` / `max` executor default with 300k compaction and blocking waits. Note: `.codex/` remains ignored by FocusManager's `.gitignore`, preserving its existing local policy.
- Updated `docs/engineering/AI_ORCHESTRATION.md`, `docs/engineering/TASK_FORMAT.md`, and installed `docs/engineering/SUBAGENT_DUTIES.md` and `docs/engineering/USAGE_GUARD.md`. Preserved FocusManager's adapted `docs/engineering/DEVELOPMENT_WORKFLOW.md` (`docs/spec/` and `docs/architecture/decisions/`).
- Merged `templates/AGENTS.md` updates into `AGENTS.md` while preserving `## FocusManager Context` verbatim.
- Updated `.gitignore` to un-ignore `!/.agents/agents/` and ignore `.agent-local/`, preserving all existing rules and exceptions.
- Retired upstream `docs/engineering/AI_INFRASTRUCTURE_EVALUATION.md` and `.agents/skills/session-teacher/references/original-gist.md` left untouched as prior-transfer material (not auto-deleted).
- Verification (2026-12-11): destination checks via source `validate_infrastructure.py` functions (`check_skills`, `check_routing`, `check_context`, `check_skill_scripts`, `check_hooks`, `check_codex_hooks`), TOML/JSON parsing, synthetic `usage_guard.py` calls (Claude and Codex modes), `digest.py list`, and `git check-ignore .agent-local/` passed. Client loading, hook trust, and runtime execution remain not verified.

## Prior Transfer Evidence (2026-11-18, baseline `5ab76bf`)

- Preparation date: 2026-11-18
- State: applied; post-application static checks passed. Client loading and execution remain unverified.
- Source: canonical AI Development Infrastructure source template (AgentsInfrastructure).
- Source baseline: `5ab76bf2f5b726998b690b362a15c6e164f4ae85`; source worktree clean when inspected.
- Prior installed baseline: unavailable; no prior receipt found. Current destination was compared directly with the requested source; no historical baseline reconstructed.
- Destination HEAD before application: `3035e03de6b3c25545bd6b252bfd1f5ab622aed9`.
- Destination state: dirty, as verified by the parent orchestrator; existing instructions and product changes must be preserved.

## Installed or Merged Paths

This inventory records installed, merged, and verified unchanged files.

| Source path | Destination path | Outcome |
| --- | --- | --- |
| `templates/AGENTS.md` | `AGENTS.md` | Merged / updated |
| `CLAUDE.md` | `CLAUDE.md` | Unchanged; verified against destination |
| `GEMINI.md` | `GEMINI.md` | Unchanged; verified against destination |
| `.editorconfig` | `.editorconfig` | Unchanged; verified against destination |
| `.gitattributes` | `.gitattributes` | Unchanged; verified against destination |
| `.gitignore` | `.gitignore` | Unchanged; verified against destination |
| `.agents/skills/model-routing/SKILL.md` | `.agents/skills/model-routing/SKILL.md` | Merged / updated |
| `.agents/skills/security-best-practices/LICENSE.txt` | `.agents/skills/security-best-practices/LICENSE.txt` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/SKILL.md` | `.agents/skills/security-best-practices/SKILL.md` | Unchanged; verified against destination |
| `.agents/skills/security-threat-model/LICENSE.txt` | `.agents/skills/security-threat-model/LICENSE.txt` | Unchanged; verified against destination |
| `.agents/skills/security-threat-model/SKILL.md` | `.agents/skills/security-threat-model/SKILL.md` | Unchanged; verified against destination |
| `.agents/skills/session-teacher/SKILL.md` | `.agents/skills/session-teacher/SKILL.md` | Unchanged; verified against destination |
| `.agents/skills/session-teacher/references/original-gist.md` | `.agents/skills/session-teacher/references/original-gist.md` | Unchanged; verified against destination |
| `.agents/skills/security-threat-model/agents/openai.yaml` | `.agents/skills/security-threat-model/agents/openai.yaml` | Unchanged; verified against destination |
| `.agents/skills/security-threat-model/references/prompt-template.md` | `.agents/skills/security-threat-model/references/prompt-template.md` | Unchanged; verified against destination |
| `.agents/skills/security-threat-model/references/security-controls-and-assets.md` | `.agents/skills/security-threat-model/references/security-controls-and-assets.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/agents/openai.yaml` | `.agents/skills/security-best-practices/agents/openai.yaml` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/golang-general-backend-security.md` | `.agents/skills/security-best-practices/references/golang-general-backend-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/javascript-express-web-server-security.md` | `.agents/skills/security-best-practices/references/javascript-express-web-server-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/javascript-general-web-frontend-security.md` | `.agents/skills/security-best-practices/references/javascript-general-web-frontend-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/javascript-jquery-web-frontend-security.md` | `.agents/skills/security-best-practices/references/javascript-jquery-web-frontend-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/javascript-typescript-nextjs-web-server-security.md` | `.agents/skills/security-best-practices/references/javascript-typescript-nextjs-web-server-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/javascript-typescript-react-web-frontend-security.md` | `.agents/skills/security-best-practices/references/javascript-typescript-react-web-frontend-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/javascript-typescript-vue-web-frontend-security.md` | `.agents/skills/security-best-practices/references/javascript-typescript-vue-web-frontend-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/python-django-web-server-security.md` | `.agents/skills/security-best-practices/references/python-django-web-server-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/python-fastapi-web-server-security.md` | `.agents/skills/security-best-practices/references/python-fastapi-web-server-security.md` | Unchanged; verified against destination |
| `.agents/skills/security-best-practices/references/python-flask-web-server-security.md` | `.agents/skills/security-best-practices/references/python-flask-web-server-security.md` | Unchanged; verified against destination |
| `.claude/agents/opus-high.md` | `.claude/agents/opus-high.md` | Merged / updated |
| `.claude/agents/opus-max.md` | `.claude/agents/opus-max.md` | Merged / updated |
| `.claude/agents/opus-medium.md` | `.claude/agents/opus-medium.md` | Merged / updated |
| `.claude/agents/sonnet-high.md` | `.claude/agents/sonnet-high.md` | Merged / updated |
| `.claude/skills/model-routing/SKILL.md` | `.claude/skills/model-routing/SKILL.md` | Merged / updated |
| `.claude/skills/security-best-practices/SKILL.md` | `.claude/skills/security-best-practices/SKILL.md` | Unchanged; verified against destination |
| `.claude/skills/security-threat-model/SKILL.md` | `.claude/skills/security-threat-model/SKILL.md` | Unchanged; verified against destination |
| `.claude/skills/session-teacher/SKILL.md` | `.claude/skills/session-teacher/SKILL.md` | Unchanged; verified against destination |
| `docs/engineering/AI_ORCHESTRATION.md` | `docs/engineering/AI_ORCHESTRATION.md` | Merged / updated |
| `docs/engineering/DEVELOPMENT_WORKFLOW.md` | `docs/engineering/DEVELOPMENT_WORKFLOW.md` | Merged / updated |
| `docs/engineering/TASK_FORMAT.md` | `docs/engineering/TASK_FORMAT.md` | Merged / updated |
| `docs/engineering/AI_INFRASTRUCTURE_EVALUATION.md` | `docs/engineering/AI_INFRASTRUCTURE_EVALUATION.md` | Added |
| `presets/codex-config.toml` | `.codex/config.toml` | Added |
| Transfer-generated receipt | `docs/engineering/INFRASTRUCTURE_PROVENANCE.md` | Created provenance receipt |

## Deliberate Adaptations and Omissions

- Preserved FocusManager Context and all product rules from the existing modified AGENTS.md; aligned dependency wording with explicit scoped continuation authority.
- Preserved the T026 FocusManager Execution Protocol, project checks, ownership boundaries, product decision authority and task lifecycle. Updated only conflicting routing and acceptance/continuation references.
- Retained docs/spec/ and docs/architecture/decisions/ in DEVELOPMENT_WORKFLOW.md.
- Preserved .gitignore byte-for-byte: existing rules cover every shared ignore while retaining local rules and exceptions, including ignored .codex/.
- No prior provenance receipt or installed source baseline available; compared source and destination directly. No deletion or directory replacement; unrelated files remain untouched.
- Staged optional .codex/config.toml because no destination config exists; parent verified current-client support. Executor defaults only, no main-model, permission, limit or global changes.
- No optional payload omitted. The existing `.gitignore` ignores `.codex/`; this local policy is preserved, so config presence does not imply Git tracking.
- No retirement candidates identified among inspected infrastructure files. No existing file was deleted.
- Product source, tasks, roadmap, status, requirements, architecture decisions, data, credentials and unrelated configuration are excluded from this payload. Root AGENTS.md retains its existing project guidance.

## Verification

- Static staged overlay checked: four canonical skills and four adapters have matching metadata and resolved targets; four fixed Claude presets and Codex/Claude tables match the source checker invariants.
- Local Markdown links checked from staged destination-relative positions with unchanged destination fallback: 21 links resolved; no broken targets.
- Optional destination TOML parsed successfully and contains only `[agents]` defaults `gpt-6.1-sol` / `medium`; parent confirmed current-client schema support. No destination config existed to conflict.
- All 38 existing payload baseline hashes rechecked unchanged during preparation; `.gitignore` retained byte-for-byte. Changed-file hashes and payload boundaries checked; reviewable staged diff generated.
- Git status is unavailable to the worker sandbox. Parent supplied HEAD and dirty-state evidence; exact status must be audited before application.
- Product build/tests: not run; instructions/process/configuration preparation only.
- Client loading, effective model execution, routing behavior and usage savings: not verified. Static checks and staged files do not establish these.


## Related Project Bookkeeping

- Explicitly authorized FocusManager bookkeeping exception to the generic payload: added real maintenance task T046, one M0 roadmap row and a separate dated STATUS note to honor the existing task-first rule. Existing product records and acceptance states remain preserved.
- `tasks/T046-update-shared-ai-agent-infrastructure.md`: prepared maintenance task in `review`; T046 was unclaimed when checked.
- `ROADMAP.md`: exactly one M0 row added; prior content retained.
- `STATUS.md`: one dated maintenance note appended; prior bytes retained.
- Staged bookkeeping checks: ID uniqueness, task schema, one M0 row, unchanged product roadmap rows and original status prefix verified. Final application/whitespace evidence remains with the integrator.

## Applied Verification

- Applied on 2026-11-18 from source revision `5ab76bf2f5b726998b690b362a15c6e164f4ae85`.
- Prepared content hashes and original destination hashes matched before writing.
- Installed file bytes, local payload links/client includes, fixed model/effort tables, adapters, presets, and optional TOML defaults verified after writing.
- Git diff whitespace check for affected tracked infrastructure files passed.
- Existing unrelated modified/untracked file contents preserved (29 non-secret paths checked by hash).
- Client instruction loading, effective model execution, and quota savings: not verified.
