---
id: T131
title: Implement Windows installed-app discovery and essential exception resolution
milestone: M5
status: done
depends_on: []
area: ["src/Windows/FocusManager.Platform.Windows/Apps/**", "tests/Windows/FocusManager.Platform.Windows.Tests/Apps/**", "tasks/T131-implement-windows-app-discovery-and-exception-resolver.md"]
---

# T131 — Implement Windows installed-app discovery and essential exception resolution

## Goal

Provide read-only Windows adapters that list installed applications for the desktop picker and resolve the L6 Default Exceptions and Protected System Components to actual installed identities, without granting any directory-wide permission.

## Sources

- [APP-002](../docs/spec/apps.md#app-002-matching-the-full-identifier), [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [WIN-003](../docs/spec/platforms/windows.md#win-003-ignored-processes-and-session-boundaries)
- Owner decisions [K1 Q12](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [I2](../docs/spec/decisions.md#i2-the-c-root-is-always-allowed-fld-004-)
- [Windows critical system services](https://learn.microsoft.com/en-us/windows/win32/rstmgr/critical-system-services) (reference cited by APP-007), [architecture code placement](../docs/architecture/README.md#where-to-put-new-code)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). No dependency is pending: the adapters are read-only and consumed later by T133 and T135.

In scope:
1. Installed-application discovery for the current Windows user: display name, full executable path and source, from Start menu shortcuts resolved to existing `.exe` targets and from installed packaged applications. Packaged entries carry their package identity and are flagged as packaged; nonexistent targets and duplicates by normalized full path are removed (APP-006).
2. An L6 Default Exceptions resolver for File Explorer, Clock and Calculator: each resolved entry has a stable entry key, function/reason, display name, current full executable path and, for packaged apps, package identity. A missing utility is omitted and never installed. No other application and no directory is granted.
3. A Protected System Components inventory with a reason per entry: critical OS processes, shell and input components resolved to full paths in the Windows system directory or to package identity, and a placeholder entry for FocusManager's own components whose verification stays with T048 (K1 Q12). Include the FLD-004 `C:\` root as a visible non-app default.
4. Unit tests with fake shortcut, package and file-system sources, plus a read-only integration test on the Windows host.

Out of scope: storing overrides (T130), using the results in enforcement or removing the current broad exemptions (T133), IPC (T135), UI (T137), verification of FocusManager components (T048), how user-picked packaged entries survive package updates (T032 Q2), Linux (J1).

## Acceptance Criteria

1. Discovery tests show deduplication by normalized full path, removal of nonexistent targets, packaged entries flagged with identity, and no entry whose identity is only a directory.
2. Resolver tests return exactly the installed subset of Explorer, Clock and Calculator with stable keys; an absent Clock or Calculator is omitted; no entry grants `Windows` or `Program Files\WindowsApps` as a directory.
3. The Protected System Components inventory lists every entry with its reason and full path or package identity, and the `C:\` root appears as a non-app default.
4. On the Windows host the integration test resolves Explorer and reports the actual Clock and Calculator state; the Windows version is recorded in Result.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows.
- `git diff --check`; inspect that `src/Shared` gains no reference to the new code.

## Open Questions

None. T032 Q2 affects only how T137 stores user-picked packaged applications.

## Result

Verdict: implemented and checked on the Windows host; `review`. Acceptance criteria 1–4 are verified by unit tests (1–3) and the read-only host integration test (4). No open criterion remains. Accepted on 2026-12-16 (see the end of this Result).

Host (integration test run, 2026-12-15): Microsoft Windows NT 10.0.26300.0 (Windows 11, build 26300), 64-bit process.
- File Explorer: present, `C:\WINDOWS\explorer.exe` (not packaged).
- Clock: present, packaged `Microsoft.WindowsAlarms` 11.2610.8.0, executable `Time.exe` in its package folder.
- Calculator: present, packaged `Microsoft.WindowsCalculator` 11.2607.0.0, executable `CalculatorApp.exe` in its package folder.
- Discovery: 226 applications (101 packaged), 0 warnings. Protected inventory: 13 entries, 0 unresolved (ShellExperienceHost, StartMenuExperienceHost and MicrosoftWindows.Client.CBS are present).

Changed (all new, no csproj change, no NuGet):
- `src/Windows/FocusManager.Platform.Windows/Apps/`: `WindowsAppModels.cs` (records), `IWindowsAppSources.cs` (seams), `WindowsHostEnvironment.cs` (real locations, read-only file probes), `ShellLinkNative.cs` (IPersistFile + IShellLinkW COM, read-only), `StartMenuShortcutReader.cs`, `PowerShellPackageSource.cs` (built-in `Get-AppxPackage`, JSON), `AppxManifestReader.cs`, `InstalledApplicationDiscovery.cs`, `DefaultExceptionResolver.cs`, `ProtectedSystemComponentInventory.cs`.
- `tests/Windows/FocusManager.Platform.Windows.Tests/Apps/`: `FakeWindowsHost.cs`, `InstalledApplicationDiscoveryTests.cs`, `DefaultExceptionResolverTests.cs`, `ProtectedSystemComponentInventoryTests.cs`, `AppxManifestReaderTests.cs`, `PowerShellPackageSourceParseTests.cs`, `WindowsAppHostIntegrationTests.cs`.

Judgment calls for review:
1. Packaged listing uses Windows PowerShell `Get-AppxPackage`, not the WinRT `PackageManager`. The WinRT projection does not compile on the `net10.0-windows` TFM of Platform.Windows (probe: CS0246). Changing the TFM was outside this task's ownership, so it was not done. The cost is one `powershell.exe` process per discovery, with a 60 s timeout.
2. Clock and Calculator are matched by package name (`Microsoft.WindowsAlarms`, `Microsoft.WindowsCalculator`), accepted only when Microsoft-published. Nothing is installed or assumed present; a missing one is reported as absent. Vendor-name matching is a choice the owner should confirm against L6.
3. The primary executable is the first declared `Application` with `Executable` (`Time.exe`). The `ClockWidgets.exe` helper is secondary and is not chosen. An earlier "prefer full-trust" rule picked that helper and was corrected by the host probe.
4. Publisher check requires the exact publisher DN (`CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US` for Store apps, `CN=Microsoft Windows, O=Microsoft Corporation, L=Redmond, S=Washington, C=US` for shell and CBS packages) and the matching publisher ID suffix of the family name (`8wekyb3d8bbwe` or `cw5n1h2txyewy`). Prefix matches are rejected (review round 1, finding 2).
5. `explorer.exe` appears twice on purpose: as the File Explorer default (resolver) and as the desktop shell (protected inventory). The T032 Q4 behavior is not decided here.
6. The Text Input Host is protected by package identity only (`MicrosoftWindows.Client.CBS`); its executable location was not verified.

Open items (not blocking this task's criteria):
- Packaged identity survival across updates (T032 Q2) is not decided. `PackageIdentity` records the family name and full name, and nothing persists them. The resolver keys are function-based (`file-explorer`, `clock`, `calculator`).
- Packaged `DisplayName` falls back to the package name when the manifest uses `ms-resource:` (for example `Microsoft.WindowsAlarms`). T137 should supply localized names.
- Only `.lnk` shortcuts and packages with a declared executable are discovered. Packaged apps reachable only through the Apps folder without an executable are not listed.
- Discovery lists the current user's packages. A process running as another account (for example a SYSTEM service) sees different packages; callers must run in the user session.
- The critical-process list is a curated subset of the Microsoft critical-services reference. Its completeness is not verified; T048 owns FocusManager's own components.

Checks:
- `dotnet build` of Platform.Windows (errors only): ok.
- `dotnet test tests/Windows/FocusManager.Platform.Windows.Tests ... --filter FullyQualifiedName~Apps`: 29 passed (includes the host integration test). Log: `.agent-local/t131/test-apps-3.log` (git-ignored).
- `dotnet test FocusManager.Windows.slnf`: exit 0. Core 541, Platform.Windows 190, Persistence.Sqlite 104, Agent 73, all passed. Log: `.agent-local/t131/full.log` (git-ignored).
- `git diff --check` on the two Apps paths: clean.
- `src/Shared` and `tests/Shared`: no reference to the new code. The only name matches are pre-existing Core members (`EssentialExceptions.ProtectedSystemComponents`, `ProfilePlatform.Windows`).
- Execution settings: requested claude-haiku-5-5 / high; the session model is Haiku 5.5. Effort was not independently verified.
- Not run: GitHub Actions CI (no push), Linux (out of scope, J1 hold).

Review round 1: independent antigravity Gemini 4 Neon reviewer; 4 findings, all confirmed by the orchestrator and fixed in the follow-up commit "T131 Fix review findings".
1. (Medium) Child PowerShell output was decoded with the default code page. `StandardOutputEncoding` and `StandardErrorEncoding` are now UTF-8 without BOM, the child console uses the same encoding, and a leading U+FEFF is tolerated. Negative check: with the encoding lines removed, the Cyrillic round-trip test fails with mojibake; with the fix it passes.
2. (Medium) Publisher matching was a prefix match. It is now exact DN plus family-name publisher ID (see judgment 4). Spoof tests cover the resolver and the inventory.
3. (Medium) A single unreadable shortcut (access denied, missing file, COM error) aborted all Start menu discovery. The reader now skips it with one warning, and a folder deleted mid-scan is skipped with a warning. Other exception types still propagate. Tests use a fake file system.
4. (Low) Manifest XML now uses `XmlReader` with DTD prohibited and no resolver, so a DOCTYPE is rejected. Executables are accepted only when their normalized path stays inside the package folder. Tests cover escapes, rooted paths and a DOCTYPE.

Checks after review fixes:
- Apps filter: 62 passed. Log `.agent-local/t131/test-apps-4.log`.
- Negative check for finding 1: encoding lines removed, then `Cyrillic_output_round_trips...` fails with mojibake; restored. Log `.agent-local/t131/neg-encoding.log`.
- `dotnet test FocusManager.Windows.slnf`: exit 0. Core 635, Platform.Windows 218, Persistence.Sqlite 104, Agent 73, all passed. Core's count includes tests from another agent's concurrent work in this checkout. Log `.agent-local/t131/full-2.log`.
- `git diff --check` on the Apps paths: clean.
- Host integration (2026-12-15, same host state): Windows NT 10.0.26300.0; File Explorer `C:\WINDOWS\explorer.exe`; Clock `Microsoft.WindowsAlarms` 11.2610.8.0 via `Time.exe`; Calculator `Microsoft.WindowsCalculator` 11.2607.0.0 via `CalculatorApp.exe`; discovery 226 apps, 0 warnings; protected inventory 13 entries, 0 unresolved.
- Status remains `review`.

Confirmation review (2026-12-15): the same independent reviewer re-checked 2c984c3 with no findings; Apps tests (Platform.Windows 62) passed.

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed). This does not approve proposed ADRs, downstream features or deferred checks. Matching Clock and Calculator to the Microsoft-published packages is a technical resolution of the L6 default set, which the agent selected under the owner's delegation, and prevents a look-alike package from receiving the default exception; any other clock or calculator can be added as an ordinary allowed application. T032 Q2 and Q4 stay owner questions for T137 and T133.
