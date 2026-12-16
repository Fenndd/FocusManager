---
id: T007
title: Migrate to .NET 10 LTS
milestone: M1
status: done
depends_on: ["T002"]
area: ["global.json", "Directory.Build.props", "tests/Directory.Build.props", "src/**/*.csproj", "tests/**/*.csproj", "scripts/windows/Start-FocusManager.ps1", "docs/architecture/README.md", "AGENTS.md"]
---

# T007 — Migrate to .NET 10 LTS

## Goal

Move the desktop code and development launch flow from .NET 8 to .NET 10 LTS without adding platform or language features.

## Sources

Legacy classification: type `chore`; platform `shared`; priority `high`.

Legacy ADR associations: ADR-0005.

[ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md).

The project uses .NET 8 (`global.json`: SDK 8.0.419). The original planning rationale records .NET 8 support ending on 2026-11-10 and no further security updates; because the agent runs as administrator, migration is urgent. Verify lifecycle and compatible package versions when implementing. T002 comes first to avoid updating Npgsql immediately before its removal.

## Scope

In scope:
1. Change `global.json` to SDK 10.0.x.
2. Update TFMs to `net10.0`, `net10.0-windows`, and `net10.0-windows10.0.19041.0` for App while it exists.
3. Update `Microsoft.Data.Sqlite`, `Microsoft.Extensions.*`, `System.Management`, test packages, and `Microsoft.WindowsAppSDK`.
4. Check Windows build/start through `Start-FocusManager.cmd`; update TFM paths in `scripts/windows/Start-FocusManager.ps1`.
5. Update `net8.0` mentions in `docs/architecture/README.md` and `AGENTS.md`.

Out of scope: adopting new language or platform features.

## Acceptance Criteria

1. `dotnet test FocusManager.Shared.slnf` and `dotnet test FocusManager.Windows.slnf` pass.
2. The launch script starts the Windows version, which blocks applications, folders, and sites as before.

## Checks

- Run `dotnet test FocusManager.Shared.slnf` and, on Windows, `dotnet test FocusManager.Windows.slnf`.
- Run `Start-FocusManager.cmd` on Windows and check application, folder, and site blocking.
- Inspect SDK/TFM settings, package versions, script paths, and documentation mentions.

## Open Questions

None

## Result

Migrated the Shared and Windows solutions from .NET 8 to .NET 10 LTS (Windows and Shared scope only; no Linux files were modified and no Linux validation was run, per the J1 owner hold).

Execution tier/model note: Tier 2 (working default; owner explicitly overrode subagent model to Gemini 4 Hydrogen High via `inherit`).

### Changes

- `global.json`: updated SDK version from `8.0.419` to `10.0.103` with `rollForward: "latestFeature"` (resolves to `10.0.201` on this machine).
- Target frameworks:
  - `net10.0`: `FocusManager.Core`, `FocusManager.Persistence.Sqlite`, `FocusManager.Contracts`, `FocusManager.Core.Tests`, `FocusManager.Persistence.Sqlite.Tests`.
  - `net10.0-windows`: `FocusManager.Platform.Windows`, `FocusManager.Agent`, `FocusManager.Platform.Windows.Tests`, `FocusManager.Agent.Tests`.
  - `net10.0-windows10.0.19041.0`: `FocusManager.App`.
- NuGet package updates:
  - `Microsoft.Data.Sqlite`: `8.0.34` -> `10.0.16` (`FocusManager.Persistence.Sqlite.csproj`).
  - `Microsoft.Extensions.Hosting` and `Microsoft.Extensions.Logging.Console`: `8.0.0` -> `10.0.16` (`FocusManager.Agent.csproj`).
  - `System.Management`: `8.0.0` -> `10.0.16` (`FocusManager.Platform.Windows.csproj`).
  - `Microsoft.WindowsAppSDK`: `1.5.240802000` -> `1.8.260921001` (`FocusManager.App.csproj`).
  - Shared test packages (`tests/Directory.Build.props`): `coverlet.collector` `6.0.2` -> `8.0.1`, `Microsoft.NET.Test.Sdk` `17.10.0` -> `18.13.0`, `xunit` `2.9.0` -> `2.9.3`, `xunit.runner.visualstudio` `2.8.2` -> `3.1.5`.
- Scripts and documentation:
  - `scripts/windows/Start-FocusManager.ps1`: updated output probe paths from `net8.0-windows` / `net8.0-windows10.0.19041.0` to `net10.0-windows` / `net10.0-windows10.0.19041.0`.
  - `docs/architecture/README.md`: updated shared target framework mentions from `net8.0` to `net10.0`.
  - `AGENTS.md`: checked; no `net8.0` mentions present.

### Checks

- `dotnet --version`: **verified** (`10.0.201`).
- `dotnet test FocusManager.Shared.slnf --nologo`: **verified** — `FocusManager.Core.Tests`: 446 passed, 0 failed, 0 skipped; `FocusManager.Persistence.Sqlite.Tests`: 36 passed, 0 failed, 0 skipped (482 total passed). Note: transient `MSB3026` file-copy retry warning occurred once on `FocusManager.Core.dll` during initial build before succeeding.
- `dotnet test FocusManager.Windows.slnf --nologo`: **verified** — `FocusManager.Core.Tests`: 446 passed; `FocusManager.Persistence.Sqlite.Tests`: 36 passed; `FocusManager.Platform.Windows.Tests`: 126 passed; `FocusManager.Agent.Tests`: 68 passed (676 total passed, 0 failed, 0 skipped). Note: transient NuGet cache file lock messages occurred on parallel package downloads for `FocusManager.App`, which succeeded on retry.
- `MSBuild.exe src\Windows\FocusManager.App\FocusManager.App.csproj /restore /p:Configuration=Debug /p:Platform=x64 /m /nologo /v:minimal`: **verified** (exit code 0; produced `src\Windows\FocusManager.App\bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\FocusManager.App.exe`).
- `MSBuild.exe FocusManager.Windows.slnf /t:Build /p:Configuration=Debug /v:minimal /nologo`: **verified** (exit code 0; produced `src\Windows\FocusManager.Agent\bin\Debug\net10.0-windows\FocusManager.Agent.exe` and `src\Windows\FocusManager.App\bin\Debug\net10.0-windows10.0.19041.0\win-x64\FocusManager.App.exe` matching `scripts/windows/Start-FocusManager.ps1` paths).
- Interactive `Start-FocusManager.cmd` live blocking verification (AC 2), disposable VM `T055-VM` (snapshot `t013-owner-ready`, revision 4e67755, source manifest identical to git; 2026-12-16): **verified for applications and folders**. The launcher built the .NET 10 outputs (`net10.0`, `net10.0-windows`, `net10.0-windows10.0.19041.0\win-x64`), started the elevated agent and the UI and exited 0; the agent ran on the .NET 10 runtime (`runtimeconfig` `net10.0`, no .NET 8 runtime in the guest) and closed non-allow-listed applications and folders while leaving allowed ones alone, with controls showing no blocking while the session is OFF. Evidence: [live-session-2026-12-16.md](../docs/reviews/evidence/T007/live-session-2026-12-16.md) (shared steps in the [T003 evidence](../docs/reviews/evidence/T003/live-session-2026-12-16.md)). Website blocking was accepted by the owner on 2026-12-16 (T013, decisions Q5) and was not retested, so the sites part of AC 2 rests on that acceptance.
- Linux build/validation: **not run**; moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1).

Supervisor disposition on 2026-12-14 under T120. Acceptance withheld. AC2 needed live launcher and application, folder and website blocking checks in isolated Windows; the live VM check of 2026-12-16 (above) covered the launcher, applications and folders, and websites rest on the owner's acceptance of 2026-12-16 (T013, Q5). Acceptance is left to the supervisor.

Orchestrator (L2-1219, 2026-12-16): evidence inspected (text scanned for the guest credential, guest and host user names with no hits; screenshots show guest screens and synthetic `FMT003` data only). Status `review`; L1 accepts under the owner's delegation (T148). Independent batch review on 2026-12-16 (Codex gpt-6.1-sol high, fresh chat, review-checkpoint `fm1219-t003t007`, revision a9e472e): **no findings** for T007. The launcher, application and folder observations are supported. Sites rest on the owner's acceptance (Q5). Worker: claude-sonnet-5-5 high (requested; effort not independently verified).

Accepted on 2026-12-16 under the owner's delegation ([T148](T148-record-second-delegated-acceptance.md)): AC1 and AC2 are verified (application and folder blocking live on the isolated VM; Windows website blocking rests on the owner's acceptance after T013, [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)), and the independent review found nothing.
