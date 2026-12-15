# T055 toolchain and launcher continuation, 2026-12-15

Status: partial, stopped on owner instruction. This continuation used only the disposable `T055-VM` guest.
Raw installer and diagnostic logs remain inside the guest; this file records sanitized observations.

## Entry and isolation

At entry, `VBoxManage showvminfo T055-VM --machinereadable` reported `VMState="poweroff"`
and current snapshot `os-only`, UUID `626f76cf-5ac9-42ea-8821-c62aa50f09dc`.
The settings retained NAT only, no shared folders, clipboard and drag/drop disabled, serial ports off,
USB off and VRDE off. Started with `VBoxManage startvm T055-VM --type headless` at about 22:25Z.
The guest reached the desktop, then rebooted during startup; no reset was issued in this continuation.
Guest Additions became ready after the reboot. Only guest processes and files were addressed.

## Inputs and setup

The existing host-side synthetic inputs were rehashed before transfer:

| Input | SHA256 |
| --- | --- |
| `src-950d842.zip` | `4c6bcc89ad7038f689f8daa412cec47febb839e13e8dd1a2641d2f355e42b440` |
| `legacy.db` | `87af8b1404e4146d1ddad6ebb1859e15e51f53e74c25d1478427736611b62f55` |
| `current.db` | `02be3c2e45ad76e9128e46fea7850a28cf435040260e1e7bc68bd8061b3e507c` |

`git rev-parse 950d842` resolved to `950d84290a7cbe6fb21276f83464e12bcf74cab4`.
The archive and fixtures have not yet been used for a guest launch.

Created guest `C:\t055\logs`, `C:\t055\guest`, `C:\t055\shots` and copied the prepared
`setup-tools.ps1`, `observe.ps1`, `insession.ps1` using guest control and absolute host paths.
Invoked guest PowerShell `Start-Process -Verb RunAs` for
`powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\t055\guest\setup-tools.ps1`.
The default UAC prompt showed Microsoft Windows as verified publisher and the expected script path.
The initial Tab/Enter opened prompt details; Alt+Y then accepted the visible consent prompt.
No UAC setting was changed. The setup log recorded `dotnet-install start` at 22:33:01Z.
The first SDK (`10.0.405`, selected by the script's GA channel) finished after a long extraction.
Pinned SDK `10.0.103` and runtime `8.0.34` subsequently installed. At 22:45:40Z, the setup log
listed both SDKs and started Visual Studio setup. At 22:45:46Z, its bootstrapper signature was
`Valid`, publisher Microsoft Corporation. At 22:56:43Z, the elevated installer log was about
6.6 MB and still recorded successful package checks. Setup processes were active and the expected
MSBuild executable was not yet present at the last explicit check. Visual Studio completion is not verified.

Operational failures: a labeled credential file was initially passed as a raw password file, which
failed authentication; parsing its fields without printing them fixed this. `--exe powershell.exe`
failed lookup; the full guest executable path worked. Relative host paths failed `copyto`; absolute
paths worked. A script invocation without a process execution-policy override was refused; the
subsequent invocation used `-ExecutionPolicy Bypass`. A cold PowerShell startup exceeded 20 seconds;
the 120-second observation completed. None of these attempts started FocusManager.

## Runbook outcomes

| Step | Outcome | Evidence |
| --- | --- | --- |
| G4 | verified before FocusManager | Guest observation at 22:32:37Z: no FocusManager processes, empty matching pipe list, guest LocalApplicationData under `C:\Users\guest-user\AppData\Local`, `dataDirExists=False`, Chrome URLAllowlist=False and URLBlocklist=False. |
| G6 | partly verified | Exact host archive identity and hashes above; guest extraction and build are pending. |
| A1–A6, B1–B6, C1–C3 | not verified | Owner stopped the run during toolchain preparation; no launcher run. |
| Cleanup | verified for VM stop | Requested guest shutdown with `shutdown.exe /s /t 0`; the VM subsequently reported `poweroff` and was absent from `VBoxManage list runningvms`. A later ACPI request returned that the VM was already stopped. |

## Stop and remaining work

The owner stopped run `fm1214-dev` at about 22:59Z. The log watcher was stopped and no further
installation or verification was started. The existing guest disk is preserved, including installer
state and logs. No `toolchain-ready` snapshot was taken; current snapshot remains `os-only`, UUID
`626f76cf-5ac9-42ea-8821-c62aa50f09dc`. The powered-off working disk has toolchain changes after
that snapshot; do not restore `os-only` if resuming those changes.

Next authorized session: boot the guest, inspect setup completion and installer logs, complete or
resume Visual Studio setup as needed, verify the pinned SDK and VS MSBuild, shut down cleanly and
take `toolchain-ready`. Then boot it and repeat G4 before transferring/extracting the source archive
and fixtures and executing the launcher scenarios. G6 guest source identity, actual database path,
fixture hashes inside the guest, all persistence/migration scenarios and full UI build remain open.
No .NET test suite was run in this continuation. No CI success is claimed.

This evidence is an unfinished task handoff and remains uncommitted with the checkpoint on owner stop.
