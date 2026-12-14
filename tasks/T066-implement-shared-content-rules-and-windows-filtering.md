---
id: T066
title: Implement shared keyword and section rules on Windows
milestone: M8
status: planned
depends_on: ["T116", "T021", "T018", "T022"]
area: ["tasks/T066-implement-shared-content-rules-and-windows-filtering.md", "src/Shared/FocusManager.Core/**", "src/Windows/FocusManager.Platform.Windows/**", "src/Windows/FocusManager.Agent/**", "src/Desktop/**", "contracts/**", "test-vectors/**", "tests/Shared/**", "tests/Windows/**"]
---

# T066 — Implement shared keyword and section rules on Windows

## Goal

Implement shared address/search-query keyword and URL-section matching rules with cross-platform test vectors, and deliver Windows enforcement, quick section-rule updates, and Desktop UI configuration using the mechanism accepted from `T116`.

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-001`, `CNT-002`)
- [Owner decision L4](../docs/spec/decisions.md#l4-registration-consent-and-deferred-content-collection) (addresses and search queries only; general visible-text scanning deferred)
- [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md) (shared matching rules require JSON test vectors in `test-vectors/`)
- [Architecture](../docs/architecture/README.md) (code placement and `src/Shared` OS-independence rules)
- [T116](T116-research-windows-keyword-and-section-filtering.md), [T021](T021-define-profile-data-model.md), [T018](T018-migrate-screens-and-remove-winui.md), [T022](T022-add-shared-test-vectors.md)

## Scope

T121 planning update. OE E2–E7 govern keyword and section matching, private access, and extension failure. Prove a strict restart denies navigation with an independent warning, including when the extension cannot display it. Publication is separate.

In scope:
1. Add shared domain models and matching logic in `src/Shared/FocusManager.Core` for profile keyword rules (URL path/host and search-query text only) and website section rules (address/path patterns such as `youtube.com/shorts`), with deterministic JSON examples in `test-vectors/` covering normalization, URL encoding, query extraction, and simultaneous-profile combination.
2. Extend UI-agent IPC contracts in `contracts/` and regenerate C#/TypeScript types (`node contracts/generate.mjs`) for keyword and section rule configuration and quick section-rule updates.
3. Implement the Windows enforcement mechanism accepted by `T116` in `src/Windows/FocusManager.Platform.Windows` and `src/Windows/FocusManager.Agent`, including quick rule-definition updates and cleanup on session stop/crash.
4. Add profile editing controls for keywords and website sections in `src/Desktop/` (Tauri UI).

Out of scope:
- General visible on-screen or page-text keyword analysis (deferred by `L4`).
- Android implementation (owned by `T069`) and Linux implementation (owned by `T071`, on `J1` hold).
- Blocked-app notification suppression and inbox (`CNT-003`, owned by `T067`).

## Acceptance Criteria

1. `test-vectors/` contains shared keyword (address/search-query) and website-section matching vectors, and `tests/Shared/` passes all vector cases with zero OS-API calls in `src/Shared/`.
2. During an active Windows session, pages and search queries matching configured profile keywords in the URL or query text are blocked across the browsers validated in `T116`, while non-matching pages remain accessible.
3. Configured website sections (for example, `youtube.com/shorts`) are blocked during an active session while the rest of the site remains usable, and updating section-rule definitions takes effect without bypassing active rules.
4. Stopping the session or exiting cleanly removes applied Windows content-filtering rules in the user's session without affecting other Windows sessions (`K1 Q15`/`Q16`).
5. `node contracts/generate.mjs --check` passes with no drift.

## Checks

- Run `node contracts/generate.mjs --check`.
- Run `dotnet test FocusManager.Shared.slnf` (shared keyword/section rule unit tests and `test-vectors/` verification).
- Run `dotnet test FocusManager.Windows.slnf` on Windows.
- Run the Desktop UI test/build command established by `T017`/`T018` (not yet created in the repository; verify exact command once `T017` lands).
- Manual Windows verification: test address/search-query keywords, URL-encoded bypass attempts, website section blocking (e.g., `youtube.com/shorts` vs normal YouTube video), rule updates, and session cleanup across supported browsers.

## Open Questions

Requires acceptance of the proposed ADR from `T116` before implementation begins.

## Result

Not started. Created by T035. No implementation or checks have been completed.
