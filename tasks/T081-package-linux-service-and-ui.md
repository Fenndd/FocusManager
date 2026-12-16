---
id: T081
title: Package Linux service and desktop UI for approved distributions
milestone: M12
status: blocked
depends_on: ["T041", "T020", "T042", "T043"]
area: ["packaging/linux/**", "tasks/T081-*"]
---

# T081 — Package Linux service and desktop UI for approved distributions

## Goal

Build and verify owner-approved Linux packages for the FocusManager systemd agent service and Tauri desktop UI once Linux development is explicitly resumed by the owner.

## Sources

[product.md](../docs/spec/product.md) (`GEN-003`, `GEN-004`, `GEN-006`), [platforms/linux.md](../docs/spec/platforms/linux.md) (`LNX-001`, `LNX-002`, `LNX-003`), and [owner decisions](../docs/spec/decisions.md) (`H2`, `J1`, `M1`). Upstream prerequisites: [T020](T020-bootstrap-linux-agent.md), [T042](T042-implement-linux-enforcement.md), and [T043](T043-research-linux-folders-notifications-packaging.md).

## Scope

> **Owner Hold (`J1`, 2026-11-18):** Linux development, packaging, environment setup, and Linux-host validation are on explicit owner hold. Keep this task `blocked` and do not start it until the owner explicitly resumes Linux work and approves `LNX-001` target distributions and package formats from `T043`.

In scope (only after `J1` hold is lifted):
1. Create Linux packaging definitions under `packaging/linux/` for the owner-approved formats (candidates in `LNX-001`: `.deb`, `.rpm`, Flatpak, AppImage, per `T043` decision).
2. Package the root systemd agent service (`LNX-002`), user-scoped IPC socket permissions, Tauri desktop UI, and install/upgrade/uninstall scripts that preserve user SQLite data on upgrade and clean up active restrictions on uninstall.
3. Verify install, upgrade, service startup, and clean uninstall on the owner-approved Linux distribution and desktop-environment matrix (`LNX-001`) and produce SHA-256 checksums for `T015` website downloads.

Out of scope: resuming Linux work before explicit owner authorization (`J1`); deciding target distributions/formats without owner confirmation; publishing packages to external repositories/stores without authorization.

## Acceptance Criteria

1. Owner has explicitly lifted the `J1` Linux hold and approved target distributions, desktop environments, and package formats (`LNX-001`).
2. Packaging definitions under `packaging/linux/` build cleanly for every owner-approved format and install the systemd service (`LNX-002`) and Tauri UI without violating `LNX-003` system-process boundaries.
3. Clean install, in-place upgrade (preserving local SQLite data), and uninstall (cleaning up applied browser/system restrictions) are verified on the approved Linux test hosts.

## Checks

- **Blocked by J1 hold:** Linux packaging commands and Linux test hosts are intentionally unavailable while `J1` is active; do not claim Linux checks passed or run Linux packaging prototypes during the hold.
- Once resumed: run the packaging build scripts created under `packaging/linux/`, `dotnet test FocusManager.Shared.slnf`, and manual install/upgrade/uninstall checks on each approved Linux distribution.

## Open Questions

- `J1`: Requires explicit owner instruction to resume Linux development.
- `LNX-001` / `H2`: Requires owner confirmation of supported Linux distributions, desktop environments, and package formats (`deb`/`rpm`, Flatpak, AppImage) based on `T043`.

## Result

Blocked by the owner's Linux hold J1 (2026-12-16, decisions Q5): Linux work is held until the owner resumes it.

Not started. Created by T041 and held as `blocked` under owner decision J1 (Linux development hold); no implementation or checks have been completed.
