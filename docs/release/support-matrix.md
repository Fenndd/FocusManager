# Proposed Release Support Matrix (For Owner Confirmation)

- **Owning task:** [T078](../../tasks/T078-define-os-browser-and-region-support-matrix.md) (`M12`, builds on [T041](../../tasks/T041-plan-release-and-platform-parity.md))
- **Prepared:** 2026-12-12; reconciled with recorded owner decisions on 2026-12-18.
- **Status:** Release planning only. [P4](../spec/decisions.md#p4-deferred-release-decisions) defers public-release choices until the owner reopens them. A product target or an accepted design is not a verified release configuration.

> **Authority boundary:** Use the recorded targets and accepted ADRs below when collecting evidence. Channel packaging, supported browser versions and public claims still require validation. This matrix does not authorize submission, implementation of the conditional service design, or work on [Linux (J1)](../spec/decisions.md#j1-linux-development-hold).

---

## 1. Proposed OS & Platform Candidates

| Platform | Recorded Spec / Decision Status | Proposed Release Candidate | Architecture & Validation Evidence | Open Owner Questions / Gates | Owning Sources |
| --- | --- | --- | --- | --- | --- |
| **Windows** | Primary, active (`B1`, `B2`) | **Windows 10 22H2 (build 19045) and Windows 11, x64.** The 1809/17763 floor in the original proposal is historical. | C#/.NET agent and Tauri desktop UI. **Validate without a service first**; an administrator may end FocusManager in Task Manager. No standard-user deployment, recovery or installer is certified by that choice. | Verify standard-user lifecycle, cleanup/recovery and the build-19045 checks. [T080](../../tasks/T080-verify-microsoft-store-windows-packaging.md) must supply evidence for a Store-specific floor or package format. | [WIN-009/010](../spec/platforms/windows.md#win-009-minimum-version), [Q1](../spec/decisions.md#q1-limits-and-triggers), [R1](../spec/decisions.md#r1-adr-0009-windows-service-and-user-session-boundary), [S50](../spec/decisions.md#s50-validate-the-no-service-direction) |
| **Android** | Primary, active (`B1`) | **Candidate:** **Android 8.0 (API 26)** minimum (`AND-006`; `minSdk 26`, `targetSdk 36` in [build.gradle.kts](../../src/Android/app/build.gradle.kts)). Alternative higher cutoffs remain owner-selectable if real-device testing exposes API 26–28 blockers. | Single Kotlin + Jetpack Compose + Room module (`AND-001`). [T008](../../tasks/T008-research-android-enforcement-and-ui.md) recorded mechanism-specific prototype observations on API 26, 29 and 36; [T044](../../tasks/T044-research-android-site-filtering.md) recorded separate browser prototype observations. Neither verifies the current app or a release. In the later bounded app-blocking check, [T142](../../tasks/T142-adopt-profile-composition-in-android-app-enforcement.md) records API 36 as not verified. | [ADR-0010](../architecture/decisions/0010-android-app-blocking-mechanisms.md) and [ADR-0012](../architecture/decisions/0012-android-website-filtering.md) are accepted within [R2](../spec/decisions.md#r2-android-adrs). Remaining checks: `K2` physical devices/OEMs, Android 17 (API 37) Advanced Protection, and Google Play Console review ([T082](../../tasks/T082-prepare-android-signed-builds-and-play-release.md)). | [product.md](../spec/product.md) (`GEN-001`, `GEN-004`), [android.md](../spec/platforms/android.md) (`AND-001`, `AND-006`), [decisions.md](../spec/decisions.md) (`B1`, `B6`, `C1`, `K2`) |
| **Linux** | Primary target — **ON `J1` OWNER HOLD** | **Conserved / Deferred:** No release cutoff selected. Preserved draft proposal (`LNX-001`): Ubuntu LTS, Fedora, Debian; GNOME/KDE; X11/Wayland. | C#/.NET shared agent + Tauri 2 UI ([ADR-0007](../architecture/decisions/0007-desktop-agent-and-tauri-ui.md)). | **Halted under `J1` (2026-11-18).** Existing spec/research preserved without claiming Linux support or running Linux host checks; packaging ([T081](../../tasks/T081-package-linux-service-and-ui.md)) and format choice (`deb`/`rpm`, Flatpak, AppImage via [T043](../../tasks/T043-research-linux-folders-notifications-packaging.md)) stay deferred until owner lifts `J1`. | [product.md](../spec/product.md) (`GEN-001`, `GEN-004`), [linux.md](../spec/platforms/linux.md) (`LNX-001`), [decisions.md](../spec/decisions.md) (`B1`, `B5`, `J1`) |
| **iOS** | **Deferred** (`GEN-001`, `B1`, `B4`) | **Deferred:** Preserved target **iOS 16+** (`IOS-002`, Screen Time API individual mode). | Swift + SwiftUI (`C2`), feasible Screen Time subset only (`B5`). | Deferred until primary platforms are finalized; no Mac, Apple Developer account ($99/yr), or Family Controls entitlement exists (`B4`, `IOS-001`). | [product.md](../spec/product.md) (`GEN-001`), [ios.md](../spec/platforms/ios.md) (`IOS-001`, `IOS-002`), [decisions.md](../spec/decisions.md) (`B1`, `B4`, `B5`, `B6`, `C2`) |
| **macOS** | **Not planned** (`GEN-001`, `B3`) | **Excluded per historical `B3`** unless owner reopens. | N/A | None unless owner revisits `B3`. | [product.md](../spec/product.md) (`GEN-001`), [decisions.md](../spec/decisions.md) (`B3`) |

> ❓ **When public release is reopened:** What minimum and format can the Store package actually support on top of `WIN-009` (`K1 Q14`, `T080`)? Does physical-device evidence support the Android API 26 target (`AND-006`, `K2`)? Linux (`J1`), iOS (deferred) and macOS (not planned) retain their recorded status.

---

## 2. Proposed Browser Support Candidates (`SITE-005`, `SITE-006`, `I4`)

Existing specification (`SITE-005` / `I4`) proposes supporting the most used browsers per StatCounter (October 2026 baseline, re-checked before major releases) and blocking unverified/unsupported browsers as applications during site-restricted sessions (`SITE-006`, `E5`). All entries below remain **proposed release candidates** pending live verification; ADR acceptance is not evidence that a specific browser/version works.

### 2.1 Windows Desktop Browsers (`WIN-005`, `T013`, `T011`, accepted `ADR-0011`)

| Candidate Group / Browser | Executable(s) | Technical Mechanism Observed / Implemented | Current State | Remaining Verification & Owner Gates |
| --- | --- | --- | --- | --- |
| **Chromium policy group** (`T013`):<br>- Google Chrome<br>- Microsoft Edge<br>- Brave<br>- Vivaldi<br>- Chromium | `chrome.exe`<br>`msedge.exe`<br>`brave.exe`<br>`vivaldi.exe`<br>`chromium.exe` | Native Chromium `URLBlocklist` / `URLAllowlist` via `HKCU`:<br>- `Software\Policies\Google\Chrome`<br>- `Software\Policies\Microsoft\Edge`<br>- `Software\Policies\BraveSoftware\Brave`<br>- `Software\Policies\Vivaldi`<br>- `Software\Policies\Chromium` | Implemented in [BrowserPolicyCatalog.cs](../../src/Windows/FocusManager.Platform.Windows/BrowserPolicyCatalog.cs) & `WindowsBrowserPolicyRegistry` (`678` isolated Windows tests on .NET 10, including defect evidence), pending live verification in [T013](../../tasks/T013-support-major-browsers-on-windows.md). | [N1](../spec/decisions.md#n1-temporary-replacement-and-restoration) requires backup and restoration. Verify before release. Validate the same-account warning selected under `G-ISO-1` option A and the live multi-browser behavior. |
| **Firefox policy group** (`T013`):<br>- Mozilla Firefox | `firefox.exe` | Firefox Enterprise `WebsiteFilter` (`Block\1 = "<all_urls>"`, `Exceptions\1..N`) via `HKCU\Software\Policies\Mozilla\Firefox` | Implemented in `FirefoxPolicyRegistry` (`T013`), tested against isolated test keys; pending live verification in `T013`. | [N1](../spec/decisions.md#n1-temporary-replacement-and-restoration) requires backup and restoration. Verify before release. Live Firefox desktop check pending ([T013](../../tasks/T013-support-major-browsers-on-windows.md)). |
| **Opera including GX** | `opera.exe` and family launchers | Native policies, GX prototype in T011 | Primary Windows family under E1, integration pending | T086 tests one representative. No separate standard Opera gate. |
| **Candidate unsupported Windows browsers** (`SITE-006`, `T013`) | Currently cataloged in `BrowserPolicyCatalog.UnsupportedBrowsers`: `iexplore.exe`, `waterfox.exe`, `librewolf.exe`, `floorp.exe`, `palemoon.exe`, `basilisk.exe`, `seamonkey.exe`, `tor.exe`, `thorium.exe`, `arc.exe`, `zen.exe`, `duckduckgo.exe`, `maxthon.exe`, `ucbrowser.exe`, `iron.exe`, `slimjet.exe`, `epic.exe`, `falkon.exe`, `midori.exe`, and `browser.exe` in `yandex`/`yandexbrowser` directories | Blocked entirely as applications during site-restricted sessions (`AppEnforcer` / `SessionController`, `SITE-006`). | Unit/integration tested in [T013](../../tasks/T013-support-major-browsers-on-windows.md). | **Live desktop launch check pending.** Final browser exclusion list remains subject to pre-release StatCounter review (`SITE-005`) and owner confirmation. |

> **Windows session isolation (`K1 Q15`, `WIN-005`):** Machine-wide policies must not restrict other sessions. [R1](../spec/decisions.md#r1-adr-0009-windows-service-and-user-session-boundary) selected `G-ISO-1` option A: per-user browser policies, with detection and an explicit warning when two sessions share one account. A per-SID registry key does **not** isolate those sessions. Detection, warning and restoration remain verification work, not an open choice between policy and proxy designs.

### 2.2 Android Browsers (`AND-005`, `SITE-005`, `SITE-006`, `E4`, `T044`, accepted `ADR-0012`)

[R2](../spec/decisions.md#r2-android-adrs) accepts ADR-0012 for consented address-bar filtering only (OD D3/D4). The VPN approach was withdrawn; there is no VPN implementation or method selector to release. Prototype observations below do not establish production filtering.

| Candidate browser | Package | Address-bar evidence |
| --- | --- | --- |
| **Google Chrome** | `com.android.chrome` | **Prototype-verified** on Chrome `133.0.6943.137` (`API 36` emulator, `T044`): `com.android.chrome:id/url_bar` works in normal & Incognito tabs with trailing-dot FQDN stripping; toolbar collapses out of tree on scroll until navigation. |
| **Samsung Internet** | `com.sec.android.app.sbrowser` | **Unverified** (absent from `T044` stock `google_apis` API 36 emulator image; node ID, Incognito, and scroll behavior unknown). |
| **Opera / Opera GX (Android)** | `com.opera.browser`, `com.opera.gx` | **Unverified** (absent from `T044` stock emulator image; node IDs and Incognito behavior unknown). |
| **Mozilla Firefox** | `org.mozilla.firefox` | **Unverified** (absent from `T044` stock emulator image; node ID, Incognito, and DoH defaults unknown). |
| **Other / unverified Android browsers** | Outside verified list | Not supported. |

**Remaining verification**
- **Custom Tabs & in-app WebViews:** Address-bar node behavior in Chrome Custom Tabs and third-party WebViews remains unverified (`ADR-0012`).

Use SITE-006 for unverified browsers. Additional release candidates remain a later decision.

### 2.3 Linux Browsers (`LNX`, `SITE-005`, `SITE-006`)

- **On `J1` owner hold.** Preserved draft mechanisms in [linux.md](../spec/platforms/linux.md) mirror desktop Chromium JSON policies (`/etc/opt/chrome/policies/managed/` and equivalents) and Firefox `policies.json` (`WebsiteFilter`), noting Flatpak/Snap policy path differences and unverified Linux Opera paths. No Linux browser claims or tests are performed while `J1` is active.

---

## 3. Proposed Distribution Channels, Regions, and Release Scope (`GEN-003`, `GEN-006`, `M1`, `PAY-004`)

| Dimension | Recorded Spec / Decision Input | Proposed Release Option & Pre-Release Prerequisites |
| --- | --- | --- |
| **Target regions** | **Worldwide except China** (`GEN-003`, `A6`) | **Proposed release setting:** Exclude China across Google Play, Microsoft Store, and website distribution; keep all other territories open unless store/legal/sanctions rules require specific exclusions at release review (`T080`, `T082`). **No regional cutoff is committed without owner sign-off.** |
| **Pricing & ads** | **Completely free** (`M1`) and **ad-free** (`PAY-004` / `G3`); **no paid/edition splits** | Owner decision `M1` (2026-12-11) cancelled all subscriptions, trials, and payment-channel work (`T024`, `T040`, `PAY-001`–`PAY-003`, `PAY-005`, `PAY-006`). Future data-monetization planning is explicitly deferred to a separate owner session (`M1`) and is not part of this matrix. |
| **Android channel** | **Google Play only** (`GEN-006`, `H1`) | **Proposed release channel:** Google Play only (no website APK). Prerequisites: new personal Play account closed testing (**>= 12 testers for 14 days**, `GEN-006`, `H1`); check the declarations and supporting materials for the actual `specialUse` FGS and consented Accessibility use at submission. No `VpnService` declaration is planned for this non-VPN design. Store listing disclosures and a published privacy policy at a live URL remain prerequisites ([T015](../../tasks/T015-create-product-site.md), [T082](../../tasks/T082-prepare-android-signed-builds-and-play-release.md)). |
| **Windows channels** | Product website and Microsoft Store (`GEN-006`, `H2`) | [T079](../../tasks/T079-build-windows-service-installer-and-uninstall.md): verify install, upgrade, cleanup and uninstall for the architecture actually validated. [T080](../../tasks/T080-verify-microsoft-store-windows-packaging.md): verify MSIX vs unpackaged Win32 eligibility and any Store-specific floor; service packaging is not an assumed requirement. A website-first launch remains a deferred owner choice if the Store route is blocked. Signing, accounts and submissions need separate authorization. |
| **Linux channel** | **Undecided — deferred under `J1`** (`GEN-006`, `LNX-001`) | Package formats (`deb`/`rpm`, Flatpak, AppImage) and distribution channels stay deferred in [T081](../../tasks/T081-package-linux-service-and-ui.md) until `J1` is lifted. |
| **iOS channel** | **Deferred** (`GEN-001`, `B4`, `IOS-001`) | App Store distribution deferred after primary platforms; requires Mac, Apple Developer account, and Family Controls entitlement. |

> ❓ Question (`A6`, `H1`, `H2`, `GEN-003`, `GEN-006`, `M1`): Confirm for the first public release: (1) whether worldwide-except-China remains the exact territory target or any store/compliance exclusions are needed at submission time; (2) whether both Windows channels (website + Microsoft Store) remain required for launch or website-only launch is acceptable if `T080` finds Store packaging blockers; and (3) that the first public release ships completely free and ad-free (`M1`, `PAY-004`) with no edition splits.

---

## 4. Summary of Open Owner & Verification Gates

These are release questions or implementation checks. Where an owner has already selected a design, the remaining gate is evidence, not a second design vote.

| Gate ID / Ref | Area | Open Question / Unverified Prerequisite | Blocking / Consuming Tasks |
| --- | --- | --- | --- |
| **`A4`** | Brand & domain | Confirm whether **"FocusManager"** remains the public product name or choose a unique brand name (store & domain availability checks) before public listing/domain publication. | [T015](../../tasks/T015-create-product-site.md), [T080](../../tasks/T080-verify-microsoft-store-windows-packaging.md), [T082](../../tasks/T082-prepare-android-signed-builds-and-play-release.md), [T085](../../tasks/T085-verify-operational-rollback-and-release-readiness.md) |
| **`K1 Q14`** | Windows Store OS minimum & format | Confirm Store minimum Windows version (relative to the `WIN-009` 22H2/build 19045 x64 baseline) and MSIX vs unpackaged Win32 Store listing once `T080` supplies packaging evidence. | [T080](../../tasks/T080-verify-microsoft-store-windows-packaging.md) |
| **`J1` / `LNX-001`** | Linux hold | Owner decision to resume Linux work, followed by confirming target Linux distributions, desktop environments, browser policy paths, and package formats (`deb`/`rpm`, Flatpak, AppImage). | [T043](../../tasks/T043-research-linux-folders-notifications-packaging.md), [T081](../../tasks/T081-package-linux-service-and-ui.md) |
| **`ADR-0009` / `R1` / `S50`** | Windows agent and session boundary | [ADR-0009](../architecture/decisions/0009-windows-service-and-user-session-boundary.md) was conditionally accepted. Former design questions `Q17`, `Q18`, `G-ISO-1` and `G-STOP-1` are historical; validate the no-service direction, standard-user behavior, session warning and cleanup/recovery. Do not select or install a service or watchdog on the strength of the ADR. | [T157](../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md), [S50](../spec/decisions.md#s50-validate-the-no-service-direction), [T079](../../tasks/T079-build-windows-service-installer-and-uninstall.md) |
| **`ADR-0010`** | Android app blocking | [R2](../spec/decisions.md#r2-android-adrs) accepts the baseline on emulator evidence; validate the actual mechanisms on physical devices and revisit the design if they fail. | [T156](../../tasks/T156-validate-on-physical-android-devices.md) |
| **`ADR-0011`** | Windows Opera family | Design accepted (`Q5`, `R3`); verify restart and restoration on one representative under E1, without a separate standard Opera gate. | [T086](../../tasks/T086-implement-windows-opera-site-policy.md) |
| **`ADR-0012`** | Android website filtering | Verify consent, actual browser coverage and `SITE-006` behavior for the accepted address-bar-only design. | `T114`, `K2`, [T156](../../tasks/T156-validate-on-physical-android-devices.md) |
| **`K2` real-device & Play review** | Android physical devices & Store | Physical Android device + aggressive OEM power-manager validation (`K2`), Android 17 Advanced Protection check, and Google Play Console review outcomes (`specialUse` FGS, consented `AccessibilityService`). | [T008](../../tasks/T008-research-android-enforcement-and-ui.md), [T044](../../tasks/T044-research-android-site-filtering.md), [T082](../../tasks/T082-prepare-android-signed-builds-and-play-release.md) |
| **`T013` conflict policy & live check** | Windows preexisting policies & multi-browser run | Verify N1 backup and restoration (`WIN-005` / `T013`), followed by live desktop execution across Chrome, Edge, Firefox, Brave, Vivaldi, Chromium, and unsupported-browser launch blocking. | [T013](../../tasks/T013-support-major-browsers-on-windows.md) |
| **`M1` deferred planning** | Future monetization | Data-sales model planning is deferred to a dedicated owner session; first public release remains free and ad-free (`M1`, `PAY-004`). | [decisions.md](../spec/decisions.md#m1-completely-free-product-data-monetization-planning-deferred), [T085](../../tasks/T085-verify-operational-rollback-and-release-readiness.md) |

> ❓ Question (`A4` & Release Matrix Sign-Off): Confirm the final public brand name (`A4`) and approve/adjust the proposed OS, browser, channel, and region matrix options above before downstream packaging/store submission tasks (`T080`, `T082`, `T085`) lock release metadata.
