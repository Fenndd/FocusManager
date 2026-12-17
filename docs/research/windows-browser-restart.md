# Windows browser restart and lost-extension assessment (T122)

2026-12-17 · **Partial** · [T122](../../tasks/T122-assess-windows-browser-restart.md)

**A fresh launch can pick up a policy. That does not establish a safe automatic restart.**
No family yet has evidence for the entire sequence: identify the right running instance, warn,
close without losing work or crossing sessions, relaunch once, and verify enforcement.
No family has demonstrated continuous denial while its extension is missing. Do not mark
either guarantee as supported based on a successful policy write or a new process ID.

## Evidence by family

The [owner's T013 check](../../tasks/T013-support-major-browsers-on-windows.md#owner-live-check-and-acceptance-2026-12-16)
on revision `4e67755` confirms immediate application/removal on restart, with the Edge
exception below. It is an aggregate result, not a completed per-browser checklist.
The [earlier diagnostic run](../reviews/evidence/T013/live-session-2026-12-16.md)
on Windows 11 Enterprise LTSC Evaluation build 26100 used revision `334e119`:
the app then resolved zero policy writers, so the detailed policy observations came from a
separate harness. Its close sequence included forced termination of leftovers. It is **not**
a model for a safe restart. No new natural propagation timing was measured.

| Browser / build | Open and fresh-start observations | Closed at activation / release | N1 and restart risk |
| --- | --- | --- | --- |
| Chrome 159.0.8154.108 | Open did not apply immediately; fresh launch enforced the diagnostic rules except the old wildcard defect. | No automatic no-start observation. Leftover helpers reported. | Six-tree check below includes Chrome. Same executable name as Chromium; name alone is ambiguous. |
| Edge 159.0.4402.55 | Same diagnostic result as Chrome. | Owner saw background Edge retain restrictions after normal window close and release. A window count of zero does not establish exit. True absence and automatic background restart untested. | Six-tree check includes Edge. Policy restoration on disk is not proof of release in the running process. |
| Brave 159.1.101.63 | Same diagnostic result as Chrome. | No automatic no-start observation. Leftover helpers reported. | Six-tree check includes Brave. Must distinguish a live browser from helpers. |
| Firefox 162.0.1 | Open kept the old rules; fresh launch enforced WebsiteFilter, including the wildcard exception. | No automatic no-start observation. | Six-tree check includes Firefox. Relaunch must not race the old instance or profile lock. |
| Opera / GX (one family) | [ADR-0011](../architecture/decisions/0011-opera-site-filtering.md) tested GX 141.0.6089.72 / Chromium 158.0.8127.37: fresh launch picked up native policy; a fresh private context filtered. | No automatic no-start observation. T013's Opera 142.0.6098.45 test checked unsupported-app blocking, **not** a restart. | GX pre/post policy export identical in that experiment, not evidence for the integrated N1 writer. No private-window restart established. |
| Vivaldi and Chromium | Not installed in the diagnostic VM. No launch, open-browser or private-window evidence. | Not tested. | Each represented only in the six-tree check. Do not infer runtime results from Chrome. |

**For every row:** unsaved form state, cancellation, restored normal tabs, private tab handling,
separate local logons and an automatically initiated restart remain unverified. In particular,
a clean policy export does not imply preservation of a draft or privacy of a restored session.
A closed browser must stay closed at activation and apply policy on the next user launch.
The old Chromium wildcard syntax in the diagnostic run was addressed in the T013 fix round;
it is not a new finding against the current app.

### Independent before/after comparison

Rechecked the [synthetic registry exports](../reviews/evidence/T013/raw-registry/) offline.
Compare SHA-256 of each `<browser>.reg.txt` against its own `pre-session` file for
`chrome`, `edge`, `brave`, `firefox`, `vivaldi`, `chromium`.

| Stage | Browser trees differing from baseline | Interpretation |
| --- | --- | --- |
| `session-on` | 0/6 | Known pre-fix app failure, not successful enforcement. |
| `applied-1`, `applied-2`, `applied-3`, `applied-4-changed-list`, `applied-5-cycle` | 6/6 at each stage | Diagnostic rules present, seed lists replaced; unrelated preference retained. |
| `cleared-1`, `cleared-2`, `cleared-3-repeat-empty-clear`, `cleared-4-after-cycle`, `final-before-shutdown` | 0/6 at each stage | Exact tree restoration, including repeated clear. |

Each applied `fmbackups.reg.txt` had the same digest, six distinct policy paths, a committed
record per path, and the original two block seeds and one allow seed for each browser.
A negative control changing a committed marker to zero in memory was rejected. This
comparison checks the historical record only. It excludes the separate empty backup-root
cleanup defect from the old build; see the [T013 fix and acceptance](../../tasks/T013-support-major-browsers-on-windows.md).

To reproduce the tree counts from the repository root, without accessing the registry:

```powershell
$root = 'docs/reviews/evidence/T013/raw-registry'
$browsers = 'chrome','edge','brave','firefox','vivaldi','chromium'
Get-ChildItem $root -Directory | Where-Object Name -Match '^(session-on|applied-|cleared-|final-)' |
    ForEach-Object {
        $stage = $_.Name
        $changed = @($browsers | Where-Object {
            (Get-FileHash "$root/$stage/$_.reg.txt" -ErrorAction Stop).Hash -ne
            (Get-FileHash "$root/pre-session/$_.reg.txt" -ErrorAction Stop).Hash
        })
        "$stage : $($changed.Count) changed"
    }
```

## Restart qualification still required

The following are **test oracles, not observations**. Use only a dedicated Windows test
session with synthetic profiles, local fixtures and a verified recovery path. Preserve
[the owner's E1.1/E1.2 and E3/E4 decisions](../spec/decisions.md#oe-browsers-and-content).

1. For each family, start with an absent instance. Apply once, repeat the notification, verify
   zero launches, then open it manually and check one allowed and one denied local target.
   Repeat with two normal windows, a dirty form with close confirmation, a restorable tab
   and a private window. Do not capture real tab URLs, replay private tabs or change startup settings.
2. Before any close, show an independent unsaved-work warning. After successful policy
   application request immediate graceful restart. Verify the same installed browser, account,
   OS session and instance; reject an ambiguous identity. For example, the
   [catalog](../../src/Windows/FocusManager.Platform.Windows/BrowserPolicyCatalog.cs)
   maps both Chrome and Chromium to `chrome.exe`. A process-name sweep is unsafe.
   If a prompt is refused, a helper retains the session or the instance is replaced,
   report the unverified state, do not force termination or start another copy, and keep
   the restriction session and cleanup path alive. Test successful closure separately.
3. Verify effective behavior after relaunch, not just process creation. Repeat the activation
   signal to rule out a loop. Compare actual form and restored-tab outcomes to the warning.
   Test concurrent logons: no restart in another session or account. Under
   [R1, G-ISO-1 option A](../spec/decisions.md#r1-adr-0009-windows-service-and-user-session-boundary),
   detect and disclose same-account policy sharing; per-user policy is not per-session isolation.
4. Save originals before replacement and restore under [N1](../spec/decisions.md#n1-temporary-replacement-and-restoration)
   even if restart fails. Check exact trees after release, repeated release and recovery.
   For Edge separately prove a background-only instance after window close, then restoration,
   one restart and effective release. Repeat with no Edge process: zero launches. A window-close
   request alone cannot address the observed no-window case.

## Missing extension: a separate gate

[ADR-0015](../architecture/decisions/0015-windows-content-filtering.md) accepts a local
URL-only extension design. [T116](../../tasks/T116-research-windows-keyword-and-section-filtering.md)
does not establish the live extension-loss behavior. For **every** family above:

- Ordinary mode: on loss of a required extension, report the affected feature unavailable.
  Verify there is no strict restart or blanket denial. Do not silently disable private browsing.
- Strict mode: test missing at activation and lost mid-session. Require an enable-extension
  warning outside the affected browser, immediate restart and no page access from loss
  through recovery. Exercise a fresh navigation, a restored and a cached tab, client-side
  navigation and private windows. Check both rendered content and local fixture requests;
  zero requests alone misses cached or client-side content. Repeated loss signals must not
  produce repeated restarts. Re-enable, prove the extension works again, then verify recovery
  and exact policy restoration. No working extension-independent guard was demonstrated.

A successful fresh-start blocklist test cannot rule out access **before** the new process
starts. An extension cannot provide the sole warning or guard during its own absence.
The T013 diagnostic even observed a blocked Edge policy page. Do not substitute a startup
page, an assumed private grant or a heartbeat alone for the strict guarantee.

## Handoff

- [T147](../../tasks/T147-restart-windows-browsers-at-activation-and-release.md): four-browser
  activation and background Edge release. No safe automatic method has passed the matrix.
- [T086](../../tasks/T086-implement-windows-opera-site-policy.md): Opera family N1 and live
  checks. GX evidence is enough to represent the family, not a separate Opera One gate.
- [T066](../../tasks/T066-implement-shared-content-rules-and-windows-filtering.md) / T116:
  supply the isolated companion and independent loss/recovery evidence. If a family proves
  infeasible, return the precise failed case and tested alternatives; no owner decision is
  needed to restate the existing restart requirement.

**Run boundary:** the existing T055-VM was powered off. Three idle host samples showed
4,436 / 4,466 / 4,458 MiB available against a 4,096 MiB guest plus required host headroom.
No VM was booted, no production code was run and no live policy or browser profile was
changed for this assessment. The runtime checks above remain open.
