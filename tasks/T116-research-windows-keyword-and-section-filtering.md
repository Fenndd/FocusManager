---
id: T116
title: Research Windows keyword and website section filtering
milestone: M8
status: partial
depends_on: ["T013", "T011"]
area: ["tasks/T116-research-windows-keyword-and-section-filtering.md", "docs/research/windows-content-filtering.md", "docs/architecture/decisions/**", "docs/spec/content.md"]
---

# T116 — Research Windows keyword and website section filtering

## Goal

Validate feasible Windows browser mechanisms for address/search-query keyword matching and URL-based website section blocking, and record the chosen approach, rule-update workflow, permissions, and bypass boundaries in a proposed ADR before implementation.

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-001`, `CNT-002`)
- [Owner decision L4](../docs/spec/decisions.md#l4-registration-consent-and-deferred-content-collection) (keyword scope limited to addresses and search queries; general visible-text analysis deferred)
- [Owner decision I4](../docs/spec/decisions.md#i4-browsers-on-windows-site-005-) and [K4](../docs/spec/decisions.md#k4-opera-mechanism-clarification-requested) (Windows browser support scope)
- [Owner decision J1](../docs/spec/decisions.md#j1-linux-development-hold) (Linux hold — Windows host research only)
- [T013](T013-support-major-browsers-on-windows.md), [T011](T011-research-opera-site-filtering.md)

## Scope

T121 planning update. Test OE E2–E7, including explicit private-mode choice, ordinary loss diagnostics and strict immediate restart with all navigation denied until recovery. Report feasibility and unsaved-work risk.

In scope:
1. Evaluate Windows mechanisms for `CNT-001` (keywords in URLs and search queries only) and `CNT-002` (website sections identified by address, such as `youtube.com/shorts`) across the supported Windows browser matrix established by `T013` and `T011` (Chromium-based browsers, Firefox, and Opera).
2. Compare browser enterprise/URL-pattern policies (`URLBlocklist` / Firefox `WebsiteFilter`) against browser-extension or local-filtering alternatives for: query-parameter matching, path/section matching, quick rule updates without full app releases, incognito/private-mode coverage, and K1 per-user session isolation.
3. Document tested browser versions, permissions/installation friction, known bypass vectors (URL encoding, alternate search engines, SPA client-side routing such as YouTube Shorts navigation, unsupported browsers), and honest capability limits in `docs/research/windows-content-filtering.md` and a proposed ADR.

Out of scope:
- Production implementation in `src/` (owned by `T066`).
- General visible on-screen or page-text keyword scanning (explicitly deferred by owner decision `L4`).
- Linux host prototypes or Linux browser validation (conserved under `J1` hold).
- Android mechanisms (owned by `T030` and `T069`).

## Acceptance Criteria

1. `docs/research/windows-content-filtering.md` records bounded Windows prototype observations with exact Windows and browser versions, tested URL/search-query keyword cases, tested website-section cases (including SPA navigation such as `youtube.com/shorts`), and bypass findings.
2. A proposed ADR under `docs/architecture/decisions/` compares candidate mechanisms, recommends the simplest viable approach for `CNT-001` and `CNT-002`, defines how quick section-rule updates work, and states any user-visible limitations or required permissions honestly.
3. No general visible-text scanning is proposed or prototyped (`L4`), and no Linux host checks are executed (`J1`).
4. Any product or permission trade-off requiring owner approval is recorded as an explicit `> ❓ Question:` in `docs/spec/content.md` and linked as a gate on `T066`.

## Checks

- Record actual prototype commands, Windows build, and exact browser versions tested in `docs/research/windows-content-filtering.md` (no automated prototype harness exists yet).
- Verify relative Markdown links across the research note, proposed ADR, `docs/spec/content.md`, and `T066`.
- Run `git diff --check` to confirm clean formatting and no unintended source changes.

## Open Questions

Update 2026-12-16: ADR-0015 is accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). The live browser observations of AC1 remain open as evidence, not as an ADR gate.

None

## Result

### Scoped Research — 2026-12-12

- **Execution tier/model**: Tier 2 (owner explicitly overrode model to Gemini 4 Hydrogen High via `inherit`).
- **Deliverables created**:
  - [`docs/research/windows-content-filtering.md`](../docs/research/windows-content-filtering.md): comparative research across Chrome, Edge, Brave, Vivaldi, Chromium, Firefox, and Opera (`CNT-001` keywords in URLs/search queries per `L4`; `CNT-002` URL-based website sections including SPA `history.pushState` navigation; `K1 Q15`/`Q16` session isolation; bypass vectors and `T066` test matrix).
  - [`docs/architecture/decisions/0015-windows-content-filtering.md`](../docs/architecture/decisions/0015-windows-content-filtering.md) (`Status: Proposed`): recommends retaining `HKCU` native policies (`URLBlocklist`/`URLAllowlist`, `WebsiteFilter`) for host-level `SITE-001`..`SITE-006` and adding a URL-only companion WebExtension / MV3 extension (no page-text scraping per `L4`) with Native Messaging / local IPC, data-driven quick section-rule updates cached offline (`L2`), `HKCU` force-install / incognito mitigation where supported, and fail-closed heartbeat handling for browsers without verified force-install (e.g., Opera).
- **Host browser & OS inspection (read-only; no browsers launched, no live `HKCU`/`HKLM` policy keys modified)**:
  - **OS**: `Microsoft Windows 11 Home` (`10.0.26300`, Build `26300`).
  - **Installed**: Google Chrome (`C:\Program Files\Google\Chrome\Application\chrome.exe`, `158.0.8127.110`), Microsoft Edge (`C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe`, `158.0.4370.61`), Opera GX (`C:\Users\nikit\AppData\Local\Programs\Opera GX\opera.exe`, `141.0.6089.72`, Chromium `158.0.8127.37` per `T011`; read-only `opera_browser.dll` ASCII check found `URLBlocklist`, `URLAllowlist`, `ExtensionInstallForcelist`, `ExtensionSettings`, and `IncognitoModeAvailability`).
  - **Not installed on host**: Brave, Vivaldi, Chromium, Mozilla Firefox, Opera One / Stable.
- **Checks**:
  - Host OS/browser inventory & `opera_browser.dll` string scan: **verified** (read-only PowerShell inspection).
  - Relative Markdown link check & `git diff --check`: **verified** (run after final edit; zero broken links or whitespace/diff errors).
  - Live browser-runtime checks (query-keyword matching, SPA `history.pushState` `youtube.com/shorts`, `ExtensionInstallForcelist`, `IncognitoModeAvailability`, Firefox `WebsiteFilter`/`ExtensionSettings`): **not verified** (documented from vendor specifications; no live registry writes or browser launches were executed under T116 safety constraints; Opera GX `URLBlocklist`/`URLAllowlist` path-allowlist & no-hot-reload behavior referenced from `T011`/`ADR-0011`).
  - `L4` / `J1` compliance: **verified** (no general visible-text scanning proposed or prototyped; no Linux checks performed).
- **Proposed coordination updates integrated (orchestrator)**:
  - Registered `ADR-0015` row (`Status: Proposed`) in `docs/architecture/decisions/README.md`.
  - Recorded `T116` status pointers and `> ❓ Question:` items in `docs/spec/content.md` (`CNT-001`, `CNT-002`) gating `T066`.

Supervisor disposition on 2026-12-14 under T120. Acceptance withheld. AC1 needs live browser observations for keywords, section navigation and bypasses in isolated Windows. Reconcile with T013.
