# FocusManager

Focus blocker for study and work: profiles with allow-lists or block-lists of apps, websites and folders,
schedules and limits, and protection levels against bypassing.

- Main platforms: Android, Windows, Linux; iOS later (`docs/spec/product.md`).
- Windows has a background agent and a WinUI 3 app. The Tauri desktop UI and the Android app also have source and build instructions below; this is not a release or platform-verification claim.
- Linux development is on [owner hold](docs/spec/decisions.md#j1-linux-development-hold) as of 2026-11-18; current work is conserved until the owner explicitly decides to resume.
- Plan: [ROADMAP.md](ROADMAP.md). Current work: [STATUS.md](STATUS.md).
- Architecture: [docs/architecture/README.md](docs/architecture/README.md).

## Repository map

| Path | Purpose |
|------|---------|
| `docs/spec/` | Product specification — source of truth for behavior |
| `docs/architecture/` | Architecture, project layout rules, decision records (ADR) |
| `ROADMAP.md`, `STATUS.md`, `tasks/` | Milestones, current state, and individual development tasks |
| `docs/engineering/` | Shared task format, development workflow, and AI orchestration policy |
| `.agents/skills/` | Canonical project skills, references, metadata, and licenses |
| `.claude/skills/`, `.claude/agents/` | Thin skill adapters and model/effort presets for Claude Code |
| `src/Shared/` | C# code shared by the Windows and Linux agents (rules, storage) |
| `src/Windows/` | Windows-only projects (App, Agent, IPC contracts, OS integrations) |
| [`src/Desktop/`](src/Desktop/README.md) | Tauri 2 desktop UI: React/TypeScript frontend and Rust core |
| [`src/Android/`](src/Android/README.md) | Android app: Kotlin, Jetpack Compose and Room |
| `tests/` | Tests, mirrored by platform |
| `scripts/` | Developer scripts, per platform |
| `AGENTS.md` | Working rules for AI agents |

## Build and test

| What you want to check | Where to start |
|------------------------|----------------|
| Shared C# rules and storage | From the root: `dotnet test FocusManager.Shared.slnf` on Windows. |
| Windows agent and WinUI | In an isolated Windows test environment: `dotnet test FocusManager.Windows.slnf` (unfiltered). This does not build the Tauri or Android app. |
| Tauri desktop UI | Follow the [Desktop build guide](src/Desktop/README.md) from `src/Desktop`. It separates frontend tests/build, Rust checks and the native Windows build. |
| Android app | Follow the [Android build guide](src/Android/README.md) from `src/Android` for the JDK/SDK requirements, Gradle build and unit tests. |

Passing source or unit checks is not a live tray, blocking or device check. The
[owner's manual QA checklist](docs/reviews/owner-manual-qa.md) lists deferred checks; an unchecked item is not a pass.

## Windows development launcher

[`Start-FocusManager.cmd`](Start-FocusManager.cmd) is the **legacy WinUI launcher**, not a Tauri launcher or a Windows service installer.
Use it only with synthetic data in the isolated Windows test VM or on a dedicated test machine, **not on the everyday host**.
It builds the Windows solution, requests elevation to stop existing `FocusManager.Agent` processes and start the agent, then opens WinUI.
The agent uses `%LOCALAPPDATA%\FocusManager\focusmanager.db` for local settings and allow-lists; it does not switch to a temporary database.
This launcher does not demonstrate standard-user operation or recovery for the [no-service design](docs/spec/decisions.md#s50-validate-the-no-service-direction).

## AI-assisted development

Read [AGENTS.md](AGENTS.md) before working in this repository. Claude Code and Gemini load the
same rules through `CLAUDE.md` and `GEMINI.md`. All project documentation is in English.

Use the shared [development workflow](docs/engineering/DEVELOPMENT_WORKFLOW.md),
[task format](docs/engineering/TASK_FORMAT.md), and
[orchestration policy](docs/engineering/AI_ORCHESTRATION.md). The project adopts these processes;
[ADR-0008](docs/architecture/decisions/0008-adopt-ai-development-infrastructure.md) records the
one-time migration from the previous planning layout. Legacy task `0001` maps to `T001`, and so on;
requirement IDs and ADR numbers remain unchanged.

The installed skills are `model-routing`, `session-teacher`, `security-best-practices`, and
`security-threat-model`. Their own triggers define when to use them. The Claude presets are
`sonnet-high`, `opus-medium`, `opus-high`, and `opus-max`; the orchestration policy owns model routing.
These repository files do not install clients, enable permissions, or configure accounts.

## License

MIT, see [LICENSE](LICENSE). Third-party skills in `.agents/skills/` keep their own licenses.
