# T013 live browser session, 2026-12-16

Residual live checks for T013 (AC1, AC2, N1 backup and restoration, live-apply behavior) on the disposable
Windows VM `T055-VM`. Synthetic data only. Everything below ran inside the guest; nothing on the host
(registry, DB, pipes, processes) was touched. The guest account is written `guest-user` in this evidence; this
file, the logs and the exports were scanned for the real guest name, the guest credential, host user names and
`C:\Users\` paths with no hits. Registry exports and logs are normalized to LF.

## Verdict

| Item | Result |
| --- | --- |
| AC1 site restrictions confirmed live through the real FocusManager app | FAILED for all four browsers. The app writes no browser policy at all (DEFECT-1). |
| AC1 through the same registry class built the way the policy writers define it (diagnostic harness, not the app) | Restrictions take effect in Chrome, Edge, Brave (while open, after a delay) and Firefox (after restart). Wildcard sites fail in the three Chromium browsers (DEFECT-2). |
| AC2 unsupported browser cannot start during a site-restricted session (Opera 142, real app) | PASSED. |
| N1 backup, exact restoration, repeated apply, harmless empty clears (all six policy trees, registry level) | PASSED through the harness. Not reachable through the real app (DEFECT-1). |
| Live apply while the browser stays open | Chrome, Edge, Brave: yes, with a delay of minutes. Firefox: no, restart required. |

T013 therefore stays `partial`.

## Environment and provenance

- Host VirtualBox 7.1.10, guest `T055-VM`: Windows 11 Enterprise LTSC Evaluation, build 26100, NAT only, no shared
  folders or clipboard. Guest clock is PST (UTC-08:00); the host was UTC+01:00, so guest 07:56 is host 16:56.
  All times below are guest times unless marked.
- Started from snapshot `toolchain-ready-appruntime` (6c0839e0-b2b6-426e-b7ff-4853147e5de2). `os-only` was not
  restored. Provisioned browsers, then took snapshot `browsers-ready` (d57aa207-affb-4035-bf27-748b277b7de9,
  powered off, child of `toolchain-ready-appruntime`). The test ran from `browsers-ready`.
- Code under test: revision 334e119 (`git archive` zip, sha256
  `cd92d936588988e1063173bdf2fe37f12610b4abb5d9467875ed421220defdd0`, copied into the guest, hash verified).
  `git diff 334e119 HEAD -- src tests` is empty, so HEAD 6a98a7a has the same code. Restore exit 0, build exit 0, `dotnet --version` 10.0.103
  (`logs/restore.log`, `logs/build.log`). Launched with `Start-FocusManager.cmd` (elevated agent, UAC accepted).

| Browser | Version | Source | Installer sha256 |
| --- | --- | --- | --- |
| Chrome | 159.0.8154.108 | official enterprise MSI, Authenticode valid, system-wide | D5659CE5FFF6C59A2A74A5E7C3C8AE5D0D353A1FB8700240B9A01090BA17E701 |
| Edge | 159.0.4402.55 | preinstalled in the LTSC image | not applicable |
| Brave | 159.1.101.63 | official installer, Authenticode valid | 6F27DFFCEF13D17F74D8F559EBC6D4303C1DFF0512E8CCF75A1F954604FD821A |
| Firefox | 162.0.1 | official installer, Authenticode valid | BDDEB1A597F3019CB8229393C81B87E9E912F1A9B1DDD2989468BA7ED46BB4A9 |
| Opera (unsupported browser for AC2) | 142.0.6098.45 | official installer, Authenticode valid | 3BBEB3FF5CA29703D10F6BDE55010D7C57E3289FDEAC6CE7D2FBA9D5D8C588E5 |

Vivaldi and Chromium are not installed. Their policy trees were seeded and compared at registry level only.

Seeded synthetic policies (export `raw-registry/pre-session/`): in `Software\Policies\Google\Chrome`, `Microsoft\Edge`,
`BraveSoftware\Brave`, `Vivaldi`, `Chromium`: `URLBlocklist` `1=t013-seed-block-1.invalid`,
`2=t013-seed-block-2.invalid/path`, `URLAllowlist` `1=t013-seed-allow-1.invalid`, `ShowHomeButton=0`. In `Mozilla\Firefox`:
`WebsiteFilter\Block` 1-2, `Exceptions` 1, `DontCheckDefaultBrowser=1`. HKCU `Software\Policies` is admin-writable only, so the
seeding ran through an elevated runner. The baseline policy pages in all four browsers showed the seeds as Platform /
Current user / Mandatory (`screenshots/pre-*-policy.png`).

Deviations from the snapshot configuration: the `Opera Stable` autostart Run value was removed after Opera launched at
login. Windows Update services were already disabled in the snapshot. The diagnostic harness was built in the guest at
`C:\t013\harness` (outside the repository; source copied to `harness/*.txt`) with a `global.json` pinning SDK 10.0.103,
because SDK 11.0.101 failed outside the repository (`logs/harness-build.log`).

## DEFECT-1 (blocks AC1): the agent writes no browser policy, so site restrictions never reach any browser

Observed with the real app at 334e119: sites `example.com`, `*.example.net` and later `example.edu` added through the
UI (`ui-a*.txt`, `screenshots/ui-sites-added.png`), study mode turned ON (agent console: "Study mode enabled. Snapshot
captured ...", `logs/agent-console.txt`). The agent is elevated and the console shows no error. Registry exports taken
after the agent started and after study mode ON (`raw-registry/after-agent-start-sites-added/`,
`raw-registry/session-on/`) are byte-identical to `raw-registry/pre-session/` for all six trees, and no
`HKCU\Software\FocusManager` backup key exists. Adding the third site while ON changed nothing either. Because the agent
also performs the empty clear at start, the seeds survived (harmless), but the same dead writer list means no apply,
no clear and no restore can ever happen in the real app.

Root cause, verified with a guest harness that builds the registry the same way `Program.cs` does
(`logs/harness-diag-output.txt`):

```
catalog supported browsers: 6
writers when built through DI (Program.cs registration): 0
writers when built with the public default constructor:  6
```

`src/Windows/FocusManager.Agent/Program.cs:45` registers `AddSingleton<WindowsBrowserPolicyRegistry>()`.
`src/Windows/FocusManager.Platform.Windows/WindowsBrowserPolicyRegistry.cs` has three public constructors (lines 14, 19, 24).
Microsoft.Extensions.DependencyInjection selects the one it can satisfy with the most parameters,
`(IEnumerable<SupportedBrowserDefinition> browsers)` at line 19. No `SupportedBrowserDefinition` is registered, so it is
satisfied with an empty enumerable, and the instance holds zero writers. The default constructor, which passes
`BrowserPolicyCatalog.SupportedBrowsers`, is never used. No code was changed. A follow-up task is needed (for the coordinator).

## DEFECT-2: Chromium wildcard sites are written as `[*.]host`, which Chromium rejects

`src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs:122-126` converts `*.example.net` to
`[*.]example.net` for `URLAllowlist`/`URLBlocklist`. Live result with exact hosts allowed and `*` blocked:

- Brave `brave://policy` shows `URLAllowlist` `["example.com","[*.]example.net","example.edu"]` with Status Error and the
  message "Policy parsing error: [*.]example.net" (`screenshots/brave-urlallowlist-error-expanded.png`).
- `https://www.example.net` stays blocked in Chrome, Edge and Brave, also after a browser restart
  (`screenshots/live-edge-4-*`, `live-brave-4-*`, `restart2-chrome-3-*`, `restart2-edge-3-*`, `restart2-brave-3-*`).
- Diagnostic only: adding a bare `example.net` entry to Edge `URLAllowlist` (export `raw-registry/diag-bare-host-edge/edge.reg.txt`)
  makes both `example.net` and `www.example.net` load after restart, with `example.org` still blocked
  (`screenshots/diag-edge-1-*`, `-2-*`, `-3-*`). That entry was removed again by the next clear.
- Firefox is unaffected: `Exceptions` `*://*.example.net/*` allows `www.example.net` (`screenshots/restart2-firefox-4-*`).

Existing unit tests assert the `[*.]` form (`tests/Windows/FocusManager.Platform.Windows.Tests/BrowserPolicyRegistryTests.cs:82,182`,
`ChromePolicyRegistryTests.cs:44`, `tests/Windows/FocusManager.Agent.Tests/SitePolicyIntegrationTests.cs:36,127`), so they would need to change
with the fix. Which host-pattern semantics the product wants for `*.x` (subdomains only or apex too) is a product question, not decided here.

## Per-browser AC1 and live-apply behavior (harness apply, because the real app writes nothing)

Harness: `Harness.exe apply example.com *.example.net example.edu` and `clear` on a default-constructed
`WindowsBrowserPolicyRegistry` (`harness/Program.cs.txt`), run elevated in the guest. This exercises the real registry/backup code and is
the only way to reach the browsers until DEFECT-1 is fixed. Test sites: `https://example.org` (must be blocked),
`https://example.com` and `https://example.edu` (allowed), `https://www.example.net` (wildcard).

| Browser | Policy after apply | While open | After restart |
| --- | --- | --- | --- |
| Chrome 159 | `URLBlocklist=*`, allowlist (see `raw-registry/applied-1/chrome.reg.txt`) | Not at +0 to +3 min (05:55-05:58) or +1 min after the second apply. Applied by +10 min (blocked at 08:22:29 after an 08:12:33 apply). After a clear at 07:56:32 still blocked at +7 min, released by +15 to +16 min (08:11). Delay of minutes, no restart. | example.org blocked, example.com and example.edu allowed, www.example.net blocked (DEFECT-2). |
| Edge 159 | same | First checked +1 h 56 min after the first apply (07:51): applied. Second apply: blocked by +10 min (08:22:53). Clear: still blocked at +7 min, released by +16 min (08:12). `edge://policy` itself is blocked while `URLBlocklist=*` (shown as "This page is blocked"). | same as Chrome |
| Brave 159 | same | Clear released within about 1 min (07:57). Second apply took up to +14 min (blocked at 08:26:54, not at 08:13). | same as Chrome |
| Firefox 162 | `WebsiteFilter\Block=<all_urls>`, `Exceptions` `*://*.example.com/*`, `*://*.example.net/*`, `*://*.example.edu/*` | NOT applied while open: still loaded example.org about 2 h after the first apply and `about:policies` still listed only the seed values (`screenshots/live-firefox-*`). Restart required. | `about:policies` lists the applied policy; example.org shows "Blocked Page"; example.com, www.example.net and example.edu load (`screenshots/restart2-firefox-*`). |

The Chromium delay is measured with polling at intervals of about 30 s to a few minutes, so the numbers are bounds, not exact; the mechanism
(periodic reload versus registry watch) was not determined. Chrome, Edge and Brave did not apply instantly in any run. Brave and Chrome/Edge
differed run to run.

## AC2 (real app): unsupported browser blocked

Study mode ON, 3 sites, 0 allowed apps, `C:\Program Files\Opera\opera.exe` launched from the interactive session. The process was seen
at +451 ms and last seen at 1115 ms and then gone. 0 Opera-family processes were alive after 20 s and the launcher had exited. The agent console logged:

`Blocked application launch: C:\Program Files\Opera\opera.exe. Reason: Unsupported browser (Opera) is blocked during a site-restricted session (SITE-006).`

With the allowed-app list empty, every other application is allowed, so the block is attributable to SITE-006 alone. Control with study mode OFF:
Opera survived (17 concurrent processes, 16 alive after 15 s). Screens: `screenshots/ac2-on-screen.png`, `ac2-off-screen.png`, `s-on1.png`, `s-on2.png`;
log: `logs/agent-console.txt`. Supported browsers were not killed by SITE-006 in any run.

## N1 backup and restoration (registry level, through the harness)

Exports in `raw-registry/<label>/{chrome,edge,brave,vivaldi,chromium,firefox,fmbackups}.reg.txt`; comparison by SHA-256 of the files.

| Step | Result |
| --- | --- |
| Backup before replacement | After the first apply, `HKCU\Software\FocusManager\BrowserPolicyBackups` holds one committed backup per browser (`applied-1/fmbackups.reg.txt`) with the seeded `URLBlocklist`/`URLAllowlist` values (Firefox: `WebsiteFilter\Block`/`Exceptions`). Seeded `ShowHomeButton` and `DontCheckDefaultBrowser` (outside the managed subkeys) were preserved in place. |
| Repeated apply is idempotent | apply 1, apply 2 and an immediate repeat apply 3 produce identical exports for all 7 files (`applied-1` = `applied-2` = `applied-3`); the backup was not overwritten by the applied state. |
| Changed list then clear | Apply with `example.com` only (`applied-4-changed-list`) left `fmbackups` identical to `applied-3`; the following clear (`cleared-2`) matches `pre-session` for all six trees. |
| Exact restoration | `cleared-1`, `cleared-2` and `cleared-4-after-cycle` are byte-identical to `pre-session` for all six policy trees (this includes removing the foreign Edge value added for the DEFECT-2 diagnostic). |
| Harmless empty clear | `cleared-3-repeat-empty-clear` (clear with nothing to restore) is identical to `cleared-2`. The agent's own empty clear at startup also left the seeds intact (`after-agent-start-sites-added` equals `pre-session`). |
| Full cycle again | `applied-5-cycle` equals `applied-1`; `cleared-4-after-cycle` equals `pre-session`. |
| Residue | After restoration an empty `HKCU\Software\FocusManager\BrowserPolicyBackups` key (no children) remains (`cleared-1/fmbackups.reg.txt`); it was absent before the first apply. Not a policy tree and not a defect finding. |

Not verified: restoration after a writer recreation or agent restart through the real app, because the real app writes nothing (DEFECT-1);
restoration for Vivaldi and Chromium on live browsers (not installed).

## Method notes and limits

- Browser input is typed through VirtualBox keyboard injection with the browser forced to the foreground; the elevated agent console was minimized
  through an elevated runner for the restart screenshots. Firefox ignored Ctrl+L twice in a tab opened by quick find; it was driven with Ctrl+T afterwards.
- Browsers were closed gracefully, then force-killed, before each restart. The kill script reported leftover `brave`/`msedge`/`chrome` helper processes in some runs (probably respawning autostart or background processes); each restart was a fresh launch of the browser under test and the observed policy state matched the registry.
- The first restart round was discarded (the agent console covered the windows); `restart2-*` is the valid set.
- Screenshots are guest screens only. 71 files in `screenshots/`; the relevant ones are named in the tables above.
- Not exercised: Opera family filtering (T086), HKLM policy, service recovery, the real app turning study mode OFF after a successful apply.

## Shutdown

Stopped the UI and agent, closed all browsers, exported final registry state (`raw-registry/final-before-shutdown`, equal to `pre-session`), shut the guest
down (`shutdown /s /f`; the non-forced shutdown and the ACPI power button did not power it off). `VBoxManage list runningvms` was empty afterwards.
No new snapshot was taken after the run; `browsers-ready` (d57aa207-affb-4035-bf27-748b277b7de9) is the provisioning snapshot taken before the test.
The VM disk keeps the modified working state (not snapshotted).

## Model

Requested: claude-sonnet-5-5, effort high. Observed model id claude-sonnet-5-5; effort not independently verified. The run was interrupted once
by a rate limit and resumed from the checkpoint with the same guest session.
