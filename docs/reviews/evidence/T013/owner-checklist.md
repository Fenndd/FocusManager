# T013 owner checklist: live AC1, live-apply and N1 checks through the real app

The live re-check of T013 after fix round 1 is performed by the owner. The agent stopped before starting the app: this
state is prepared, not exercised. Nothing in this file has been run against revision 4e67755.

## What is prepared

| Item | Value |
| --- | --- |
| VM | VirtualBox `T055-VM` (Windows 11 Enterprise LTSC Evaluation, build 26100, NAT only), powered off |
| Snapshot to restore | `t013-owner-ready`, UUID `0dde7001-6521-46ec-9beb-ab1b39b53311`, child of `browsers-ready` (`d57aa207-affb-4035-bf27-748b277b7de9`) |
| Code | revision 4e67755 (T013 fix round 1), from `git archive`, zip sha256 `F6C29102BD5B3E2E1DFC5F354AEE0B9303754118C0F0174A8908DCDA9B5EF275`, 929 files (equals `git ls-tree -r 4e67755`) |
| Location in the guest | `C:\t055\fm` (replaced; the earlier 950d842 tree is gone), Debug build |
| Build | Visual Studio 18 MSBuild: `/t:Restore` exit 0, then `/t:Build` exit 0, .NET SDK 10.0.103 (`owner-prep/restore.log`, `owner-prep/build.log`, `owner-prep/prepare-output.txt`) |
| State | built, never started: no FocusManager process, pipe, data directory or `HKCU\Software\FocusManager` key; no browser policy keys under `HKCU\Software\Policies` (checked before the snapshot). The snapshot has one added helper folder, `C:\t055\logs-r2` (build logs). |
| Browsers (system-wide, first run done) | Chrome 159.0.8154.108, Edge 159.0.4402.55, Firefox 162.0.1, Brave 159.1.101.63, Opera 142.0.6098.45 (the unsupported browser) |

Known state of the guest that matters for the checks:

- Edge, Firefox and Opera start automatically at login (Run entries `MicrosoftEdgeAutoLaunch...`, `Mozilla-Firefox-...`,
  `Opera Stable`). Close them first (step 3) so that the "closed when study mode starts" case really starts closed, and
  so that the Opera check launches a new Opera instead of one that existed before the session. Processes that exist when
  study mode starts are exempt from application blocking.
- Windows Update services are disabled in the snapshot. The guest has internet through NAT, which the allowed-site
  checks need.
- Do not use the host's profile, registry or processes. Everything below runs inside the guest with synthetic data.

The guest credential is in the local file `.agent-local/fm1214-vm/guest-cred.txt`. Do not copy it into the results.

## What fix round 1 changed, and what to confirm

The earlier session (`live-session-2026-12-16.md`, revision 334e119) found two defects. This run must confirm the fixes
through the real app, which that session could not do:

1. DEFECT-1: the agent wrote no browser policy at all. Now `AddBrowserPolicyRegistry()` registers the six catalog writers.
2. DEFECT-2: Chromium rejected `[*.]host`. Now `*.host` and `[*.]host` are written as the plain `host` for Chromium
   (sites.md I3: the host and all its subdomains). Firefox keeps `*://*.host/*` in `WebsiteFilter\Exceptions`.
3. After a restore, the empty `HKCU\Software\FocusManager\BrowserPolicyBackups` key is removed.

Earlier observations to compare against (not verified for 4e67755): Chrome, Edge and Brave picked up a registry change in an
already open browser only after about 1 to 15 minutes; Firefox only after a restart; `edge://policy` is itself blocked
while `URLBlocklist` is `*`.

## Procedure

### 1. Restore and log in

1. Power off the VM if it is running. In VirtualBox restore snapshot `t013-owner-ready` (do not restore `os-only`).
2. Start the VM with a visible window. If a login screen appears, sign in with the account in the credential file.
   Take every screenshot from the VM window (Host key + E) or with `VBoxManage controlvm T055-VM screenshotpng <file>`.
3. Close any running browser: Task Manager, or an elevated or normal PowerShell:
   `Get-Process chrome,msedge,brave,firefox,opera -ErrorAction SilentlyContinue | Stop-Process -Force`. Confirm
   with `Get-Process chrome,msedge,brave,firefox,opera -ErrorAction SilentlyContinue` that nothing is left.

### 2. Optional: seed pre-existing synthetic policies (needed for the N1 restore check)

Open **an elevated PowerShell** (Start, type `powershell`, Ctrl+Shift+Enter, accept the UAC prompt; `HKCU\Software\Policies`
is writable only by an administrator), then:

```powershell
# Synthetic pre-existing policies for the six catalog browsers (current user). Guest only.
foreach ($p in 'Google\Chrome','Microsoft\Edge','BraveSoftware\Brave','Vivaldi','Chromium') {
  $base = "HKCU:\Software\Policies\$p"
  New-Item "$base\URLBlocklist" -Force | Out-Null
  New-Item "$base\URLAllowlist" -Force | Out-Null
  New-ItemProperty "$base\URLBlocklist" -Name 1 -Value 't013-seed-block-1.invalid' -PropertyType String -Force | Out-Null
  New-ItemProperty "$base\URLBlocklist" -Name 2 -Value 't013-seed-block-2.invalid/path' -PropertyType String -Force | Out-Null
  New-ItemProperty "$base\URLAllowlist" -Name 1 -Value 't013-seed-allow-1.invalid' -PropertyType String -Force | Out-Null
  New-ItemProperty $base -Name ShowHomeButton -Value 0 -PropertyType DWord -Force | Out-Null
}
$ff = 'HKCU:\Software\Policies\Mozilla\Firefox'
New-Item "$ff\WebsiteFilter\Block" -Force | Out-Null
New-Item "$ff\WebsiteFilter\Exceptions" -Force | Out-Null
New-ItemProperty "$ff\WebsiteFilter\Block" -Name 1 -Value '*://t013-seed-block-1.invalid/*' -PropertyType String -Force | Out-Null
New-ItemProperty "$ff\WebsiteFilter\Block" -Name 2 -Value '*://t013-seed-block-2.invalid/*' -PropertyType String -Force | Out-Null
New-ItemProperty "$ff\WebsiteFilter\Exceptions" -Name 1 -Value '*://t013-seed-allow-1.invalid/*' -PropertyType String -Force | Out-Null
New-ItemProperty $ff -Name DontCheckDefaultBrowser -Value 1 -PropertyType DWord -Force | Out-Null
```

Without seeding, the restore checks still show that the policy keys disappear after study mode OFF, but they do not
show that original values come back. Run the whole procedure once with seeds and, if time permits, once without.

Define the export helper in the same elevated PowerShell (it writes `reg export` text files; the same tool writes the
before and after files, so a byte comparison is valid):

```powershell
function Export-T013 {
  param([Parameter(Mandatory)][string]$Label)
  $dir = "C:\t013-owner\$Label"; New-Item -ItemType Directory -Force $dir | Out-Null
  $keys = [ordered]@{
    chrome='HKCU\Software\Policies\Google\Chrome'; edge='HKCU\Software\Policies\Microsoft\Edge'
    brave='HKCU\Software\Policies\BraveSoftware\Brave'; vivaldi='HKCU\Software\Policies\Vivaldi'
    chromium='HKCU\Software\Policies\Chromium'; firefox='HKCU\Software\Policies\Mozilla\Firefox'
    fmbackups='HKCU\Software\FocusManager\BrowserPolicyBackups' }
  foreach ($k in $keys.Keys) {
    $f = "$dir\$k.reg.txt"; Remove-Item $f -ErrorAction SilentlyContinue
    & reg.exe export $keys[$k] $f /y *> $null
    if (-not (Test-Path $f)) { Set-Content $f 'ABSENT' }
  }
  Get-ChildItem $dir -File | ForEach-Object { '{0,-18} {1,6} bytes  {2}' -f $_.Name, $_.Length, (Get-FileHash $_.FullName).Hash.Substring(0,12) }
}
function Compare-T013 {
  param([Parameter(Mandatory)][string]$A, [Parameter(Mandatory)][string]$B)
  foreach ($k in 'chrome','edge','brave','vivaldi','chromium','firefox','fmbackups') {
    $same = (Get-FileHash "C:\t013-owner\$A\$k.reg.txt").Hash -eq (Get-FileHash "C:\t013-owner\$B\$k.reg.txt").Hash
    '{0,-10} identical={1}' -f $k, $same }
}
Export-T013 -Label 'seeded'      # with seeds present; or Export-T013 -Label 'baseline' if you skipped seeding
```

`C:\t013-owner` is created by this helper. The `fmbackups` export covers only the backup key `HKCU\Software\FocusManager\BrowserPolicyBackups`, so
"no leftover backup" means that file says `ABSENT` after the restore. An empty `HKCU\Software\FocusManager` parent key may
remain and is not a failure: the cleanup removes only the empty backup key.

### 3. Start the app (every browser case below starts from this)

In the guest, open a normal PowerShell (not elevated; the launcher asks for elevation itself):

```powershell
Set-Location C:\t055\fm
.\Start-FocusManager.cmd
```

The launcher builds (about 30 to 47 s, already built so it should be quick), then a UAC consent prompt appears for the
elevated agent. Accept it in the guest (Yes, or Alt+Y). Expected: launcher exit code 0, an agent console window, the
FocusManager window with "Agent status: connected" and study mode OFF. If the launcher prints "FocusManager launcher failed",
record the output and stop. Observe: `Get-Process FocusManager.Agent,FocusManager.App`.

Optional read-only check that the agent is the elevated one: the agent console is a separate window; keep it visible, it
logs "Study mode enabled...", "Blocked application launch..." and any policy errors.

### 4. Synthetic sites to use

In the FocusManager window open Dashboard, then **Sites**. For each row enter the display name and host pattern and click
**Add** (Apps stay empty; the default folder `System Root (C:)` is fine):

| Display name | Host pattern | Purpose |
| --- | --- | --- |
| T013 Apex | `example.com` | apex plus all subdomains (I3) |
| T013 Wild | `*.example.net` | wildcard form; `example.net` and `www.example.net` must both load |
| T013 Edu | `example.edu` | second plain apex |

Not listed on purpose: `example.org` and `www.example.org`; both must be blocked. (If a site is unreachable for reasons
of the network, `curl.exe -I https://<host>` in the guest shows whether the host answers, independent of the browsers.)

Allowed URLs to check: `https://example.com`, `https://www.example.com`, `https://example.net`, `https://www.example.net`,
`https://example.edu`. Blocked URLs: `https://example.org`, `https://www.example.org`.

### 5. Per-browser cases (run for Chrome, Edge, Brave and Firefox)

Do the two cases separately for every browser, restoring the snapshot (or turning study mode OFF and checking the restore,
section 6) between them. Order suggestion: case A for all four browsers in one session, then case B for all four in a second
session, so each session has a single study-mode start.

**Case A: browser closed when study mode starts.** Browsers closed (step 1.3). Turn study mode ON (Dashboard switch,
or tray menu). Export `Export-T013 -Label 'on'` in the elevated PowerShell. Then open each browser for the first time and
record, for that browser:

**Case B: browser open when study mode starts.** Before turning study mode ON, open the browser and load one page
(`about:blank` is fine) and, for Chrome and Brave, `chrome://policy` / `brave://policy`; for Firefox `about:policies`. Turn
study mode ON. Owner rule of today: an open browser must be restarted immediately, and the restart applies the policies.
So close the browser at once (close all its windows; then confirm in Task Manager that no `chrome.exe`, `msedge.exe`,
`brave.exe` or `firefox.exe` remains, background processes included) and start it again; record the time of study mode ON
and the time of the restart. The app does not restart open browsers by itself yet (T122 tracks that). Additionally, before
restarting, note once per browser whether the open browser had already applied the policy by itself (reload the policy
page or visit a blocked URL) and after how many minutes; this is only informative.

Record for each browser and case (and take a screenshot of each):

1. The policy page after the browser is (re)started: `chrome://policy`, `brave://policy`, `about:policies`; for Edge
   `edge://policy` is blocked while `URLBlocklist` is `*`, so record "blocked" and rely on the registry export for Edge
   (the same values as Chrome). Required: `URLBlocklist` `["*"]` and `URLAllowlist` with the plain hosts
   `example.com`, `example.net`, `example.edu` (no `[*.]` entries) and Status **OK**; for Firefox
   `WebsiteFilter` Block `<all_urls>` and Exceptions `*://*.example.com/*`, `*://*.example.net/*`, `*://*.example.edu/*`.
   Anything with Status Error or a "Policy parsing error" is a failure; record the exact text (expand the row with
   Tab and Enter if needed).
2. The registry export `on` (the policy keys written for that browser, the seeded unrelated values such as `ShowHomeButton`
   preserved, and the backup under `HKCU\Software\FocusManager\BrowserPolicyBackups`).
3. Each allowed URL loads the real page ("Example Domain"): `example.com`, `www.example.com`, `example.net`,
   `www.example.net`, `example.edu`.
4. Each blocked URL is blocked: `example.org` and `www.example.org` show the browser's block page ("This page is blocked"
   or Firefox "Blocked Page").
5. Case A: the policy applies the first time the browser is opened. Case B: the policy applies after the immediate restart
   (record "no" with the symptom otherwise).
6. Typing a URL needs the browser window in the foreground; when typing through VirtualBox keyboard injection, click the
   window first.

### 6. N1 restore check: study mode OFF

1. With the browsers in the state of the last case, turn study mode OFF (switch or tray menu). Wait for the agent console
   to settle (no new log lines for several seconds).
2. `Export-T013 -Label 'off'`, then `Compare-T013 -A seeded -B off` (use `baseline` instead of `seeded` if you did not
   seed). Required: all seven lines read `identical=True`: the six policy trees are byte-identical to the seeded state and
   the `fmbackups` file reads `ABSENT` in both exports, i.e. no `BrowserPolicyBackups` key is left, not even an empty one
   (an empty `HKCU\Software\FocusManager` parent may remain). Any difference is a failure: attach both `.reg.txt` files.
3. Check the browsers (they may need the restart or the same minutes of delay as at the start): the blocked URL
   `example.org` loads again and the policy page shows only the seeded values again.

### 7. N1 restore check: agent restart during a session

1. Turn study mode ON again (`Export-T013 -Label 'on2'`), so the backup exists.
2. Restart the agent while the session is on. Either way of restarting is fine; record which one you used:
   - Force-stop it: in the elevated PowerShell `Stop-Process -Name FocusManager.Agent -Force`, then close the FocusManager
     window, then start the app again with step 3 (`Start-FocusManager.cmd`, UAC); or
   - run `.\Start-FocusManager.cmd` again from the repository root while the agent is running (the launcher stops every
     `FocusManager.Agent` itself and starts a new one).
3. After the new agent is up, record whether study mode is ON or OFF, `Export-T013 -Label 'after-agent-restart'`, and
   whether the policies are still applied. N1 requires that the original seeded policies come back exactly once the session
   is released. If the policies are still applied after the restart, turn study mode OFF in the new session; if they were
   already restored by the new agent's start, note it. Then `Export-T013 -Label 'restored-after-restart'` and
   `Compare-T013 -A seeded -B restored-after-restart`: all seven must read `identical=True`.
4. Also record: after the force-stop the backup key `HKCU\Software\FocusManager\BrowserPolicyBackups` must still exist
   (`after-agent-restart` or an export taken before the new agent starts).

### 8. AC2: quick Opera check

Browsers closed, Opera included (`Get-Process opera -ErrorAction SilentlyContinue`; the autostart Run entry may start it
at login; close it first). Study mode ON with the three sites. Start Opera: `Start-Process 'C:\Program Files\Opera\opera.exe'`
or the Start menu. Expected: Opera is killed within about one to two seconds and stays gone
(`Get-Process opera,launcher -ErrorAction SilentlyContinue` after 20 s shows nothing from `C:\Program Files\Opera`),
and the agent console shows:
`Blocked application launch: C:\Program Files\Opera\opera.exe. Reason: Unsupported browser (Opera) is blocked during a site-restricted session (SITE-006).`
Control: with study mode OFF, Opera starts and stays. Screenshot both.

### 9. Finish

1. Close the UI and the agent (UI window, tray icon Exit), close all browsers.
2. Copy the exports, a copy of the agent console text (select all in the console window, or a screenshot) and the
   screenshots to the host.
3. Power the guest off (`shutdown /s /f`). Do not take a new snapshot unless you want to keep the state.

## Where to save the results

`docs/reviews/evidence/T013/owner-run-<date>/` (for example `owner-run-2026-12-17/`) with:

- `results.md`: the table below, filled in, plus the observations;
- `registry/<label>/*.reg.txt`: the `Export-T013` outputs (`seeded`, `on`, `off`, `on2`, `after-agent-restart`, `restored-after-restart`);
- `screenshots/`: named `<browser>-<case>-<what>.png`, for example `chrome-A-policy-page.png`, `edge-B-example.org-blocked.png`;
- `agent-console.txt` or screenshots of the console.

Do not put the credential, host user names or host paths into these files. Use the label `guest-user` for the guest
account. Normalize text files to LF and avoid trailing whitespace.

### Results table

Cell values: `pass`, `fail` (with note), or `not run`.

| Browser | Case | Policy page, no parsing error | Allowed URLs load (apex, `www.`, wildcard) | Blocked URLs blocked | Applies when | Notes |
| --- | --- | --- | --- | --- | --- | --- |
| Chrome | A closed at start |  |  |  | first open |  |
| Chrome | B open at start |  |  |  | after immediate restart |  |
| Edge | A closed at start | page blocked: see registry export |  |  | first open |  |
| Edge | B open at start | page blocked: see registry export |  |  | after immediate restart |  |
| Brave | A closed at start |  |  |  | first open |  |
| Brave | B open at start |  |  |  | after immediate restart |  |
| Firefox | A closed at start |  |  |  | first open |  |
| Firefox | B open at start |  |  |  | after immediate restart |  |

| Check | Result | Notes |
| --- | --- | --- |
| Agent writes policy for all four browsers (DEFECT-1 fixed) |  |  |
| `*.example.net` written as plain `example.net` for Chromium, no parsing error (DEFECT-2 fixed) |  |  |
| N1: study mode OFF restores the seeded policies byte-identically, no `BrowserPolicyBackups` key left |  |  |
| N1: restore after an agent restart during a session |  |  |
| Empty `BrowserPolicyBackups` key removed after restore |  |  |
| AC2: Opera blocked during the session (SITE-006), control runs with study mode OFF |  |  |

T013 can move to `review` only if the AC1 columns pass in all four browsers through the real app and the N1 rows pass. A
failure goes into a new defect task with the exports and screenshots attached.
