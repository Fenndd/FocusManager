---
id: T079
title: Build Windows service installer, upgrade, and uninstall flow
milestone: M12
status: planned
depends_on: ["T041", "T016", "T018", "T058"]
area: ["packaging/windows/installer/**", "scripts/windows/**", "tasks/T079-*"]
---

# T079 — Build Windows service installer, upgrade, and uninstall flow

## Goal

Implement and verify the Windows website-channel installer, in-place upgrade, and permitted uninstall lifecycle for the FocusManager Windows service and Tauri UI, preserving user SQLite data across updates and cleaning up all applied restrictions on uninstall.

## Sources

[product.md](../docs/spec/product.md) (`GEN-006`, `GEN-007`), [platforms/windows.md](../docs/spec/platforms/windows.md) (`WIN-001`, `WIN-006`, `WIN-007`, `WIN-008`, `WIN-009`, `WIN-010`), and [owner decisions](../docs/spec/decisions.md) (`H2`, `K1 Q1`, `K1 Q4`, `K1 Q7`, `K1 Q11`, `K1 Q12`, `K1 Q13`, `K1 Q14`, `K1 Q16`, `M1`). Builds on [T016](T016-run-agent-as-windows-service.md), [T018](T018-migrate-screens-and-remove-winui.md), and [T058](T058-reconcile-service-design-with-owner-decisions.md).

## Scope

In scope:
1. Define and build the Windows website-channel installer package under `packaging/windows/installer/` bundling the Windows service, session helper (per accepted `T058`/`T016` design), and Tauri desktop UI (`T018`), with reproducible build scripts under `scripts/windows/`.
2. Configure service installation/registration (`WIN-010`) so installing or starting the service alone does not activate blocking (`K1 Q1`), while enabling default OS-login UI startup with a user toggle to disable it (`WIN-007`, `K1 Q7`) and verified installed-component identity for own-component exemption (`K1 Q12`).
3. Implement in-place upgrade preserving and migrating per-user SQLite data (`WIN-006`, `K1 Q11`) without data loss.
4. Implement permitted uninstall with an explicit user choice to retain settings versus full removal (`K1 Q13`; no implicit retention default unless approved by the owner), ensuring all applied FocusManager restrictions/policies are cleaned up even when settings are retained (`K1 Q13`, `K1 Q16`).
5. Document website-channel code-signing prerequisites (SmartScreen/EV or OV certificate per `H2`) and generate SHA-256 checksum metadata for handoff to the product website (`T015`).

Out of scope: purchasing a code-signing certificate or signing with production credentials without explicit owner authorization; Microsoft Store packaging (`T080`); publishing installer binaries to the website (`T015`); modifying `Start-FocusManager.cmd` (`WIN-008`) as a substitute for a real installer.

## Acceptance Criteria

1. Running the documented Windows packaging script builds an unsigned (or locally test-signed) installer artifact and SHA-256 manifest from the current Windows service and Tauri UI outputs.
2. Clean install on a Windows test machine/VM registers the FocusManager service without activating blocking, launches the Tauri UI in the user session, and configures OS-login startup as specified.
3. In-place upgrade from a prior build preserves existing per-user SQLite profiles/settings and leaves the service and UI operational.
4. Permitted uninstall presents the explicit retain-settings vs full-removal choice (`K1 Q13`), removes all applied FocusManager browser/app/folder restrictions in both paths, and removes binaries/service registration cleanly.
5. Code-signing inputs, SmartScreen expectations, and website artifact handoff notes for `T015` are documented without committing certificates or secrets.

## Checks

- Packaging build command does not exist yet; create and run the Windows packaging script under `scripts/windows/` and record exact command and output.
- Run `dotnet test FocusManager.Windows.slnf` on Windows to verify service/core tests remain green.
- Manual Windows VM/host checks: clean install, service idle state check, active-session restriction check, in-place upgrade with persisted SQLite data verification, and both uninstall paths (retain settings vs full removal) verifying restriction cleanup.
- Inspect `git diff --check` and confirm no signing certificates or credentials are committed.

## Open Questions

- `H2`: Owner decision/authorization is required before purchasing a Windows code-signing certificate or publishing signed binaries on the website.
- `K1 Q13`: Confirm whether the uninstall dialog should require an explicit unselected choice or pre-select one option (current decision records no implicit default).

## Result

Not started. Created by T041; no implementation or checks have been completed.
