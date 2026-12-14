---
id: T080
title: Verify Microsoft Store packaging and Windows service compatibility
milestone: M12
status: planned
depends_on: ["T041", "T078", "T079"]
area: ["packaging/windows/store/**", "docs/release/windows-store-packaging.md", "tasks/T080-*"]
---

# T080 — Verify Microsoft Store packaging and Windows service compatibility

## Goal

Reverify current Microsoft Store policies for packaging a free application with a privileged Windows service, prepare the Store packaging definition, and establish the actual minimum Windows version required for Store distribution (`K1 Q14`).

## Sources

[product.md](../docs/spec/product.md) (`GEN-003`, `GEN-004`, `GEN-006`), [platforms/windows.md](../docs/spec/platforms/windows.md) (`WIN-001`, `WIN-009`, `WIN-010`), [monetization.md](../docs/spec/monetization.md) (`PAY-004`), and [owner decisions](../docs/spec/decisions.md) (`A6`, `H2`, `K1 Q14`, `M1`). Builds on [T078](T078-define-os-browser-and-region-support-matrix.md) and [T079](T079-build-windows-service-installer-and-uninstall.md).

## Scope

In scope:
1. Reverify official Microsoft Store policies and technical requirements at execution time for distributing a Windows application that installs/uses a privileged Windows service (`WIN-001`, `WIN-010`), comparing MSIX packaged service capabilities against Microsoft Store unpackaged Win32 installer submission (`H2`, `GEN-006`).
2. Produce `docs/release/windows-store-packaging.md` documenting:
   - Selected compliant packaging format (MSIX vs unpackaged Store listing) and any Store policy constraints.
   - Verified minimum Windows version required by the chosen Store package (`K1 Q14`), with a clear recommendation on whether `WIN-009` stays 1809 for website installs and uses a higher minimum for Store (do not silently change `WIN-009` without owner sign-off).
   - Store listing prerequisites: worldwide-except-China region list (`GEN-003`), free ad-free product metadata (`M1`, `PAY-004`), and privacy policy URL dependency on `T015`.
3. Create the Store packaging manifest/configuration under `packaging/windows/store/` and verify local packaging/validation (e.g., Windows App Certification Kit / MSIX or installer validation) on Windows.

Out of scope: creating a Microsoft Partner Center developer account, paying registration fees, or submitting/publishing a package to Microsoft Store without explicit owner authorization; Store subscription/billing integration (cancelled by `M1`).

## Acceptance Criteria

1. `docs/release/windows-store-packaging.md` cites current official Microsoft Store documentation verified at execution time for privileged Windows services, MSIX vs unpackaged Win32 eligibility, and minimum Windows version impact (`K1 Q14`).
2. Store packaging configuration under `packaging/windows/store/` builds and passes local Windows package/certification checks (or documents concrete verified policy blockers if MSIX service restrictions require an unpackaged Store listing or owner decision).
3. `WIN-009` is not altered unilaterally; any minimum-version change recommendation is clearly isolated for owner approval.

## Checks

- Reverify official Microsoft Store and MSIX service documentation at execution time and record URLs and verification date in `docs/release/windows-store-packaging.md`.
- Local Store packaging / Windows App Certification Kit commands do not exist in the repository yet; run the applicable Windows SDK/WACK validation command on Windows and record exact results (`verified` / `not verified` / `failed`).
- Verify relative Markdown links and run `git diff --check`.

## Open Questions

- `K1 Q14`: Owner confirmation of the final Microsoft Store minimum Windows version (or selection of unpackaged Store listing) once local packaging evidence is recorded.
- `H2`: Explicit owner authorization is required before creating a Partner Center account or submitting to Microsoft Store.

## Result

Not started. Created by T041; no implementation or checks have been completed.
